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

    public Guid Id { get; set; }
    public int WorldId { get; set; }

    /// <summary>Null for a bandit village, left behind by a deleted account.</summary>
    public Guid? OwnerId { get; set; }

    public required string Name { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Loyalty { get; set; }

    /// <summary>Resource amounts as of <see cref="ResourcesUpdatedAt"/>.</summary>
    public double Wood { get; set; }
    public double Clay { get; set; }
    public double Iron { get; set; }
    public DateTimeOffset ResourcesUpdatedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Optimistic concurrency token, so the same resources cannot be spent twice.</summary>
    public uint Version { get; set; }

    /// <summary>Units at home, unit 1 first. Those on the march are on their <see cref="ArmyMovement"/>.</summary>
    public int[] Units { get; set; } = new int[UnitIds.Count];

    public List<VillageBuilding> Buildings { get; set; } = [];

    public int Points => Buildings.Sum(building => GameRules.Points(building.BuildingId, building.Level));

    public int Capacity => GameRules.ResourceCapacity(LevelOf(BuildingIds.Warehouse));

    public int LevelOf(int buildingId) => Buildings.SingleOrDefault(b => b.BuildingId == buildingId)?.Level ?? 0;

    public ResourceAmounts HourlyProduction(double speed) => new(
        GameRules.HourlyProduction(LevelOf(BuildingIds.Timber)) * speed,
        GameRules.HourlyProduction(LevelOf(BuildingIds.Clay)) * speed,
        GameRules.HourlyProduction(LevelOf(BuildingIds.Iron)) * speed);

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
        if (buildingId == BuildingIds.Workshop || level > GameRules.MaxLevel(buildingId))
        {
            return null;
        }

        var seconds = GameRules.BaseBuildSeconds(buildingId, level)
            * GameRules.BuildTimePercent(LevelOf(BuildingIds.Main)) / 100.0 / speed;

        return new Upgrade(level, GameRules.Price(buildingId, level), Math.Max(1, (int)Math.Round(seconds)));
    }

    public IEnumerable<BuildingRequirement> MissingRequirements(int buildingId) =>
        GameRules.Requirements(buildingId).Where(required => LevelOf(required.BuildingId) < required.Level);

    /// <summary>Pays for the next level and returns the order, or says why it cannot be built.</summary>
    public (ConstructionOrder? Order, BuildError? Error) Build(
        int buildingId, IReadOnlyCollection<ConstructionOrder> queue, DateTimeOffset now, double speed)
    {
        if (buildingId == BuildingIds.Workshop || Buildings.All(b => b.BuildingId != buildingId))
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

        var startsAt = index == 0 ? now : ordered[index - 1].DueAt;
        foreach (var order in ordered.Skip(index + 1))
        {
            order.StartsAt = startsAt;
            order.DueAt = startsAt = startsAt.AddSeconds(order.DurationSeconds);
        }

        return null;
    }

    public static Village Found(int worldId, Guid ownerId, string name, int x, int y, DateTimeOffset now)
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
            Wood = StartingResource,
            Clay = StartingResource,
            Iron = StartingResource,
            ResourcesUpdatedAt = now,
            CreatedAt = now,
            Buildings = GameRules.Buildings
                .Where(type => type.BID != BuildingIds.Workshop)
                .Select(type => new VillageBuilding { VillageId = id, BuildingId = type.BID, Level = type.StartingLevel })
                .ToList(),
        };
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
