namespace Conquest.Domain.Villages;

/// <summary>
/// The rules never read the clock: callers pass the time, and settle the village up to it before
/// spending anything.
/// </summary>
public sealed partial class Village
{
    public const double StartingResource = 750;
    public const int StartingLoyalty = 100;
    public const int MaxQueueLength = 2;
    public const double CancelRefund = 0.75;
    public const int MaxLoyalty = 100;
    public const string BanditName = "Haydut Köyü";

    /// <summary>What a village is left with right after it has been taken (rule C4).</summary>
    public const int ConqueredLoyalty = 20;

    public Guid Id { get; set; }
    public int WorldId { get; set; }

    /// <summary>Null for a bandit village, left behind by a deleted account.</summary>
    public Guid? OwnerId { get; set; }

    public required string Name { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    /// <summary>
    /// Loyalty as of <see cref="LoyaltyChangedAt"/>. It recovers from there, see <see cref="LoyaltyAt"/>;
    /// only a missionary writes these two, so that no fraction of an hour is lost along the way.
    /// </summary>
    public int Loyalty { get; set; }

    public DateTimeOffset LoyaltyChangedAt { get; set; }

    /// <summary>Resource amounts as of <see cref="ResourcesUpdatedAt"/>.</summary>
    public double Wood { get; set; }
    public double Clay { get; set; }
    public double Iron { get; set; }
    public DateTimeOffset ResourcesUpdatedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// A player's first village. Nobody can take it: a missionary that gets through only moves its loyalty.
    /// Villages the player founds or conquers later are not capitals.
    /// </summary>
    public bool IsCapital { get; set; }

    /// <summary>
    /// This village has founded a village, and cannot found another. The right stays spent whatever happens to
    /// the new village, and it stays with the village if somebody takes it.
    /// </summary>
    public bool HasFounded { get; set; }

    /// <summary>
    /// The obelisk in the middle of the map. It is a village row so that marches, support and battles reach it
    /// like any other, but it has no owner, no buildings and no wall; see <see cref="ObeliskHolderId"/>.
    /// </summary>
    public bool IsObelisk { get; set; }

    /// <summary>The player who holds the obelisk. Null while the bandits do.</summary>
    public Guid? ObeliskHolderId { get; set; }

    /// <summary>Nobody can attack the obelisk until this time; set when it changes hands.</summary>
    public DateTimeOffset? ObeliskProtectedUntil { get; set; }

    /// <summary>Optimistic concurrency token, so the same resources cannot be spent twice.</summary>
    public uint Version { get; set; }

    /// <summary>Units at home, unit 1 first. Those on the march are on their <see cref="ArmyMovement"/>.</summary>
    public int[] Units { get; set; } = new int[UnitIds.Count];

    public List<VillageBuilding> Buildings { get; set; } = [];

    public int Points => Buildings.Sum(building => GameRules.Points(building.BuildingId, building.Level));

    public int Capacity => GameRules.ResourceCapacity(LevelOf(BuildingIds.Warehouse));

    public int LevelOf(int buildingId) => Buildings.SingleOrDefault(b => b.BuildingId == buildingId)?.Level ?? 0;

    /// <summary>
    /// What the obelisk adds to the mines, in percent, while the owner is in the clan that holds it. Kept on the
    /// village, and changed only by <see cref="ApplyProductionBonus"/>, which settles the village first so that
    /// what was produced before the change keeps the old rate.
    /// </summary>
    public int ProductionBonusPercent { get; set; }

    public ResourceAmounts HourlyProduction(double speed)
    {
        var factor = speed * (100 + ProductionBonusPercent) / 100;
        return new(
            GameRules.HourlyProduction(LevelOf(BuildingIds.Timber)) * factor,
            GameRules.HourlyProduction(LevelOf(BuildingIds.Clay)) * factor,
            GameRules.HourlyProduction(LevelOf(BuildingIds.Iron)) * factor);
    }

    /// <summary>Settles the village up to <paramref name="at"/> at the old rate, then changes the bonus. Returns the completed orders.</summary>
    public IReadOnlyList<ConstructionOrder> ApplyProductionBonus(
        int percent, IEnumerable<ConstructionOrder> pending, DateTimeOffset at, double speed)
    {
        var completed = Settle(pending, at, speed);
        ProductionBonusPercent = percent;
        return completed;
    }

    /// <summary>
    /// Completes every order due by <paramref name="until"/>, each after producing with the levels
    /// that held until then, and produces up to <paramref name="until"/>. Returns the completed orders.
    /// </summary>
    public IReadOnlyList<ConstructionOrder> Settle(
        IEnumerable<ConstructionOrder> pending, DateTimeOffset until, double speed)
    {
        var due = pending.Where(order => order.DueAt <= until).OrderBy(o => o.DueAt).ThenBy(o => o.Id).ToList();

        foreach (var order in due)
        {
            Produce(order.DueAt, speed);
            Buildings.Single(b => b.BuildingId == order.BuildingId).Level = order.TargetLevel;
        }

        Produce(until, speed);
        return due;
    }

    /// <summary>The next level of a building, counting the levels already queued. Null at the top level.</summary>
    public Upgrade? NextUpgrade(int buildingId, IReadOnlyCollection<ConstructionOrder> queue, double speed)
    {
        var level = LevelOf(buildingId) + queue.Count(order => order.BuildingId == buildingId) + 1;
        if (level > GameRules.MaxLevel(buildingId))
        {
            return null;
        }

        var seconds = GameRules.BaseBuildSeconds(buildingId, level)
            * GameRules.BuildTimePercent(LevelOf(BuildingIds.Main)) / 100.0 / speed;

        return new Upgrade(level, GameRules.Price(buildingId, level), Math.Max(1, (int)Math.Round(seconds)));
    }

    /// <summary>
    /// How many seconds of production until the village holds <paramref name="cost"/>, 0 if it does already,
    /// or why it never will. Counted from a village settled to now, at today's rates: what queued levels
    /// will add is not promised.
    /// </summary>
    public (double? Seconds, AffordBlocker? Blocker) UntilAffordable(ResourceAmounts cost, double speed)
    {
        var rate = HourlyProduction(speed);
        (double Have, double Need, double PerHour)[] parts =
            [(Wood, cost.Wood, rate.Wood), (Clay, cost.Clay, rate.Clay), (Iron, cost.Iron, rate.Iron)];
        var short_ = parts.Where(part => part.Have < part.Need).ToList();

        // More than fits can still be in store, after a refund or an admin's gift; only what is short has to fit.
        if (short_.Any(part => part.Need > Capacity))
        {
            return (null, AffordBlocker.Capacity);
        }

        if (short_.Any(part => part.PerHour <= 0))
        {
            return (null, AffordBlocker.NoProduction);
        }

        return (short_.Select(part => (part.Need - part.Have) * 3600 / part.PerHour).DefaultIfEmpty(0).Max(), null);
    }

    public IEnumerable<BuildingRequirement> MissingRequirements(int buildingId) =>
        GameRules.Requirements(buildingId).Where(required => LevelOf(required.BuildingId) < required.Level);

    /// <summary>Pays for the next level and returns the order, or says why it cannot be built.</summary>
    public (ConstructionOrder? Order, BuildError? Error) Build(
        int buildingId, IReadOnlyCollection<ConstructionOrder> queue, DateTimeOffset now, double speed)
    {
        if (Buildings.All(b => b.BuildingId != buildingId))
        {
            return (null, BuildError.InvalidBuilding);
        }

        if (queue.Count >= MaxQueueLength)
        {
            return (null, BuildError.QueueFull);
        }

        if (NextUpgrade(buildingId, queue, speed) is not { } upgrade)
        {
            return (null, BuildError.MaxLevel);
        }

        if (MissingRequirements(buildingId).Any())
        {
            return (null, BuildError.MissingRequirement);
        }

        var cost = upgrade.Cost;
        if (Wood < cost.Wood || Clay < cost.Clay || Iron < cost.Iron)
        {
            return (null, BuildError.NotEnoughResources);
        }

        Wood -= cost.Wood;
        Clay -= cost.Clay;
        Iron -= cost.Iron;

        var startsAt = queue.Count == 0 ? now : queue.Max(order => order.DueAt);
        return (new ConstructionOrder
        {
            VillageId = Id,
            BuildingId = buildingId,
            TargetLevel = upgrade.Level,
            Wood = cost.Wood,
            Clay = cost.Clay,
            Iron = cost.Iron,
            DurationSeconds = upgrade.DurationSeconds,
            StartsAt = startsAt,
            DueAt = startsAt.AddSeconds(upgrade.DurationSeconds),
        }, null);
    }

    /// <summary>
    /// Refunds 75% of what was paid and recalculates the times of the orders behind the cancelled one.
    /// The caller removes the order.
    /// </summary>
    public CancelError? Cancel(long orderId, IReadOnlyCollection<ConstructionOrder> queue, DateTimeOffset now)
    {
        var ordered = queue.OrderBy(o => o.DueAt).ThenBy(o => o.Id).ToList();
        var index = ordered.FindIndex(order => order.Id == orderId);
        if (index < 0)
        {
            return CancelError.NotFound;
        }

        var cancelled = ordered[index];
        if (ordered.Skip(index + 1).Any(order => order.BuildingId == cancelled.BuildingId))
        {
            return CancelError.CancelLaterFirst;
        }

        Wood = Store(Wood, cancelled.Wood * CancelRefund);
        Clay = Store(Clay, cancelled.Clay * CancelRefund);
        Iron = Store(Iron, cancelled.Iron * CancelRefund);

        Rechain(ordered.Skip(index + 1), index == 0 ? now : ordered[index - 1].DueAt);
        return null;
    }

    /// <summary>
    /// Makes the order due now, and every order ahead of it: a level cannot arrive before the ones below
    /// it. The orders behind start from now.
    /// </summary>
    public CancelError? Finish(long orderId, IReadOnlyCollection<ConstructionOrder> queue, DateTimeOffset now)
    {
        var ordered = queue.OrderBy(o => o.DueAt).ThenBy(o => o.Id).ToList();
        var index = ordered.FindIndex(order => order.Id == orderId);
        if (index < 0)
        {
            return CancelError.NotFound;
        }

        foreach (var order in ordered.Take(index + 1))
        {
            order.StartsAt = order.StartsAt < now ? order.StartsAt : now;
            order.DueAt = now;
        }

        Rechain(ordered.Skip(index + 1), now);
        return null;
    }

    private static void Rechain(IEnumerable<ConstructionOrder> orders, DateTimeOffset startsAt)
    {
        foreach (var order in orders)
        {
            order.StartsAt = startsAt;
            order.DueAt = startsAt = startsAt.AddSeconds(order.DurationSeconds);
        }
    }

    public static Village Found(
        int worldId, Guid ownerId, string name, int x, int y, DateTimeOffset now, bool capital = false)
    {
        var id = Guid.CreateVersion7(now);

        return new Village
        {
            Id = id,
            WorldId = worldId,
            OwnerId = ownerId,
            Name = name,
            X = x,
            Y = y,
            Loyalty = StartingLoyalty,
            LoyaltyChangedAt = now,
            IsCapital = capital,
            Wood = StartingResource,
            Clay = StartingResource,
            Iron = StartingResource,
            ResourcesUpdatedAt = now,
            CreatedAt = now,
            Buildings = GameRules.Buildings
                .Select(type => new VillageBuilding { VillageId = id, BuildingId = type.BID, Level = type.StartingLevel })
                .ToList(),
        };
    }

    /// <summary>One point back per hour, up to 100. The world speed applies, as it does to production.</summary>
    public int LoyaltyAt(DateTimeOffset time, double speed)
    {
        var recovered = Math.Floor(Math.Max(0, (time - LoyaltyChangedAt).TotalHours) * speed);
        return (int)Math.Min(MaxLoyalty, Loyalty + recovered);
    }

    /// <summary>
    /// Counts the loyalty recovered until <paramref name="at"/> at the old world speed, so that a new speed
    /// only applies from there on. The part of a point already recovered is kept.
    /// </summary>
    public void RebaseLoyalty(DateTimeOffset at, double oldSpeed, double newSpeed)
    {
        var points = Math.Max(0, (at - LoyaltyChangedAt).TotalHours) * oldSpeed;
        Loyalty = LoyaltyAt(at, oldSpeed);
        LoyaltyChangedAt = Loyalty < MaxLoyalty ? at.AddHours((Math.Floor(points) - points) / newSpeed) : at;
    }

    /// <summary>
    /// Lowers the loyalty. At zero or below the village goes to <paramref name="newOwnerId"/>, stripped of
    /// its troops, and true is returned. The caller drops whatever the old owner had under way.
    /// </summary>
    public bool Sway(int drop, Guid newOwnerId, DateTimeOffset at, double speed)
    {
        var current = LoyaltyAt(at, speed);
        var left = current - drop;
        // The part of an hour already on its way to the next point is kept.
        var points = Math.Max(0, (at - LoyaltyChangedAt).TotalHours) * speed;
        LoyaltyChangedAt = current < MaxLoyalty ? at.AddHours((Math.Floor(points) - points) / speed) : at;
        if (left > 0)
        {
            Loyalty = left;
            return false;
        }

        OwnerId = newOwnerId;
        // Only a bandit village can be a former capital here: the capital of a living player is never taken.
        IsCapital = false;
        Loyalty = ConqueredLoyalty;
        LoyaltyChangedAt = at;
        Units = Army.None();
        return true;
    }

    /// <summary>Adds resources brought from elsewhere, as far as the warehouse has room (rule B3).</summary>
    public void Receive(ResourceAmounts amounts)
    {
        Wood = Store(Wood, amounts.Wood);
        Clay = Store(Clay, amounts.Clay);
        Iron = Store(Iron, amounts.Iron);
    }

    private void Produce(DateTimeOffset until, double speed)
    {
        // The obelisk has no mines and no warehouse: it produces nothing and stores nothing.
        if (IsObelisk)
        {
            ResourcesUpdatedAt = until;
            return;
        }

        if (until <= ResourcesUpdatedAt)
        {
            return;
        }

        var hours = (until - ResourcesUpdatedAt).TotalHours;
        var rate = HourlyProduction(speed);

        Wood = Store(Wood, rate.Wood * hours);
        Clay = Store(Clay, rate.Clay * hours);
        Iron = Store(Iron, rate.Iron * hours);
        ResourcesUpdatedAt = until;
    }

    // Adding stops at the warehouse capacity, and never takes away what is already there.
    private double Store(double current, double added) => Math.Max(current, Math.Min(Capacity, current + added));
}
