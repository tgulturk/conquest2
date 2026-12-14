using Conquest.Application;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Conquest.Infrastructure.Villages;

internal sealed class EventProcessor(
    ConquestDbContext db,
    TimeProvider time,
    IVillageNotifier notifier,
    ILogger<EventProcessor> logger) : IEventProcessor
{
    private const int MaxPerRun = 500;

    public async Task ProcessDueAsync(CancellationToken cancellationToken)
    {
        for (var handled = 0; handled < MaxPerRun; handled++)
        {
            db.ChangeTracker.Clear();
            var now = time.GetUtcNow();

            // One at a time in time order, each in its own transaction (SaveChanges).
            var next = await db.Events
                .AsNoTracking()
                .Where(e => e.DueAt <= now)
                .OrderBy(e => e.DueAt).ThenBy(e => e.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (next is null)
            {
                return;
            }

            var village = await db.Villages
                .Include(v => v.Buildings)
                .SingleAsync(v => v.Id == next.VillageId, cancellationToken);
            var speed = await db.Worlds
                .Where(w => w.Id == village.WorldId)
                .Select(w => w.Speed)
                .SingleAsync(cancellationToken);
            var queue = await db.ConstructionOrders
                .Where(o => o.VillageId == village.Id)
                .ToListAsync(cancellationToken);

            var completed = village.Settle(queue, next.DueAt, speed);
            db.ConstructionOrders.RemoveRange(completed);
            db.Entry(village).Property(v => v.ResourcesUpdatedAt).IsModified = true;

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // A command changed the village, and may have applied this event already. Look again.
                logger.LogDebug("Event {EventId} changed while being processed", next.Id);
                continue;
            }

            if (village.OwnerId is { } owner)
            {
                await notifier.VillageChangedAsync(owner, village.Id, cancellationToken);
            }
        }
    }
}
