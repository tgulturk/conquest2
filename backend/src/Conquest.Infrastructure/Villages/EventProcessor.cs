using Conquest.Application;
using Conquest.Domain.Combat;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Conquest.Infrastructure.Villages;

/// <summary>
/// Applies what has fallen due, across all villages, one event at a time in time order, each in its own
/// transaction (SaveChanges). The worker runs it, and so does every request before it reads or changes a
/// village, so that nobody acts on a village whose battle is still waiting.
/// </summary>
internal sealed class EventProcessor(
    ConquestDbContext db,
    TimeProvider time,
    IVillageNotifier notifier,
    ILogger<EventProcessor> logger) : IEventProcessor
{
    public async Task ProcessDueAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();

        while (true)
        {
            db.ChangeTracker.Clear();

            var next = await db.Events
                .AsNoTracking()
                .Where(e => e.DueAt <= now)
                .OrderBy(e => e.DueAt).ThenBy(e => e.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (next is null)
            {
                return;
            }

            List<(Guid? Owner, Guid Village)> changed;
            try
            {
                changed = await ApplyAsync(next, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Someone else changed a village or the event, and may have applied it already. Look again.
                logger.LogDebug("Event {EventId} changed while being processed", next.Id);
                continue;
            }

            foreach (var (owner, village) in changed)
            {
                if (owner is { } id)
                {
                    await notifier.VillageChangedAsync(id, village, cancellationToken);
                }
            }
        }
    }

    /// <summary>Makes the changes of one event and returns the villages whose owners should hear of it.</summary>
    private async Task<List<(Guid? Owner, Guid Village)>> ApplyAsync(GameEvent next, CancellationToken cancellationToken)
    {
        // Loaded again to be tracked. Gone or moved means another processor or a command got here first.
        var due = await db.Events.SingleOrDefaultAsync(e => e.Id == next.Id, cancellationToken);
        if (due is null || due.DueAt != next.DueAt)
        {
            return [];
        }

        switch (due)
        {
            case TrainingOrder order:
            {
                var village = await SettleAsync(order.VillageId, order.DueAt, cancellationToken);
                if (village.CompleteUnit(order))
                {
                    db.Remove(order);
                }

                return [Changed(village)];
            }

            case ResearchOrder research:
            {
                var village = await SettleAsync(research.VillageId, research.DueAt, cancellationToken);
                village.CompleteResearch(research);
                db.Remove(research);
                return [Changed(village)];
            }

            case ArmyMovement { Returning: true } movement:
            {
                var home = await SettleAsync(movement.VillageId, movement.DueAt, cancellationToken);
                home.Welcome(movement);
                db.Remove(movement);
                return [Changed(home)];
            }

            case ArmyMovement movement:
                return await ArriveAsync(movement, cancellationToken);

            case MerchantTrip { Returning: true } trip:
            {
                var home = await SettleAsync(trip.VillageId, trip.DueAt, cancellationToken);
                home.Welcome(trip);
                db.Remove(trip);
                return [Changed(home)];
            }

            case MerchantTrip trip:
            {
                var target = await SettleAsync(trip.TargetVillageId, trip.DueAt, cancellationToken);
                var sender = await db.Villages.AsNoTracking()
                    .SingleAsync(v => v.Id == trip.VillageId, cancellationToken);
                db.TradeReports.Add(target.Unload(trip, sender));
                return [Changed(sender), Changed(target)];
            }

            default:
                // A construction: settling the village up to its time completes it.
                return [Changed(await SettleAsync(due.VillageId, due.DueAt, cancellationToken))];
        }
    }

    private static (Guid? Owner, Guid Village) Changed(Village village) => (village.OwnerId, village.Id);

    private async Task<List<(Guid? Owner, Guid Village)>> ArriveAsync(
        ArmyMovement movement, CancellationToken cancellationToken)
    {
        var target = await SettleAsync(movement.TargetVillageId, movement.DueAt, cancellationToken);
        var source = await db.Villages.AsNoTracking()
            .SingleAsync(v => v.Id == movement.VillageId, cancellationToken);
        var defender = target.OwnerId;
        if (defender is not null && defender == source.OwnerId)
        {
            Village.TurnBack(movement);
            return [Changed(source)];
        }

        var outside = (await db.Movements.AsNoTracking()
                .Where(m => m.VillageId == target.Id)
                .ToListAsync(cancellationToken))
            .Aggregate(Army.None(), (sum, m) => Army.Add(sum, m.Units));

        // A player's last village cannot be taken. Bandits have no such protection.
        var others = defender is null
            ? []
            : await db.Villages.Include(v => v.Buildings)
                .Where(v => v.OwnerId == defender && v.Id != target.Id)
                .ToListAsync(cancellationToken);
        var speed = await db.Worlds.Where(w => w.Id == target.WorldId).Select(w => w.Speed)
            .SingleAsync(cancellationToken);

        var luck = Random.Shared.Next(-Battle.MaxLuck, Battle.MaxLuck + 1);
        var drop = Random.Shared.Next(Raid.MinLoyaltyDrop, Raid.MaxLoyaltyDrop + 1);
        var report = Raid.Resolve(
            movement, source, target, outside, luck, drop, defender is null || others.Count > 0, speed);
        db.BattleReports.Add(report);
        if (movement.Units.All(count => count == 0))
        {
            db.Remove(movement);
        }

        if (report.Conquered)
        {
            // Rule C8: what the old owner had under way here is gone, troops outside included.
            await db.DropEventsAsync(target.Id, cancellationToken);

            // Writing the loser's other villages too makes two conquests at once collide, so that
            // neither takes what has just become the last one.
            foreach (var other in others)
            {
                db.Entry(other).Property(v => v.ResourcesUpdatedAt).IsModified = true;
            }
        }

        return [Changed(source), Changed(target), (defender, target.Id)];
    }

    private async Task<Village> SettleAsync(Guid villageId, DateTimeOffset until, CancellationToken cancellationToken)
    {
        var village = await db.Villages
            .Include(v => v.Buildings)
            .SingleAsync(v => v.Id == villageId, cancellationToken);
        var speed = await db.Worlds
            .Where(w => w.Id == village.WorldId)
            .Select(w => w.Speed)
            .SingleAsync(cancellationToken);
        var queue = await db.ConstructionOrders
            .Where(o => o.VillageId == villageId)
            .ToListAsync(cancellationToken);

        db.ConstructionOrders.RemoveRange(village.Settle(queue, until, speed));

        // The concurrency check only runs when the village row itself is written.
        db.Entry(village).Property(v => v.ResourcesUpdatedAt).IsModified = true;
        return village;
    }
}
