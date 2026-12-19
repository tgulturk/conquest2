using System.Linq.Expressions;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Combat;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Conquest.Infrastructure.Villages;

internal sealed class VillageService(
    ConquestDbContext db, TimeProvider time, IEventProcessor events, IVillageNotifier notifier, Push.PushQueue push,
    IRuntimeSettings settings, ILogger<VillageService> logger)
    : IVillageService
{
    private const string NotFound = "NotFound";
    private const int Attempts = 3;
    private const int ReportCount = 50;

    public Task<IReadOnlyList<VillageState>> OwnedByAsync(Guid userId, CancellationToken cancellationToken) =>
        StatesAsync(v => v.OwnerId == userId, cancellationToken);

    public async Task<VillageState?> StateOfAsync(Guid villageId, CancellationToken cancellationToken) =>
        (await StatesAsync(v => v.Id == villageId, cancellationToken)).SingleOrDefault();

    private static bool IsScoutOnly(int[] units)
    {
        var spy = UnitIds.Spy - 1;
        return units.Where((count, i) => i != spy && count > 0).Any() is false;
    }

    private async Task<IReadOnlyList<VillageState>> StatesAsync(
        Expression<Func<Village, bool>> which, CancellationToken cancellationToken)
    {
        await events.ProcessDueAsync(cancellationToken);
        db.ChangeTracker.Clear();

        var villages = await db.Villages
            .AsNoTracking()
            .Include(v => v.Buildings.OrderBy(b => b.BuildingId))
            .Where(which)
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
            // A scouting-only attack is not seen coming; the defender hears of it only if a spy is caught.
            movements.RemoveAll(m => m.VillageId != village.Id && !m.Support && IsScoutOnly(m.Units));
            // Own merchants, and goods on the way here.
            var trades = await db.Trades
                .AsNoTracking()
                .Where(t => t.VillageId == village.Id || (t.TargetVillageId == village.Id && !t.Returning))
                .OrderBy(t => t.DueAt).ThenBy(t => t.Id)
                .ToListAsync(cancellationToken);
            var offers = await db.TradeOffers
                .AsNoTracking()
                .Where(o => o.VillageId == village.Id)
                .ToListAsync(cancellationToken);
            var abroad = await db.Stationed
                .AsNoTracking()
                .Where(s => s.HomeVillageId == village.Id)
                .OrderBy(s => s.Id)
                .ToListAsync(cancellationToken);
            var hosting = await db.Stationed
                .AsNoTracking()
                .Where(s => s.HostVillageId == village.Id)
                .OrderBy(s => s.Id)
                .ToListAsync(cancellationToken);
            var otherIds = movements
                .Select(m => m.VillageId == village.Id ? m.TargetVillageId : m.VillageId)
                .Concat(abroad.Select(s => s.HostVillageId))
                .Concat(hosting.Select(s => s.HomeVillageId))
                .Concat(trades.Select(t => t.VillageId == village.Id ? t.TargetVillageId : t.VillageId))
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
                village, queue.Except(completed).ToList(), training, research, movements, abroad, hosting, trades,
                offers, others, speed, now, settings.Exchange));
        }

        return states;
    }

    public async Task<(string? Error, AdminResources? Old)> SetResourcesAsync(
        Guid villageId, AdminResources resources, CancellationToken cancellationToken)
    {
        double[] wanted = [resources.Wood, resources.Clay, resources.Iron];
        if (!wanted.All(amount => amount is >= 0 and <= 1e12))
        {
            return ("InvalidAmount", null);
        }

        AdminResources? old = null;
        var error = await ChangeAsync(null, villageId, context =>
        {
            var village = context.Village;
            old = new AdminResources(village.Wood, village.Clay, village.Iron);
            (village.Wood, village.Clay, village.Iron) = (resources.Wood, resources.Clay, resources.Iron);
            return null;
        }, cancellationToken);
        return (error, old);
    }

    public async Task<(string? Error, int[]? Old)> SetUnitsAsync(
        Guid villageId, int[] units, CancellationToken cancellationToken)
    {
        if (units is not { Length: UnitIds.Count } || !units.All(count => count is >= 0 and <= 10_000_000))
        {
            return ("InvalidCount", null);
        }

        int[]? old = null;
        var error = await ChangeAsync(null, villageId, context =>
        {
            old = context.Village.Units;
            context.Village.Units = units.ToArray();
            return null;
        }, cancellationToken);
        return (error, old);
    }

    public async Task<(string? Error, IReadOnlyList<AdminBuilding>? Old)> SetBuildingsAsync(
        Guid villageId, IReadOnlyList<AdminBuilding> levels, CancellationToken cancellationToken)
    {
        var known = GameRules.Buildings.Select(b => b.BID).ToHashSet();
        if (levels.Select(l => l.Id).Distinct().Count() != levels.Count || !levels.All(l => known.Contains(l.Id)))
        {
            return ("InvalidBuilding", null);
        }

        if (!levels.All(l => l.Level >= GameRules.LowestLevel(l.Id) && l.Level <= GameRules.MaxLevel(l.Id)))
        {
            return ("InvalidLevel", null);
        }

        IReadOnlyList<AdminBuilding>? old = null;
        var error = await ChangeAsync(null, villageId, context =>
        {
            var village = context.Village;
            old = village.Buildings.Select(b => new AdminBuilding(b.BuildingId, b.Level)).ToList();
            foreach (var wanted in levels)
            {
                var row = village.Buildings.SingleOrDefault(b => b.BuildingId == wanted.Id);
                if (row is null)
                {
                    if (wanted.Level > 0)
                    {
                        village.Buildings.Add(new VillageBuilding { BuildingId = wanted.Id, Level = wanted.Level });
                    }
                }
                else if (wanted.Level == 0)
                {
                    village.Buildings.Remove(row);
                    db.Remove(row);
                }
                else
                {
                    row.Level = wanted.Level;
                }
            }

            return null;
        }, cancellationToken);
        return (error, old);
    }

    public async Task<(string? Error, AdminConstruction? Old)> FinishConstructionAsync(
        Guid villageId, long orderId, CancellationToken cancellationToken)
    {
        AdminConstruction? old = null;
        var error = await ChangeAsync(null, villageId, context =>
        {
            if (context.Construction.SingleOrDefault(o => o.Id == orderId) is { } order)
            {
                old = new AdminConstruction(order.Id, order.BuildingId, order.TargetLevel, order.DueAt);
            }

            return context.Village.Finish(orderId, context.Construction, context.Now)?.ToString();
        }, cancellationToken);
        return (error, old);
    }

    public async Task<(string? Error, AdminTraining? Old)> FinishTrainingAsync(
        Guid villageId, long orderId, CancellationToken cancellationToken)
    {
        AdminTraining? old = null;
        var error = await ChangeAsync(null, villageId, context =>
        {
            var order = context.Training.SingleOrDefault(o => o.Id == orderId);
            if (order is not null)
            {
                old = new AdminTraining(order.Id, order.UnitId, order.Remaining, order.DueAt, order.EndsAt);
            }

            var refused = context.Village.FinishTraining(orderId, context.Training, context.Now);
            if (refused is null)
            {
                db.TrainingOrders.Remove(order!);
            }

            return refused?.ToString();
        }, cancellationToken);
        return (error, old);
    }

    public async Task<(string? Error, AdminResearch? Old)> FinishResearchAsync(
        Guid villageId, long orderId, CancellationToken cancellationToken)
    {
        AdminResearch? old = null;
        var error = await ChangeAsync(null, villageId, context =>
        {
            if (context.Research.SingleOrDefault(o => o.Id == orderId) is not { } order)
            {
                return NotFound;
            }

            old = new AdminResearch(order.Id, order.UnitId, order.DueAt);
            order.DueAt = context.Now;
            return null;
        }, cancellationToken);
        return (error, old);
    }

    public async Task<IReadOnlyList<BattleReport>> ReportsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await events.ProcessDueAsync(cancellationToken);

        return await db.BattleReports
            .AsNoTracking()
            .Where(r => (r.AttackerId == userId && !r.AttackerDeleted)
                || (r.DefenderId == userId && r.DefenderInformed && !r.DefenderDeleted))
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
                unitId, count, context.Training, context.Marching, context.Now, context.Speed, context.Abroad);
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
        Guid userId, Guid villageId, int x, int y, int[] units, int? targetBuildingId,
        CancellationToken cancellationToken)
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

            if ((target.IsObelisk ? target.ObeliskHolderId : target.OwnerId) is { } defender && defender != userId
                && db.ClanMembers.Any(m => m.UserId == userId
                    && db.ClanMembers.Any(o => o.UserId == defender && o.ClanId == m.ClanId)))
            {
                return "SameClan";
            }

            // The attacker's own troops standing there would be fighting themselves: they have to come home first.
            if (db.Stationed.Any(s => s.HostVillageId == target.Id
                && db.Villages.Any(v => v.Id == s.HomeVillageId && v.OwnerId == userId)))
            {
                return "OwnSupport";
            }

            var (movement, refused) = context.Village.Attack(target, units, context.Now, context.Speed, targetBuildingId);
            if (movement is not null)
            {
                db.Movements.Add(movement);
                if (target.OwnerId is { } attacked && attacked != userId)
                {
                    push.AttackComing(attacked, target);
                }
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

    /// <summary>Sends the village's settler to found a village on an empty clearing.</summary>
    public Task<string?> FoundAsync(Guid userId, Guid villageId, int x, int y, CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, context =>
        {
            var worldId = context.Village.WorldId;
            var mapSize = db.Worlds.Where(w => w.Id == worldId).Select(w => w.MapSize).Single();
            // A clearing is taken by a village, and also by a settler already on its way there.
            var occupied = db.Villages.Any(v => v.WorldId == worldId && v.X == x && v.Y == y)
                || db.Movements.Any(m => m.Founding && !m.Returning && m.TargetX == x && m.TargetY == y);

            var (movement, error) = context.Village.SendSettler(x, y, mapSize, occupied, context.Now, context.Speed);
            if (movement is not null)
            {
                db.Movements.Add(movement);
            }

            return error?.ToString();
        }, cancellationToken);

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

    public async Task<string?> SupportAsync(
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
                return nameof(SupportError.NoVillageThere);
            }

            if (target.IsObelisk && target.ObeliskHolderId is { } holder && holder != userId
                && !db.ClanMembers.Any(m => m.UserId == userId
                    && db.ClanMembers.Any(o => o.UserId == holder && o.ClanId == m.ClanId)))
            {
                return nameof(SupportError.ObeliskNotYours);
            }

            var (movement, refused) = context.Village.Support(target, units, context.Now, context.Speed);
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

    public async Task<string?> CallBackAsync(
        Guid userId, Guid villageId, long stationedId, CancellationToken cancellationToken)
    {
        Guid? hostOwner = null;
        var hostId = Guid.Empty;
        var error = await ChangeAsync(userId, villageId, context =>
        {
            if (context.Abroad.SingleOrDefault(s => s.Id == stationedId) is not { } stationed)
            {
                return NotFound;
            }

            var host = db.Villages.AsNoTracking().Single(v => v.Id == stationed.HostVillageId);
            db.Movements.Add(Village.Dismiss(stationed, context.Village, host, context.Now, context.Speed));
            db.Stationed.Remove(stationed);
            (hostOwner, hostId) = (host.OwnerId, host.Id);
            return null;
        }, cancellationToken);

        if (error is null && hostOwner is { } owner)
        {
            await notifier.VillageChangedAsync(owner, hostId, cancellationToken);
        }

        return error;
    }

    public async Task<string?> SendAwayAsync(
        Guid userId, Guid villageId, long stationedId, CancellationToken cancellationToken)
    {
        Guid? homeOwner = null;
        var homeId = Guid.Empty;
        var error = await ChangeAsync(userId, villageId, context =>
        {
            var stationed = db.Stationed.SingleOrDefault(s => s.Id == stationedId && s.HostVillageId == villageId);
            if (stationed is null)
            {
                return NotFound;
            }

            var home = db.Villages.AsNoTracking().Single(v => v.Id == stationed.HomeVillageId);
            db.Movements.Add(Village.Dismiss(stationed, home, context.Village, context.Now, context.Speed));
            db.Stationed.Remove(stationed);
            (homeOwner, homeId) = (home.OwnerId, home.Id);
            return null;
        }, cancellationToken);

        if (error is null && homeOwner is { } owner)
        {
            await notifier.VillageChangedAsync(owner, homeId, cancellationToken);
        }

        return error;
    }

    public Task<string?> ExchangeAsync(
        Guid userId, Guid villageId, ResourceKind give, ResourceKind want, int wantAmount,
        CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, context =>
        {
            var (trip, refused) = context.Village.Swap(
                give, want, wantAmount, settings.Exchange, context.Trading, context.Offers, context.Now, context.Speed);
            if (trip is not null)
            {
                db.Trades.Add(trip);
            }

            return refused?.ToString();
        }, cancellationToken);

    public async Task<string?> SendAsync(
        Guid userId, Guid villageId, int x, int y, int wood, int clay, int iron, CancellationToken cancellationToken)
    {
        Guid? targetOwner = null;
        var targetId = Guid.Empty;
        var error = await ChangeAsync(userId, villageId, context =>
        {
            var target = db.Villages.AsNoTracking()
                .SingleOrDefault(v => v.WorldId == context.Village.WorldId && v.X == x && v.Y == y);
            if (target is null)
            {
                return nameof(TradeError.NoVillageThere);
            }

            var (trip, refused) = context.Village.Send(
                target, wood, clay, iron, context.Trading, context.Offers, context.Now, context.Speed);
            if (trip is not null)
            {
                db.Trades.Add(trip);
                (targetOwner, targetId) = (target.OwnerId, target.Id);
            }

            return refused?.ToString();
        }, cancellationToken);

        if (error is null && targetOwner is { } owner)
        {
            await notifier.VillageChangedAsync(owner, targetId, cancellationToken);
            if (owner != userId)
            {
                await FlagSharedAddressAsync(userId, owner, cancellationToken);
            }
        }

        return error;
    }

    /// <summary>
    /// Goods between accounts that sign in from one address may be one person feeding themselves, or a family.
    /// Only logged, for a person to look at; the trade stands.
    /// </summary>
    private async Task FlagSharedAddressAsync(Guid sender, Guid receiver, CancellationToken cancellationToken)
    {
        var since = time.GetUtcNow() - TimeSpan.FromDays(30);
        var shared = await db.LoginRecords.AnyAsync(
            mine => mine.UserId == sender && mine.Succeeded && mine.At > since
                && db.LoginRecords.Any(theirs => theirs.UserId == receiver && theirs.Succeeded && theirs.At > since
                    && theirs.IpAddress == mine.IpAddress),
            cancellationToken);
        if (shared)
        {
            logger.LogWarning(
                "Trade between accounts that share a sign-in address: {SenderId} to {ReceiverId}", sender, receiver);
        }
    }

    public async Task<string?> RecallTradeAsync(
        Guid userId, Guid villageId, long tripId, CancellationToken cancellationToken)
    {
        var targetId = Guid.Empty;
        var error = await ChangeAsync(userId, villageId, context =>
        {
            if (context.Trading.SingleOrDefault(t => t.Id == tripId) is not { } trip)
            {
                return NotFound;
            }

            targetId = trip.TargetVillageId;
            return context.Village.Recall(trip, context.Now)?.ToString();
        }, cancellationToken);

        if (error is null
            && await db.Villages.Where(v => v.Id == targetId).Select(v => v.OwnerId)
                .SingleAsync(cancellationToken) is { } owner)
        {
            await notifier.VillageChangedAsync(owner, targetId, cancellationToken);
        }

        return error;
    }

    public async Task<IReadOnlyList<OpenOffer>?> OffersAsync(
        Guid userId, Guid villageId, CancellationToken cancellationToken)
    {
        await events.ProcessDueAsync(cancellationToken);

        var here = await db.Villages.AsNoTracking()
            .SingleOrDefaultAsync(v => v.Id == villageId && v.OwnerId == userId, cancellationToken);
        if (here is null)
        {
            return null;
        }

        var rows = await (
            from offer in db.TradeOffers.AsNoTracking()
            join village in db.Villages.AsNoTracking() on offer.VillageId equals village.Id
            join owner in db.Users on offer.OwnerId equals owner.Id
            where village.WorldId == here.WorldId && village.OwnerId == offer.OwnerId
            orderby offer.CreatedAt descending, offer.Id descending
            select new { offer, village, owner.UserName }).ToListAsync(cancellationToken);
        var speed = await SpeedOfAsync(here, cancellationToken);

        return rows
            .Select(row => new OpenOffer(
                row.offer, row.village, row.UserName!, row.offer.OwnerId == userId,
                row.village.Id == here.Id ? 0 : Village.TradeSeconds(row.village, here, speed)))
            .ToList();
    }

    public Task<string?> OfferAsync(
        Guid userId, Guid villageId, ResourceKind give, int giveAmount, ResourceKind want, int wantAmount,
        CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, context =>
        {
            var (offer, refused) = context.Village.Offer(
                give, giveAmount, want, wantAmount, context.Trading, context.Offers, context.Now);
            if (offer is not null)
            {
                db.TradeOffers.Add(offer);
            }

            return refused?.ToString();
        }, cancellationToken);

    public Task<string?> WithdrawOfferAsync(
        Guid userId, Guid villageId, long offerId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, villageId, context =>
        {
            if (context.Offers.SingleOrDefault(o => o.Id == offerId) is not { } offer)
            {
                return NotFound;
            }

            context.Village.Withdraw(offer);
            db.TradeOffers.Remove(offer);
            return null;
        }, cancellationToken);

    public async Task<string?> AcceptOfferAsync(
        Guid userId, Guid villageId, long offerId, CancellationToken cancellationToken)
    {
        Guid makerOwner = Guid.Empty, makerId = Guid.Empty;
        var error = await ChangeAsync(userId, villageId, context =>
        {
            // Tracked: of two players accepting at once, only one gets to remove it.
            var offer = db.TradeOffers.SingleOrDefault(o => o.Id == offerId);
            var maker = offer is null ? null : db.Villages.AsNoTracking().SingleOrDefault(v =>
                v.Id == offer.VillageId && v.OwnerId == offer.OwnerId && v.WorldId == context.Village.WorldId);
            if (offer is null || maker is null)
            {
                return NotFound;
            }

            var (trips, refused) = context.Village.Accept(
                offer, maker, context.Trading, context.Offers, context.Now, context.Speed);
            if (trips is not null)
            {
                db.Trades.AddRange(trips);
                db.TradeOffers.Remove(offer);
                if (offer.OwnerId != userId)
                {
                    push.OfferAccepted(offer.OwnerId, maker);
                }

                (makerOwner, makerId) = (offer.OwnerId, maker.Id);
            }

            return refused?.ToString();
        }, cancellationToken);

        if (error is null)
        {
            await notifier.VillageChangedAsync(makerOwner, makerId, cancellationToken);
            await FlagSharedAddressAsync(userId, makerOwner, cancellationToken);
        }

        return error;
    }

    public async Task<IReadOnlyList<TradeReport>> TradeReportsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await events.ProcessDueAsync(cancellationToken);

        return await db.TradeReports
            .AsNoTracking()
            .Where(r => (r.SenderId == userId && !r.SenderDeleted) || (r.ReceiverId == userId && !r.ReceiverDeleted))
            .OrderByDescending(r => r.At).ThenByDescending(r => r.Id)
            .Take(ReportCount)
            .ToListAsync(cancellationToken);
    }

    public async Task MarkReportsAsync(Guid userId, long[] ids, bool delete, CancellationToken cancellationToken)
    {
        var chosen = db.BattleReports.Where(r => ids.Contains(r.Id));
        var attacked = chosen.Where(r => r.AttackerId == userId);
        var defended = chosen.Where(r => r.DefenderId == userId);

        if (delete)
        {
            await attacked.ExecuteUpdateAsync(set => set.SetProperty(r => r.AttackerDeleted, true), cancellationToken);
            await defended.ExecuteUpdateAsync(set => set.SetProperty(r => r.DefenderDeleted, true), cancellationToken);
        }
        else
        {
            await attacked.ExecuteUpdateAsync(set => set.SetProperty(r => r.AttackerRead, true), cancellationToken);
            await defended.ExecuteUpdateAsync(set => set.SetProperty(r => r.DefenderRead, true), cancellationToken);
        }
    }

    public async Task MarkTradeReportsAsync(Guid userId, long[] ids, bool delete, CancellationToken cancellationToken)
    {
        var chosen = db.TradeReports.Where(r => ids.Contains(r.Id));
        var sent = chosen.Where(r => r.SenderId == userId);
        var received = chosen.Where(r => r.ReceiverId == userId);

        if (delete)
        {
            await sent.ExecuteUpdateAsync(set => set.SetProperty(r => r.SenderDeleted, true), cancellationToken);
            await received.ExecuteUpdateAsync(set => set.SetProperty(r => r.ReceiverDeleted, true), cancellationToken);
        }
        else
        {
            await sent.ExecuteUpdateAsync(set => set.SetProperty(r => r.SenderRead, true), cancellationToken);
            await received.ExecuteUpdateAsync(set => set.SetProperty(r => r.ReceiverRead, true), cancellationToken);
        }
    }

    public async Task<MapState> MapAsync(Guid userId, CancellationToken cancellationToken)
    {
        var worldId = await db.Villages
            .Where(v => v.OwnerId == userId)
            .Select(v => (int?)v.WorldId)
            .FirstOrDefaultAsync(cancellationToken) ?? World.DefaultId;
        var size = await db.Worlds.Where(w => w.Id == worldId).Select(w => w.MapSize).SingleAsync(cancellationToken);
        var villages = await db.Villages
            .AsNoTracking()
            .Include(v => v.Buildings)
            .Where(v => v.WorldId == worldId)
            .ToListAsync(cancellationToken);
        var owners = await db.Users
            .Where(u => db.Villages.Any(v => v.WorldId == worldId && (v.OwnerId == u.Id || v.ObeliskHolderId == u.Id)))
            .ToDictionaryAsync(u => u.Id, u => u.UserName!, cancellationToken);

        var totals = villages
            .Where(v => v.OwnerId is not null)
            .GroupBy(v => v.OwnerId!.Value)
            .ToDictionary(g => g.Key, g => (Points: g.Sum(v => v.Points), Count: g.Count()));

        var memberships = await db.ClanMembers.AsNoTracking()
            .Join(db.Clans, m => m.ClanId, c => c.Id, (m, c) => new { m.UserId, Clan = c })
            .ToDictionaryAsync(x => x.UserId, x => x.Clan, cancellationToken);
        var mine = memberships.GetValueOrDefault(userId)?.Id;
        var relations = mine is { } own
            ? (await db.ClanRelations.AsNoTracking()
                .Where(r => (r.ClanA == own || r.ClanB == own) && !(r.Kind == Diplomacy.Ally && r.Pending))
                .ToListAsync(cancellationToken))
                .ToDictionary(r => r.ClanA == own ? r.ClanB : r.ClanA, r => r.Kind)
            : [];

        // The obelisk answers to its holder.
        static Guid? Holder(Village v) => v.IsObelisk ? v.ObeliskHolderId : v.OwnerId;

        string Relation(Village v, Clan? clan) =>
            Holder(v) is not { } owner ? "Bandit"
            : owner == userId ? "Own"
            : clan is null ? "Neutral"
            : clan.Id == mine ? "Clan"
            : relations.TryGetValue(clan.Id, out var kind) ? kind.ToString() : "Neutral";

        return new MapState(size, villages
            .Select(v =>
            {
                var clan = Holder(v) is { } member ? memberships.GetValueOrDefault(member) : null;
                return new MapVillage(
                    v.Id, v.Name, v.X, v.Y,
                    Holder(v) is { } owner ? owners.GetValueOrDefault(owner) : null,
                    v.OwnerId == userId,
                    v.Points,
                    v.OwnerId is { } o1 ? totals[o1].Points : 0,
                    v.OwnerId is { } o2 ? totals[o2].Count : 0,
                    clan?.Id, clan?.Name, clan?.Tag, Relation(v, clan), v.IsObelisk);
            })
            .ToList());
    }

    public async Task<ObeliskInfo?> ObeliskAsync(Guid userId, CancellationToken cancellationToken)
    {
        var worldId = await db.Villages
            .Where(v => v.OwnerId == userId)
            .Select(v => (int?)v.WorldId)
            .FirstOrDefaultAsync(cancellationToken) ?? World.DefaultId;
        var obelisk = await db.Villages.AsNoTracking()
            .FirstOrDefaultAsync(v => v.WorldId == worldId && v.IsObelisk, cancellationToken);
        if (obelisk is null)
        {
            return null;
        }

        var percent = await db.Worlds.Where(w => w.Id == worldId).Select(w => w.ObeliskBonusPercent)
            .SingleAsync(cancellationToken);
        var clanOf = async (Guid user) => await db.ClanMembers.AsNoTracking()
            .Where(m => m.UserId == user)
            .Join(db.Clans, m => m.ClanId, c => c.Id, (m, c) => c)
            .FirstOrDefaultAsync(cancellationToken);

        var holderId = obelisk.ObeliskHolderId;
        var holder = holderId is { } h ? await db.Users.Where(u => u.Id == h).Select(u => u.UserName).SingleOrDefaultAsync(cancellationToken) : null;
        var holderClan = holderId is { } hc ? await clanOf(hc) : null;
        var viewerClan = await clanOf(userId);
        var visible = holderId is not null && (holderId == userId || (holderClan is not null && holderClan.Id == viewerClan?.Id));

        IReadOnlyList<ObeliskSupporter>? supporters = null;
        if (visible)
        {
            var rows = await (
                from s in db.Stationed.AsNoTracking()
                join home in db.Villages.AsNoTracking() on s.HomeVillageId equals home.Id
                join u in db.Users on home.OwnerId equals u.Id
                where s.HostVillageId == obelisk.Id
                select new { Player = u.UserName!, s.Units }).ToListAsync(cancellationToken);
            supporters = rows
                .GroupBy(r => r.Player)
                .Select(g => new ObeliskSupporter(
                    g.Key,
                    g.Select(r => r.Units).Aggregate(Army.None(), (sum, units) => sum.Zip(units, (a, b) => a + b).ToArray())))
                .Where(s => s.Units.Any(count => count > 0))
                .OrderByDescending(s => s.Units.Sum())
                .ToList();
        }

        return new ObeliskInfo(
            holder, holderClan?.Name, holderClan?.Tag, percent, obelisk.ObeliskProtectedUntil, visible, supporters);
    }

    private sealed record CommandContext(
        Village Village,
        List<ConstructionOrder> Construction,
        List<TrainingOrder> Training,
        List<ResearchOrder> Research,
        List<ArmyMovement> Marching,
        List<Stationed> Abroad,
        List<MerchantTrip> Trading,
        List<TradeOffer> Offers,
        double Speed,
        DateTimeOffset Now);

    /// <summary>
    /// Applies what has fallen due, then the command, and saves it. If someone else changed the village
    /// meanwhile, starts again from what is now stored. A null user is the admin, who may change any village.
    /// </summary>
    private async Task<string?> ChangeAsync(
        Guid? userId,
        Guid villageId,
        Func<CommandContext, string?> command,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            // One reading of the clock for both: an attack that lands while the due events are being
            // applied or the village is being read is after this command, not before it.
            var now = time.GetUtcNow();
            await events.ProcessDueAsync(now, cancellationToken);
            db.ChangeTracker.Clear();

            var village = await db.Villages
                .Include(v => v.Buildings)
                .SingleOrDefaultAsync(v => v.Id == villageId && (userId == null || v.OwnerId == userId), cancellationToken);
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
            var abroad = await db.Stationed
                .Where(s => s.HomeVillageId == villageId)
                .ToListAsync(cancellationToken);
            var trading = await db.Trades
                .Where(t => t.VillageId == villageId)
                .ToListAsync(cancellationToken);
            var offers = await db.TradeOffers
                .Where(o => o.VillageId == villageId)
                .ToListAsync(cancellationToken);
            var speed = await SpeedOfAsync(village, cancellationToken);

            foreach (var completed in village.Settle(construction, now, speed))
            {
                db.ConstructionOrders.Remove(completed);
                construction.Remove(completed);
            }

            var error = command(new CommandContext(village, construction, training, research, marching, abroad, trading, offers, speed, now));

            // The concurrency check only runs when the village row itself is written.
            db.Entry(village).Property(v => v.ResourcesUpdatedAt).IsModified = true;

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                if (attempt < Attempts)
                {
                    continue;
                }

                return "TryAgain";
            }

            if (village.OwnerId is { } owner)
            {
                await notifier.VillageChangedAsync(owner, villageId, cancellationToken);
            }

            return error;
        }
    }

    private Task<double> SpeedOfAsync(Village village, CancellationToken cancellationToken) =>
        db.Worlds.Where(w => w.Id == village.WorldId).Select(w => w.Speed).SingleAsync(cancellationToken);
}
