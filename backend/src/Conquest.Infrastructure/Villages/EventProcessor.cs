using Conquest.Application;
using Conquest.Domain.Combat;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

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
    Push.PushQueue push,
    ILogger<EventProcessor> logger) : IEventProcessor
{
    public Task ProcessDueAsync(CancellationToken cancellationToken) =>
        ProcessDueAsync(time.GetUtcNow(), cancellationToken);

    public async Task ProcessDueAsync(DateTimeOffset until, CancellationToken cancellationToken)
    {
        while (true)
        {
            db.ChangeTracker.Clear();

            var next = await db.Events
                .AsNoTracking()
                .Where(e => e.DueAt <= until)
                .OrderBy(e => e.DueAt).ThenBy(e => e.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (next is null)
            {
                // Clan changes and the like move the obelisk bonus without any event of its own.
                await ObeliskBonuses.RefreshAsync(db, until, cancellationToken);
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
            catch (DbUpdateException exception) when (
                next is ArmyMovement { Founding: true }
                && exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Somebody took the clearing between the check and the write. Look again: it is taken now,
                // and the settler turns back.
                logger.LogDebug("Clearing of event {EventId} was taken while being processed", next.Id);
                continue;
            }

            // A battle may have changed hands of the obelisk: the bonus follows at the moment of the battle.
            if (next is ArmyMovement { Support: false, Founding: false, Returning: false })
            {
                await ObeliskBonuses.RefreshAsync(db, next.DueAt, cancellationToken);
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

            case ArmyMovement { Founding: true } founding:
                return await ArriveFoundingAsync(founding, cancellationToken);

            // Before the general case: support is not a fight, not even towards a village of the sender.
            case ArmyMovement { Support: true } support:
                return await ArriveSupportAsync(support, cancellationToken);

            case ArmyMovement movement:
                return await ArriveAsync(movement, cancellationToken);

            case MerchantTrip { Returning: true } trip:
            {
                var home = await SettleAsync(trip.VillageId, trip.DueAt, cancellationToken);
                home.Welcome(trip);
                db.Remove(trip);
                return [Changed(home)];
            }

            case MerchantTrip { Exchange: true } trip:
            {
                // At the ministry: swapped on the spot, and the merchants head home with the goods.
                Village.Exchanged(trip);
                return [Changed(await db.Villages.AsNoTracking().SingleAsync(v => v.Id == trip.VillageId, cancellationToken))];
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

    /// <summary>Troops sent to defend a village have got there: they join those of the same home already standing.</summary>
    private async Task<List<(Guid? Owner, Guid Village)>> ArriveSupportAsync(
        ArmyMovement movement, CancellationToken cancellationToken)
    {
        var home = await db.Villages.AsNoTracking().SingleAsync(v => v.Id == movement.VillageId, cancellationToken);
        var host = await db.Villages.AsNoTracking().SingleAsync(v => v.Id == movement.TargetVillageId, cancellationToken);

        // Only the holder and the holder's clan defend the obelisk; if it changed hands on the way, the troops go home.
        if (host.IsObelisk
            && (host.ObeliskHolderId is not { } holder
                || (holder != home.OwnerId && !await SameClanAsync(home.OwnerId, holder, cancellationToken))))
        {
            Village.TurnBack(movement);
            return [Changed(home)];
        }

        var standing = await db.Stationed
            .SingleOrDefaultAsync(s => s.HomeVillageId == home.Id && s.HostVillageId == host.Id, cancellationToken);
        if (standing is null)
        {
            db.Stationed.Add(new Stationed { HomeVillageId = home.Id, HostVillageId = host.Id, Units = movement.Units });
        }
        else
        {
            standing.Units = Army.Add(standing.Units, movement.Units);
        }

        if (host.OwnerId is { } owner && owner != home.OwnerId)
        {
            push.SupportArrived(owner, host);
        }

        db.Remove(movement);
        return [Changed(home), Changed(host)];
    }

    /// <summary>
    /// A settler has reached its clearing. If somebody stands there by now, it turns back and the right to
    /// found stays unspent; otherwise the village is founded, and the right is spent for good.
    /// </summary>
    private async Task<List<(Guid? Owner, Guid Village)>> ArriveFoundingAsync(
        ArmyMovement movement, CancellationToken cancellationToken)
    {
        var home = await SettleAsync(movement.VillageId, movement.DueAt, cancellationToken);
        if (home.OwnerId is not { } owner)
        {
            // The account was deleted while the settler walked: nobody is left to found for.
            db.Remove(movement);
            return [Changed(home)];
        }

        var mapSize = await db.Worlds.Where(w => w.Id == home.WorldId).Select(w => w.MapSize)
            .SingleAsync(cancellationToken);
        var (x, y) = (movement.TargetX!.Value, movement.TargetY!.Value);
        if (!Village.IsClearing(x, y, mapSize)
            || await db.Villages.AnyAsync(v => v.WorldId == home.WorldId && v.X == x && v.Y == y, cancellationToken))
        {
            Village.TurnBack(movement);
            return [Changed(home)];
        }

        var userName = await db.Users.Where(u => u.Id == owner).Select(u => u.UserName).SingleAsync(cancellationToken);
        var owned = await db.Villages.CountAsync(v => v.OwnerId == owner, cancellationToken);
        var name = owned == 0 ? $"{userName} köyü" : $"{userName} köyü {owned + 1}";
        var founded = Village.Found(home.WorldId, owner, name, x, y, movement.DueAt);
        home.HasFounded = true;
        db.Villages.Add(founded);
        db.Remove(movement);
        return [Changed(home), Changed(founded)];
    }

    private async Task<List<(Guid? Owner, Guid Village)>> ArriveAsync(
        ArmyMovement movement, CancellationToken cancellationToken)
    {
        var target = await SettleAsync(movement.TargetVillageId, movement.DueAt, cancellationToken);
        var source = await db.Villages.AsNoTracking()
            .SingleAsync(v => v.Id == movement.VillageId, cancellationToken);
        var defender = target.IsObelisk ? target.ObeliskHolderId : target.OwnerId;

        // The obelisk is closed to attack for a while after it changes hands; an army that arrives then goes home.
        if (target.IsObelisk && target.ObeliskProtectedUntil is { } protectedUntil && protectedUntil > movement.DueAt)
        {
            Village.TurnBack(movement);
            return [Changed(source)];
        }

        // Nobody fights their own village, nor a clanmate's: who left the clan to set out and came back
        // while the army walked gets the army back.
        if (defender is not null
            && (defender == source.OwnerId
                || await db.ClanMembers.AnyAsync(m => m.UserId == source.OwnerId
                    && db.ClanMembers.Any(o => o.UserId == defender && o.ClanId == m.ClanId), cancellationToken)))
        {
            Village.TurnBack(movement);
            return [Changed(source)];
        }

        var outside = (await db.Movements.AsNoTracking()
                .Where(m => m.VillageId == target.Id)
                .ToListAsync(cancellationToken))
            .Aggregate(Army.None(), (sum, m) => Army.Add(sum, m.Units));

        // Troops of the target standing in other villages are outside too, for a spy to count.
        outside = (await db.Stationed.AsNoTracking()
                .Where(s => s.HomeVillageId == target.Id)
                .ToListAsync(cancellationToken))
            .Aggregate(outside, (sum, s) => Army.Add(sum, s.Units));

        // Other villages' troops standing here defend it. The attacker's own, if any got here after it set out, stand aside.
        var standing = await db.Stationed
            .Where(s => s.HostVillageId == target.Id)
            .ToListAsync(cancellationToken);
        var supporting = new List<(Stationed Row, Village Home)>();
        foreach (var row in standing)
        {
            var home = await db.Villages.AsNoTracking().SingleAsync(v => v.Id == row.HomeVillageId, cancellationToken);
            if (home.OwnerId is null || home.OwnerId != source.OwnerId)
            {
                supporting.Add((row, home));
            }
        }

        var speed = await db.Worlds.Where(w => w.Id == target.WorldId).Select(w => w.Speed)
            .SingleAsync(cancellationToken);

        var luck = Random.Shared.Next(-Battle.MaxLuck, Battle.MaxLuck + 1);
        var drop = Random.Shared.Next(Raid.MinLoyaltyDrop, Raid.MaxLoyaltyDrop + 1);
        var arrivedAt = movement.DueAt;
        var bonusOf = await ObeliskBonuses.OfAsync(db, target.WorldId, cancellationToken);
        var result = Raid.ResolveWithSupport(
            movement, source, target, supporting, outside, luck, drop,
            !target.IsObelisk && (defender is null || !target.IsCapital), speed, bonusOf);
        var report = result.Report;
        db.BattleReports.Add(report);
        var changed = new List<(Guid? Owner, Guid Village)> { Changed(source), Changed(target), (defender, target.Id) };

        // Every village that stood in the defence reads the battle as it went for its own troops.
        foreach (var army in result.Supporters)
        {
            // The holder of the obelisk already reads the battle as the defender; the garrison does not add a second copy.
            if (army.Home.OwnerId is { } owner && !(target.IsObelisk && owner == defender))
            {
                db.BattleReports.Add(report.ForSupporter(owner, army.Units, army.Losses, bonusOf(owner)));
            }

            changed.Add(Changed(army.Home));
        }

        foreach (var (row, _) in supporting.Where(s => s.Row.Units.All(count => count == 0)))
        {
            db.Stationed.Remove(row);
        }

        // Whoever beats the garrison of the obelisk holds it, and the survivors stay to defend it.
        if (target.IsObelisk && report.AttackerWon && source.OwnerId is { } taker)
        {
            var minutes = await db.Worlds.Where(w => w.Id == target.WorldId).Select(w => w.ObeliskProtectionMinutes)
                .SingleAsync(cancellationToken);
            target.ObeliskHolderId = taker;
            target.ObeliskProtectedUntil = arrivedAt.AddMinutes(minutes);
            target.Units = Army.None();
            var own = await db.Stationed
                .SingleOrDefaultAsync(s => s.HomeVillageId == source.Id && s.HostVillageId == target.Id, cancellationToken);
            if (own is null)
            {
                db.Stationed.Add(new Stationed { HomeVillageId = source.Id, HostVillageId = target.Id, Units = movement.Units });
            }
            else
            {
                own.Units = Army.Add(own.Units, movement.Units);
            }

            movement.Units = Army.None();
        }

        if (movement.Units.All(count => count == 0))
        {
            db.Remove(movement);
        }

        if (report.Conquered)
        {
            // Rule C8: what the old owner had under way here is gone, troops outside included.
            await db.DropEventsAsync(target.Id, cancellationToken);
            db.Stationed.RemoveRange(await db.Stationed
                .Where(s => s.HomeVillageId == target.Id).ToListAsync(cancellationToken));

            // Other villages' troops that outlived the fight go home; the new owner is not their friend.
            foreach (var (row, home) in supporting.Where(s => s.Row.Units.Any(count => count > 0)))
            {
                db.Movements.Add(Village.Dismiss(row, home, target, arrivedAt, speed));
                db.Stationed.Remove(row);
            }
        }

        return changed;
    }

    private async Task<bool> SameClanAsync(Guid? first, Guid second, CancellationToken cancellationToken) =>
        first is { } user
        && await db.ClanMembers.AnyAsync(m => m.UserId == user
            && db.ClanMembers.Any(o => o.UserId == second && o.ClanId == m.ClanId), cancellationToken);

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

        var completed = village.Settle(queue, until, speed);
        db.ConstructionOrders.RemoveRange(completed);
        if (completed.Count > 0 && village.OwnerId is { } owner)
        {
            push.ConstructionDone(owner, village);
        }

        // The concurrency check only runs when the village row itself is written.
        db.Entry(village).Property(v => v.ResourcesUpdatedAt).IsModified = true;
        return village;
    }
}
