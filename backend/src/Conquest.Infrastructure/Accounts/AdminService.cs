using System.Globalization;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Combat;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Accounts;

internal sealed class AdminService(
    ConquestDbContext db, UserManager<User> users, TimeProvider time,
    IVillageService villages, IEventProcessor events, IVillageNotifier notifier, RuntimeSettings settings) : IAdminService
{
    private const int PageSize = 50;
    private const int Attempts = 3;
    private const double MaxSpeed = 1000;

    public async Task<(string? Error, AdminArrival? Old)> ArriveNowAsync(
        long movementId, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var now = time.GetUtcNow();
            await events.ProcessDueAsync(now, cancellationToken);
            db.ChangeTracker.Clear();

            var due = await db.Events.SingleOrDefaultAsync(
                e => e.Id == movementId && (e is ArmyMovement || e is MerchantTrip), cancellationToken);
            if (due is null)
            {
                return ("NotFound", null);
            }

            var target = due is ArmyMovement army ? army.TargetVillageId : ((MerchantTrip)due).TargetVillageId;
            var old = new AdminArrival(due.VillageId, target, due.DueAt);
            due.DueAt = now;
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

                return ("TryAgain", null);
            }

            // Both ends count down to it.
            var ends = await db.Villages.AsNoTracking()
                .Where(v => (v.Id == old.VillageId || v.Id == target) && v.OwnerId != null)
                .Select(v => new { v.Id, Owner = v.OwnerId!.Value })
                .ToListAsync(cancellationToken);
            foreach (var end in ends)
            {
                await notifier.VillageChangedAsync(end.Owner, end.Id, cancellationToken);
            }

            return (null, old);
        }
    }

    public async Task<AdminFeedbackPage> FeedbackAsync(int page, CancellationToken cancellationToken)
    {
        var total = await db.Feedback.CountAsync(cancellationToken);
        var rows = await db.Feedback.AsNoTracking()
            .OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.Id)
            .Skip(Skipped(page))
            .Take(PageSize)
            .Select(f => new
            {
                Feedback = f,
                Player = db.Users.Where(u => u.Id == f.UserId).Select(u => u.UserName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return new AdminFeedbackPage(total, PageSize, rows
            .Select(r => new AdminFeedback(
                r.Feedback.Id, r.Feedback.UserId, r.Player, r.Feedback.Kind.ToString(), r.Feedback.Body, r.Feedback.CreatedAt))
            .ToList());
    }

    public async Task<AdminBotSettings> BotSettingsAsync() => new(settings.ChallengeEnabled, settings.DecoysEnabled);

    public Task SetBotSettingsAsync(AdminBotSettings wanted, CancellationToken cancellationToken) =>
        StoreAsync(new Dictionary<string, string>
        {
            [RuntimeSettings.Challenge] = wanted.Challenge.ToString(),
            [RuntimeSettings.Decoys] = wanted.Decoys.ToString(),
        }, cancellationToken);

    private async Task StoreAsync(Dictionary<string, string> values, CancellationToken cancellationToken)
    {
        foreach (var (key, value) in values)
        {
            var row = await db.AppSettings.SingleOrDefaultAsync(s => s.Key == key, cancellationToken);
            if (row is null)
            {
                db.AppSettings.Add(new AppSetting { Key = key, Value = value });
            }
            else
            {
                row.Value = value;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        settings.Apply(values);
    }

    public async Task<AdminWorld> WorldAsync(CancellationToken cancellationToken) =>
        new(
            await db.Worlds.Where(w => w.Id == World.DefaultId).Select(w => w.Speed).SingleAsync(cancellationToken),
            settings.Exchange);

    public async Task<string?> SetExchangeAsync(ExchangeSettings wanted, CancellationToken cancellationToken)
    {
        if (!wanted.IsValid)
        {
            return "InvalidExchange";
        }

        await StoreAsync(new Dictionary<string, string>
        {
            [RuntimeSettings.ExchangeEnabled] = wanted.Enabled.ToString(),
            [RuntimeSettings.ExchangeDistance] = wanted.Distance.ToString(CultureInfo.InvariantCulture),
            [RuntimeSettings.ExchangeRate] = wanted.Rate.ToString(CultureInfo.InvariantCulture),
            [RuntimeSettings.ExchangeMinimum] = wanted.Minimum.ToString(CultureInfo.InvariantCulture),
        }, cancellationToken);
        return null;
    }

    public async Task<(string? Error, AdminWorld? Old)> SetSpeedAsync(
        double speed, CancellationToken cancellationToken)
    {
        if (!(speed > 0 && speed <= MaxSpeed))
        {
            return ("InvalidSpeed", null);
        }

        for (var attempt = 1; ; attempt++)
        {
            var now = time.GetUtcNow();
            await events.ProcessDueAsync(now, cancellationToken);
            db.ChangeTracker.Clear();

            var world = await db.Worlds.SingleAsync(w => w.Id == World.DefaultId, cancellationToken);
            var old = new AdminWorld(world.Speed, settings.Exchange);
            var all = await db.Villages
                .Include(v => v.Buildings)
                .Where(v => v.WorldId == world.Id)
                .ToListAsync(cancellationToken);
            var queues = (await db.ConstructionOrders
                    .Where(o => o.DueAt <= now)
                    .ToListAsync(cancellationToken))
                .ToLookup(o => o.VillageId);
            foreach (var village in all)
            {
                db.ConstructionOrders.RemoveRange(village.Settle(queues[village.Id], now, world.Speed));
                village.RebaseLoyalty(now, world.Speed, speed);

                // The concurrency check only runs when the village row itself is written.
                db.Entry(village).Property(v => v.ResourcesUpdatedAt).IsModified = true;
            }

            world.Speed = speed;
            try
            {
                // One transaction: either every village is counted up and the speed changes, or nothing.
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                if (attempt < Attempts)
                {
                    continue;
                }

                return ("TryAgain", null);
            }

            foreach (var village in all)
            {
                if (village.OwnerId is { } owner)
                {
                    await notifier.VillageChangedAsync(owner, village.Id, cancellationToken);
                }
            }

            return (null, old);
        }
    }

    public async Task<AdminPlayerPage> PlayersAsync(
        string? search,
        int page,
        AdminPlayerSort sort,
        bool descending,
        IReadOnlyCollection<Guid> online,
        CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();
        if (search?.Trim() is { Length: > 0 } text)
        {
            // Identity keeps both in upper case for lookups.
            var normalized = users.NormalizeName(text);
            query = query.Where(u =>
                u.NormalizedUserName!.Contains(normalized) || u.NormalizedEmail!.Contains(normalized));
        }

        var total = await query.CountAsync(cancellationToken);
        var players = await Described(Ordered(query, sort, descending, online)
            .Skip(Skipped(page))
            .Take(PageSize))
            .ToListAsync(cancellationToken);

        return new AdminPlayerPage(total, PageSize, players);
    }

    /// <summary>The chosen order, with the name as the tie-break so that a page never shifts between requests.</summary>
    private IOrderedQueryable<User> Ordered(
        IQueryable<User> query, AdminPlayerSort sort, bool descending, IReadOnlyCollection<Guid> online)
    {
        var now = time.GetUtcNow();
        var first = sort switch
        {
            AdminPlayerSort.Email => query.OrderBy(u => u.NormalizedEmail),
            AdminPlayerSort.Registered => query.OrderBy(u => u.CreatedAt),
            AdminPlayerSort.Villages => query.OrderBy(u => db.Villages.Count(v => v.OwnerId == u.Id)),
            AdminPlayerSort.LastLogin => query.OrderBy(u =>
                db.LoginRecords.Where(r => r.UserId == u.Id).Max(r => (DateTimeOffset?)r.At)),
            AdminPlayerSort.Online => query.OrderBy(u => online.Contains(u.Id)),
            AdminPlayerSort.Banned => query.OrderBy(u => u.LockoutEnabled && u.LockoutEnd > now),
            _ => query.OrderBy(u => u.NormalizedUserName),
        };

        if (descending)
        {
            first = sort switch
            {
                AdminPlayerSort.Email => query.OrderByDescending(u => u.NormalizedEmail),
                AdminPlayerSort.Registered => query.OrderByDescending(u => u.CreatedAt),
                AdminPlayerSort.Villages => query.OrderByDescending(u => db.Villages.Count(v => v.OwnerId == u.Id)),
                AdminPlayerSort.LastLogin => query.OrderByDescending(u =>
                    db.LoginRecords.Where(r => r.UserId == u.Id).Max(r => (DateTimeOffset?)r.At)),
                AdminPlayerSort.Online => query.OrderByDescending(u => online.Contains(u.Id)),
                AdminPlayerSort.Banned => query.OrderByDescending(u => u.LockoutEnabled && u.LockoutEnd > now),
                _ => query.OrderByDescending(u => u.NormalizedUserName),
            };
        }

        return sort == AdminPlayerSort.Name ? first : first.ThenBy(u => u.NormalizedUserName);
    }

    private static int Skipped(int page) => (Math.Clamp(page, 1, 1_000_000) - 1) * PageSize;

    private IQueryable<AdminPlayer> Described(IQueryable<User> query)
    {
        var now = time.GetUtcNow();
        return query.Select(u => new AdminPlayer(
                u.Id,
                u.UserName!,
                u.Email!,
                u.EmailConfirmed,
                u.CreatedAt,
                db.Villages.Count(v => v.OwnerId == u.Id),
                u.LockoutEnabled && u.LockoutEnd > now,
                u.BanReason,
                db.LoginRecords
                    .Where(r => r.UserId == u.Id)
                    .OrderByDescending(r => r.At).ThenByDescending(r => r.Id)
                    .Take(5)
                    .Select(r => new LoginEntry(r.At, r.IpAddress, r.Succeeded))
                    .ToList(),
                false));
    }

    public async Task<AdminPlayerDetail?> PlayerAsync(Guid userId, CancellationToken cancellationToken)
    {
        // First the villages: reading them applies what has fallen due, which can change who holds what.
        var states = await villages.OwnedByAsync(userId, cancellationToken);
        var player = await Described(db.Users.AsNoTracking().Where(u => u.Id == userId))
            .SingleOrDefaultAsync(cancellationToken);
        if (player is null)
        {
            return null;
        }

        return new AdminPlayerDetail(player, states
            .Select(state => new AdminVillageSummary(
                state.Village.Id,
                state.Village.Name,
                state.Village.X,
                state.Village.Y,
                state.Village.Points,
                new AdminResources(state.Village.Wood, state.Village.Clay, state.Village.Iron),
                Sum(Marching(state)
                    .Concat(state.Abroad.Select(s => s.Units))
                    .Prepend(state.Village.Units))))
            .ToList());
    }

    public async Task<AdminVillage?> VillageAsync(Guid villageId, CancellationToken cancellationToken)
    {
        if (await villages.StateOfAsync(villageId, cancellationToken) is not { } state)
        {
            return null;
        }

        var village = state.Village;
        var refs = await RefsAsync([village.Id, .. state.Others.Keys], cancellationToken);
        var inTraining = Army.None();
        foreach (var order in state.Training)
        {
            inTraining[order.UnitId - 1] += order.Remaining;
        }

        var production = village.HourlyProduction(state.Speed);
        return new AdminVillage(
            refs[village.Id],
            village.LoyaltyAt(state.Now, state.Speed),
            village.Points,
            new AdminResources(village.Wood, village.Clay, village.Iron),
            new AdminResources(production.Wood, production.Clay, production.Iron),
            village.Capacity,
            Village.PopulationUsed(village.Owned(state.Movements, state.Training, state.Abroad)),
            village.PopulationCapacity,
            village.Buildings.Select(b => new AdminBuilding(b.BuildingId, b.Level)).ToList(),
            village.Units,
            inTraining,
            Sum(Marching(state)),
            state.Abroad.Select(s => new AdminStationed(s.Id, refs[s.HostVillageId], s.Units)).ToList(),
            state.Hosting.Select(s => new AdminStationed(s.Id, refs[s.HomeVillageId], s.Units)).ToList(),
            state.Movements
                .Where(m => m.VillageId != village.Id)
                .Select(m => new AdminIncoming(
                    m.Id,
                    (m.Support ? AdminMovementKind.Support : AdminMovementKind.Attack).ToString(),
                    refs[m.VillageId], m.Units, m.DueAt))
                .ToList(),
            state.Queue.Select(o => new AdminConstruction(o.Id, o.BuildingId, o.TargetLevel, o.DueAt)).ToList(),
            state.Training.Select(o => new AdminTraining(o.Id, o.UnitId, o.Remaining, o.DueAt, o.EndsAt)).ToList(),
            state.Research.Select(o => new AdminResearch(o.Id, o.UnitId, o.DueAt)).ToList());
    }

    public async Task<AdminMovementPage> MovementsAsync(
        AdminMovementKind? kind, string? player, int page, CancellationToken cancellationToken)
    {
        await events.ProcessDueAsync(cancellationToken);

        var armies = db.Movements.AsNoTracking();
        armies = kind switch
        {
            null => armies,
            AdminMovementKind.Attack => armies.Where(m => !m.Returning && !m.Support),
            AdminMovementKind.Support => armies.Where(m => !m.Returning && m.Support),
            AdminMovementKind.Return => armies.Where(m => m.Returning),
            _ => armies.Where(m => false),
        };
        var trips = db.Trades.AsNoTracking();
        if (kind is not (null or AdminMovementKind.Trade))
        {
            trips = trips.Where(t => false);
        }

        if (player?.Trim() is { Length: > 0 } text)
        {
            var normalized = users.NormalizeName(text);
            var theirs = db.Villages
                .Where(v => db.Users.Any(u => u.Id == v.OwnerId && u.NormalizedUserName!.Contains(normalized)))
                .Select(v => v.Id);
            armies = armies.Where(m => theirs.Contains(m.VillageId) || theirs.Contains(m.TargetVillageId));
            trips = trips.Where(t => theirs.Contains(t.VillageId) || theirs.Contains(t.TargetVillageId));
        }

        var total = await armies.CountAsync(cancellationToken) + await trips.CountAsync(cancellationToken);

        // Two kinds of row in one list: the page is within the first so-many of each.
        var skipped = Skipped(page);
        var marching = await armies
            .OrderBy(m => m.DueAt).ThenBy(m => m.Id).Take(skipped + PageSize)
            .ToListAsync(cancellationToken);
        var trading = await trips
            .OrderBy(t => t.DueAt).ThenBy(t => t.Id).Take(skipped + PageSize)
            .ToListAsync(cancellationToken);
        var shown = marching.Cast<GameEvent>().Concat(trading)
            .OrderBy(e => e.DueAt).ThenBy(e => e.Id)
            .Skip(skipped).Take(PageSize)
            .ToList();

        var refs = await RefsAsync(
            [.. shown.Select(e => e.VillageId),
             .. shown.Select(e => e is ArmyMovement m ? m.TargetVillageId : ((MerchantTrip)e).TargetVillageId)],
            cancellationToken);

        return new AdminMovementPage(total, PageSize, shown
            .Select(e => e switch
            {
                ArmyMovement m => new AdminMovement(
                    m.Id,
                    (m.Returning ? AdminMovementKind.Return
                        : m.Support ? AdminMovementKind.Support
                        : AdminMovementKind.Attack).ToString(),
                    m.Returning, refs[m.VillageId], refs[m.TargetVillageId], m.Units,
                    new AdminResources(m.Wood, m.Clay, m.Iron), m.SentAt, m.DueAt),
                _ => Trip((MerchantTrip)e),
            })
            .ToList());

        AdminMovement Trip(MerchantTrip t) => new(
            t.Id, nameof(AdminMovementKind.Trade), t.Returning, refs[t.VillageId], refs[t.TargetVillageId], null,
            new AdminResources(t.Wood, t.Clay, t.Iron), t.SentAt, t.DueAt);
    }

    public async Task<AdminReportPage> ReportsAsync(
        AdminReportKind? kind, string? player, int page, CancellationToken cancellationToken)
    {
        var battles = db.BattleReports.AsNoTracking();
        battles = kind switch
        {
            null => battles,
            AdminReportKind.Attack => battles.Where(r => r.AttackerId != null),
            AdminReportKind.Support => battles.Where(r => r.AttackerId == null),
            _ => battles.Where(r => false),
        };
        var trades = db.TradeReports.AsNoTracking();
        if (kind is not (null or AdminReportKind.Trade))
        {
            trades = trades.Where(r => false);
        }

        if (player?.Trim() is { Length: > 0 } text)
        {
            var normalized = users.NormalizeName(text);
            var theirs = db.Users.Where(u => u.NormalizedUserName!.Contains(normalized)).Select(u => u.Id);
            battles = battles.Where(r => theirs.Any(id => id == r.AttackerId || id == r.DefenderId));
            trades = trades.Where(r => theirs.Any(id => id == r.SenderId || id == r.ReceiverId));
        }

        var total = await battles.CountAsync(cancellationToken) + await trades.CountAsync(cancellationToken);

        // Two tables in one list: the page is within the first so-many of each.
        var skipped = Skipped(page);
        var fought = await battles
            .OrderByDescending(r => r.At).ThenByDescending(r => r.Id).Take(skipped + PageSize)
            .ToListAsync(cancellationToken);
        var traded = await trades
            .OrderByDescending(r => r.At).ThenByDescending(r => r.Id).Take(skipped + PageSize)
            .ToListAsync(cancellationToken);
        var shown = fought.Select(r => (r.At, Kind: r.AttackerId is null ? 1 : 0, r.Id, Report: (object)r))
            .Concat(traded.Select(r => (r.At, Kind: 2, r.Id, Report: (object)r)))
            .OrderByDescending(r => r.At).ThenByDescending(r => r.Kind).ThenByDescending(r => r.Id)
            .Skip(skipped).Take(PageSize)
            .ToList();

        var ids = shown
            .SelectMany(r => r.Report switch
            {
                BattleReport b => new[] { b.AttackerId, b.DefenderId },
                TradeReport t => [t.SenderId, t.ReceiverId],
                _ => [],
            })
            .OfType<Guid>()
            .Distinct()
            .ToList();
        var names = await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.UserName, cancellationToken);
        string? Name(Guid? id) => id is { } known && names.TryGetValue(known, out var name) ? name : null;

        return new AdminReportPage(total, PageSize, shown
            .Select(r => r.Report switch
            {
                BattleReport b => new AdminReport(
                    b.Id, (b.AttackerId is null ? AdminReportKind.Support : AdminReportKind.Attack).ToString(), b.At,
                    b.AttackerVillage, b.AttackerX, b.AttackerY, Name(b.AttackerId),
                    b.DefenderVillage, b.DefenderX, b.DefenderY, Name(b.DefenderId),
                    b.AttackerWon, b.Conquered, b.AttackerUnits, b.AttackerLosses, b.DefenderUnits, b.DefenderLosses,
                    new AdminResources(b.Wood, b.Clay, b.Iron),
                    b.Luck, b.LoyaltyBefore, b.LoyaltyAfter, b.WallBefore, b.WallAfter,
                    b.TargetBuildingId, b.TargetBefore, b.TargetAfter,
                    b is { SeenWood: { } wood, SeenClay: { } clay, SeenIron: { } iron }
                        ? new AdminResources(wood, clay, iron)
                        : null,
                    b.SeenBuildings, b.SeenOutsideUnits),
                _ => Trade((TradeReport)r.Report),
            })
            .ToList());

        AdminReport Trade(TradeReport t) => new(
            t.Id, nameof(AdminReportKind.Trade), t.At,
            t.SenderVillage, t.SenderX, t.SenderY, Name(t.SenderId),
            t.ReceiverVillage, t.ReceiverX, t.ReceiverY, Name(t.ReceiverId),
            null, false, null, null, null, null, new AdminResources(t.Wood, t.Clay, t.Iron),
            0, null, null, null, null, null, null, null, null, null, null);
    }

    private static IEnumerable<int[]> Marching(VillageState state) =>
        state.Movements.Where(m => m.VillageId == state.Village.Id).Select(m => m.Units);

    private static int[] Sum(IEnumerable<int[]> armies) => armies.Aggregate(Army.None(), Army.Add);

    private async Task<Dictionary<Guid, AdminVillageRef>> RefsAsync(
        Guid[] villageIds, CancellationToken cancellationToken) =>
        await db.Villages
            .AsNoTracking()
            .Where(v => villageIds.Contains(v.Id))
            .Select(v => new AdminVillageRef(
                v.Id, v.Name, v.X, v.Y, v.OwnerId,
                db.Users.Where(u => u.Id == v.OwnerId).Select(u => u.UserName).FirstOrDefault()))
            .ToDictionaryAsync(v => v.Id, cancellationToken);

    public async Task<AccountResult> BanAsync(Guid userId, string? reason)
    {
        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (reason?.Length > User.MaxBanReasonLength)
        {
            return AccountResult.Failed("ReasonTooLong");
        }

        if (await users.FindByIdAsync(userId.ToString()) is not { } user)
        {
            return AccountResult.Failed("NotFound");
        }

        user.LockoutEnabled = true;
        user.LockoutEnd = DateTimeOffset.MaxValue;
        user.BanReason = reason;

        // Saves all of the above with the new stamp, which is what ends the sessions already open:
        // the check of the cookie looks at the stamp and not at the lockout.
        return Result(await users.UpdateSecurityStampAsync(user));
    }

    public async Task<AccountResult> SignOutAsync(Guid userId)
    {
        if (await users.FindByIdAsync(userId.ToString()) is not { } user)
        {
            return AccountResult.Failed("NotFound");
        }

        // The stamp is checked on every request, so the open sessions end at once.
        return Result(await users.UpdateSecurityStampAsync(user));
    }

    public async Task<AccountResult> UnbanAsync(Guid userId)
    {
        if (await users.FindByIdAsync(userId.ToString()) is not { } user)
        {
            return AccountResult.Failed("NotFound");
        }

        user.LockoutEnd = null;
        user.BanReason = null;
        return Result(await users.UpdateAsync(user));
    }

    private static AccountResult Result(IdentityResult result) =>
        result.Succeeded ? AccountResult.Success : AccountResult.Failed([.. result.Errors.Select(e => e.Code)]);
}
