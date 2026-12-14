using Conquest.Application;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Villages;

internal sealed class VillageService(ConquestDbContext db, TimeProvider time, IVillageNotifier notifier)
    : IVillageService
{
    private const string NotFound = "NotFound";
    private const int Attempts = 3;

    public async Task<IReadOnlyList<VillageState>> OwnedByAsync(Guid userId, CancellationToken cancellationToken)
    {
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
            var speed = await SpeedOfAsync(village, cancellationToken);
            var now = time.GetUtcNow();

            // Settled for display only: the worker, or the next command, saves it.
            var completed = village.Settle(queue, now, speed);
            states.Add(new VillageState(village, queue.Except(completed).ToList(), speed, now));
        }

        return states;
    }

    public Task<string?> BuildAsync(Guid userId, Guid villageId, int buildingId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, (village, queue, speed, now) =>
        {
            var (order, error) = village.Build(buildingId, queue, now, speed);
            if (order is not null)
            {
                db.ConstructionOrders.Add(order);
            }

            return error?.ToString();
        }, cancellationToken);

    public Task<string?> CancelAsync(Guid userId, Guid villageId, long orderId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, (village, queue, _, now) =>
        {
            var error = village.Cancel(orderId, queue, now);
            if (error is null)
            {
                db.ConstructionOrders.Remove(queue.Single(o => o.Id == orderId));
            }

            return error?.ToString();
        }, cancellationToken);

    /// <summary>
    /// Loads the village, applies what has fallen due, then the command, and saves everything together.
    /// If someone else changed the village meanwhile, starts again from what is now stored.
    /// </summary>
    private async Task<string?> ChangeAsync(
        Guid userId,
        Guid villageId,
        Func<Village, List<ConstructionOrder>, double, DateTimeOffset, string?> command,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            db.ChangeTracker.Clear();

            var village = await db.Villages
                .Include(v => v.Buildings)
                .SingleOrDefaultAsync(v => v.Id == villageId && v.OwnerId == userId, cancellationToken);
            if (village is null)
            {
                return NotFound;
            }

            var queue = await db.ConstructionOrders
                .Where(o => o.VillageId == villageId)
                .ToListAsync(cancellationToken);
            var speed = await SpeedOfAsync(village, cancellationToken);
            var now = time.GetUtcNow();

            foreach (var completed in village.Settle(queue, now, speed))
            {
                db.ConstructionOrders.Remove(completed);
                queue.Remove(completed);
            }

            var error = command(village, queue, speed, now);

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
