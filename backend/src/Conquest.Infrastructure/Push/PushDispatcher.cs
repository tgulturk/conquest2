using System.Text.Json;
using Conquest.Application;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Conquest.Infrastructure.Push;

internal sealed class PushDispatcher(
    ConquestDbContext db, TimeProvider time, PushQueue queue, IPushTransport transport, ILogger<PushDispatcher> logger) : IPushDispatcher
{
    private const int BatchSize = 50;

    /// <summary>News older than this is no longer worth a buzz, after an outage for example.</summary>
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(1);

    private static readonly string[] ResourceNames = ["odun", "kil", "demir"];

    /// <summary>A full store has to drop below this share of its capacity before filling up is news again.</summary>
    private const double RearmBelow = 0.95;

    public async Task QueueFullWarehousesAsync(CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();

        // Resources grow without any event, so this has to look. Only at villages somebody wants to hear about.
        var villages = await db.Villages.AsNoTracking().Include(v => v.Buildings)
            .Where(v => db.PushSubscriptions.Any(s => s.UserId == v.OwnerId && (s.Muted & PushKinds.Warehouse) == 0))
            .ToListAsync(cancellationToken);
        if (villages.Count == 0)
        {
            return;
        }

        var ids = villages.Select(v => v.Id).ToList();
        var orders = (await db.ConstructionOrders.AsNoTracking()
                .Where(o => ids.Contains(o.VillageId)).ToListAsync(cancellationToken))
            .ToLookup(o => o.VillageId);
        var speeds = await db.Worlds.ToDictionaryAsync(w => w.Id, w => w.Speed, cancellationToken);
        var notices = await db.WarehouseNotices
            .Where(n => ids.Contains(n.VillageId)).ToDictionaryAsync(n => n.VillageId, cancellationToken);

        var now = time.GetUtcNow();
        foreach (var village in villages)
        {
            // Untracked: this only works out the amounts, the village row is not touched.
            village.Settle(orders[village.Id], now, speeds[village.WorldId]);
            double[] amounts = [village.Wood, village.Clay, village.Iron];
            if (!notices.TryGetValue(village.Id, out var notice))
            {
                notice = new WarehouseNotice { VillageId = village.Id };
            }

            var before = notice.Full;
            var full = before;
            for (var i = 0; i < amounts.Length; i++)
            {
                if (amounts[i] >= village.Capacity)
                {
                    full |= 1 << i;
                }
                else if (amounts[i] < village.Capacity * RearmBelow)
                {
                    full &= ~(1 << i);
                }
            }

            if (full == before)
            {
                continue;
            }

            notice.Full = full;
            if (!notices.ContainsKey(village.Id))
            {
                db.WarehouseNotices.Add(notice);
            }

            var filled = ResourceNames.Where((_, i) => (full & ~before & (1 << i)) != 0).ToList();
            if (filled.Count > 0)
            {
                queue.WarehouseFull(village.OwnerId!.Value, village, filled);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DispatchPendingAsync(CancellationToken cancellationToken)
    {
        var pending = await db.OutboxPushes.AsNoTracking()
            .OrderBy(p => p.Id).Take(BatchSize).ToListAsync(cancellationToken);
        if (pending.Count == 0)
        {
            return;
        }

        // Removed before sending: a notification may get lost, but is never repeated.
        var ids = pending.Select(p => p.Id).ToList();
        await db.OutboxPushes.Where(p => ids.Contains(p.Id)).ExecuteDeleteAsync(cancellationToken);

        var keys = await PushService.KeysAsync(db, cancellationToken);
        var now = time.GetUtcNow();
        foreach (var push in pending.Where(p => now - p.CreatedAt <= MaxAge))
        {
            var payload = JsonSerializer.Serialize(new { title = push.Title, body = push.Body, tag = push.Tag });
            var subscriptions = await db.PushSubscriptions.AsNoTracking()
                .Where(s => s.UserId == push.UserId && (s.Muted & push.Kind) == 0
                    && db.Users.Any(u => u.Id == s.UserId && (u.LockoutEnd == null || u.LockoutEnd <= now)))
                .ToListAsync(cancellationToken);
            foreach (var subscription in subscriptions)
            {
                try
                {
                    var target = new PushTarget(subscription.Endpoint, subscription.P256dh, subscription.Auth);
                    if (!await transport.SendAsync(target, payload, keys, cancellationToken))
                    {
                        await db.PushSubscriptions.Where(s => s.Id == subscription.Id)
                            .ExecuteDeleteAsync(cancellationToken);
                    }
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogWarning(exception, "Push to subscription {SubscriptionId} failed", subscription.Id);
                }
            }
        }
    }
}
