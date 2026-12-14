using Conquest.Application;
using Conquest.Domain.Combat;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Villages;

internal sealed class VillageService(
    ConquestDbContext db, TimeProvider time, IEventProcessor events, IVillageNotifier notifier)
    : IVillageService
{
    private const string NotFound = "NotFound";
    private const int Attempts = 3;
    private const int ReportCount = 50;

    public async Task<IReadOnlyList<VillageState>> OwnedByAsync(Guid userId, CancellationToken cancellationToken)
    {
        await events.ProcessDueAsync(cancellationToken);
        db.ChangeTracker.Clear();

        var villages = await db.Villages
            .AsNoTracking()
            .Include(v => v.Buildings.OrderBy(b => b.BuildingId))
            .Where(v => v.OwnerId == userId)
            .OrderBy(v => v.CreatedAt)
            .ToListAsync(cancellationToken);

        var states = new List<VillageState>();
        foreach (var village in villages)
        {
            var queue = await db.ConstructionOrders
                .AsNoTracking()
                .Where(o => o.VillageId == village.Id)
                .OrderBy(o => o.DueAt).ThenBy(o => o.Id)
                .ToListAsync(cancellationToken);
            var training = await db.TrainingOrders
                .AsNoTracking()
                .Where(o => o.VillageId == village.Id)
                .OrderBy(o => o.DueAt).ThenBy(o => o.Id)
                .ToListAsync(cancellationToken);
            var research = await db.ResearchOrders
                .AsNoTracking()
                .Where(o => o.VillageId == village.Id)
                .ToListAsync(cancellationToken);
            // Own armies, and attacks on the way here.
            var movements = await db.Movements
                .AsNoTracking()
                .Where(m => m.VillageId == village.Id || (m.TargetVillageId == village.Id && !m.Returning))
                .OrderBy(m => m.DueAt).ThenBy(m => m.Id)
                .ToListAsync(cancellationToken);
            var otherIds = movements
                .Select(m => m.VillageId == village.Id ? m.TargetVillageId : m.VillageId)
                .ToList();
            var others = await db.Villages
                .AsNoTracking()
                .Where(v => otherIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, cancellationToken);
            var speed = await SpeedOfAsync(village, cancellationToken);
            var now = time.GetUtcNow();

            // Settled for display only: the processor, or the next command, saves it.
            var completed = village.Settle(queue, now, speed);
            states.Add(new VillageState(
                village, queue.Except(completed).ToList(), training, research, movements, others, speed, now));
        }

        return states;
    }

    public async Task<IReadOnlyList<BattleReport>> ReportsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await events.ProcessDueAsync(cancellationToken);

        return await db.BattleReports
            .AsNoTracking()
            .Where(r => r.AttackerId == userId || (r.DefenderId == userId && r.DefenderInformed))
            .OrderByDescending(r => r.At).ThenByDescending(r => r.Id)
            .Take(ReportCount)
            .ToListAsync(cancellationToken);
    }

    public Task<string?> BuildAsync(Guid userId, Guid villageId, int buildingId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, context =>
        {
            var (order, error) = context.Village.Build(buildingId, context.Construction, context.Now, context.Speed);
            if (order is not null)
            {
                db.ConstructionOrders.Add(order);
            }

            return error?.ToString();
        }, cancellationToken);

    public Task<string?> CancelAsync(Guid userId, Guid villageId, long orderId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, context =>
        {
            var error = context.Village.Cancel(orderId, context.Construction, context.Now);
            if (error is null)
            {
                db.ConstructionOrders.Remove(context.Construction.Single(o => o.Id == orderId));
            }

            return error?.ToString();
        }, cancellationToken);

    public Task<string?> TrainAsync(
        Guid userId, Guid villageId, int unitId, int count, CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, context =>
        {
            var (order, error) = context.Village.Train(
                unitId, count, context.Training, context.Marching, context.Now, context.Speed);
            if (order is not null)
            {
                db.TrainingOrders.Add(order);
            }

            return error?.ToString();
        }, cancellationToken);

    public Task<string?> CancelTrainingAsync(
        Guid userId, Guid villageId, long orderId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, context =>
        {
            var error = context.Village.CancelTraining(orderId, context.Training, context.Now);
            if (error is null)
            {
                db.TrainingOrders.Remove(context.Training.Single(o => o.Id == orderId));
            }

            return error?.ToString();
        }, cancellationToken);

    public Task<string?> ResearchAsync(Guid userId, Guid villageId, int unitId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, context =>
        {
            var (order, error) = context.Village.StartResearch(unitId, context.Research, context.Now, context.Speed);
            if (order is not null)
            {
                db.ResearchOrders.Add(order);
            }

            return error?.ToString();
        }, cancellationToken);

    public Task<string?> CancelResearchAsync(
        Guid userId, Guid villageId, long orderId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, context =>
        {
            var error = context.Village.CancelResearch(orderId, context.Research);
            if (error is null)
            {
                db.ResearchOrders.Remove(context.Research.Single(o => o.Id == orderId));
            }

            return error?.ToString();
        }, cancellationToken);

    public async Task<string?> AttackAsync(
        Guid userId, Guid villageId, int x, int y, int[] units, CancellationToken cancellationToken)
    {
        Guid? targetOwner = null;
        var targetId = Guid.Empty;
        var error = await ChangeAsync(userId, villageId, context =>
        {
            var target = db.Villages.AsNoTracking()
                .SingleOrDefault(v => v.WorldId == context.Village.WorldId && v.X == x && v.Y == y);
            if (target is null)
            {
                return nameof(AttackError.NoVillageThere);
            }

            var (movement, refused) = context.Village.Attack(target, units, context.Now, context.Speed);
            if (movement is not null)
            {
                db.Movements.Add(movement);
                (targetOwner, targetId) = (target.OwnerId, target.Id);
            }

            return refused?.ToString();
        }, cancellationToken);

        if (error is null && targetOwner is { } owner)
        {
            await notifier.VillageChangedAsync(owner, targetId, cancellationToken);
        }

        return error;
    }

    public async Task<string?> RecallAsync(
        Guid userId, Guid villageId, long movementId, CancellationToken cancellationToken)
    {
        var targetId = Guid.Empty;
        var error = await ChangeAsync(userId, villageId, context =>
        {
            if (context.Marching.SingleOrDefault(m => m.Id == movementId) is not { } movement)
            {
                return NotFound;
            }

            targetId = movement.TargetVillageId;
            return context.Village.Recall(movement, context.Now)?.ToString();
        }, cancellationToken);

        if (error is null
            && await db.Villages.Where(v => v.Id == targetId).Select(v => v.OwnerId)
                .SingleAsync(cancellationToken) is { } owner)
        {
            await notifier.VillageChangedAsync(owner, targetId, cancellationToken);
        }

        return error;
    }

    private sealed record CommandContext(
        Village Village,
        List<ConstructionOrder> Construction,
        List<TrainingOrder> Training,
        List<ResearchOrder> Research,
        List<ArmyMovement> Marching,
        double Speed,
        DateTimeOffset Now);

    /// <summary>
    /// Applies what has fallen due, then the command, and saves it. If someone else changed the village
    /// meanwhile, starts again from what is now stored.
    /// </summary>
    private async Task<string?> ChangeAsync(
        Guid userId,
        Guid villageId,
        Func<CommandContext, string?> command,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            await events.ProcessDueAsync(cancellationToken);
            db.ChangeTracker.Clear();

            var village = await db.Villages
                .Include(v => v.Buildings)
                .SingleOrDefaultAsync(v => v.Id == villageId && v.OwnerId == userId, cancellationToken);
            if (village is null)
            {
                return NotFound;
            }

            var construction = await db.ConstructionOrders
                .Where(o => o.VillageId == villageId)
                .ToListAsync(cancellationToken);
            var training = await db.TrainingOrders
                .Where(o => o.VillageId == villageId)
                .ToListAsync(cancellationToken);
            var research = await db.ResearchOrders
                .Where(o => o.VillageId == villageId)
                .ToListAsync(cancellationToken);
            var marching = await db.Movements
                .Where(m => m.VillageId == villageId)
                .ToListAsync(cancellationToken);
            var speed = await SpeedOfAsync(village, cancellationToken);
            var now = time.GetUtcNow();

            foreach (var completed in village.Settle(construction, now, speed))
            {
                db.ConstructionOrders.Remove(completed);
                construction.Remove(completed);
            }

            var error = command(new CommandContext(village, construction, training, research, marching, speed, now));

            // The concurrency check only runs when the village row itself is written.
            db.Entry(village).Property(v => v.ResourcesUpdatedAt).IsModified = true;

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException) when (attempt < Attempts)
            {
                continue;
            }

            await notifier.VillageChangedAsync(userId, villageId, cancellationToken);
            return error;
        }
    }

    private Task<double> SpeedOfAsync(Village village, CancellationToken cancellationToken) =>
        db.Worlds.Where(w => w.Id == village.WorldId).Select(w => w.Speed).SingleAsync(cancellationToken);
}
