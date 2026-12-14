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

            List<Village> changed;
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

            foreach (var village in changed)
            {
                if (village.OwnerId is { } owner)
                {
                    await notifier.VillageChangedAsync(owner, village.Id, cancellationToken);
                }
            }
        }
    }

    /// <summary>Makes the changes of one event and returns the villages whose owners should hear of it.</summary>
    private async Task<List<Village>> ApplyAsync(GameEvent next, CancellationToken cancellationToken)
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

                return [village];
            }

            case ResearchOrder research:
            {
                var village = await SettleAsync(research.VillageId, research.DueAt, cancellationToken);
                village.CompleteResearch(research);
                db.Remove(research);
                return [village];
            }

            case ArmyMovement { Returning: true } movement:
            {
                var home = await SettleAsync(movement.VillageId, movement.DueAt, cancellationToken);
                home.Welcome(movement);
                db.Remove(movement);
                return [home];
            }

            case ArmyMovement movement:
            {
                var target = await SettleAsync(movement.TargetVillageId, movement.DueAt, cancellationToken);
                var source = await db.Villages.AsNoTracking()
                    .SingleAsync(v => v.Id == movement.VillageId, cancellationToken);
                var outside = (await db.Movements.AsNoTracking()
                        .Where(m => m.VillageId == target.Id)
                        .ToListAsync(cancellationToken))
                    .Aggregate(Army.None(), (sum, m) => Army.Add(sum, m.Units));

                var luck = Random.Shared.Next(-Battle.MaxLuck, Battle.MaxLuck + 1);
                db.BattleReports.Add(Raid.Resolve(movement, source, target, outside, luck));
                if (movement.Units.All(count => count == 0))
                {
                    db.Remove(movement);
                }

                return [source, target];
            }

            case MerchantTrip { Returning: true } trip:
            {
                var home = await SettleAsync(trip.VillageId, trip.DueAt, cancellationToken);
                home.Welcome(trip);
                db.Remove(trip);
                return [home];
            }

            case MerchantTrip trip:
            {
                var target = await SettleAsync(trip.TargetVillageId, trip.DueAt, cancellationToken);
                var sender = await db.Villages.AsNoTracking()
                    .SingleAsync(v => v.Id == trip.VillageId, cancellationToken);
                db.TradeReports.Add(target.Unload(trip, sender));
                return [sender, target];
            }

            default:
                // A construction: settling the village up to its time completes it.
                return [await SettleAsync(due.VillageId, due.DueAt, cancellationToken)];
        }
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
