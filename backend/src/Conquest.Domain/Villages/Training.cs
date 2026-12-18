namespace Conquest.Domain.Villages;

/// <summary>
/// A batch of one unit type. <see cref="GameEvent.DueAt"/> is when the next unit is ready; batches of
/// the same building wait for each other.
/// </summary>
public sealed class TrainingOrder : GameEvent
{
    public int UnitId { get; set; }
    public int BuildingId { get; set; }

    /// <summary>Units still to be trained.</summary>
    public int Remaining { get; set; }

    public int UnitSeconds { get; set; }

    public DateTimeOffset EndsAt => DueAt.AddSeconds((double)(Remaining - 1) * UnitSeconds);
}

public enum TrainError
{
    InvalidUnit,
    InvalidCount,
    MissingRequirement,
    NotEnoughResources,
    NotEnoughPopulation,
    MissionaryLimit,
    NotResearched,
    SettlerLimit,
    SettlerSpent,
}

public sealed partial class Village
{
    /// <summary>The legacy limit on missionaries, at home, away and in training together.</summary>
    public const int MaxMissionaries = 3;

    public int PopulationCapacity => GameRules.PopulationCapacity(LevelOf(BuildingIds.Farm));

    /// <summary>Everyone the farm feeds: at home, on the march and in training.</summary>
    public static long PopulationUsed(int[] owned) => Army.Population(owned);

    /// <summary>
    /// Units this village owns wherever they are: on the march, standing in other villages, and those
    /// still being trained.
    /// </summary>
    public int[] Owned(
        IEnumerable<ArmyMovement> marching, IEnumerable<TrainingOrder> training, IEnumerable<Stationed>? abroad = null)
    {
        var owned = marching.Where(m => m.VillageId == Id).Aggregate(Units.ToArray(), (sum, m) => Army.Add(sum, m.Units));
        owned = (abroad ?? []).Where(s => s.HomeVillageId == Id).Aggregate(owned, (sum, s) => Army.Add(sum, s.Units));
        foreach (var order in training)
        {
            owned[order.UnitId - 1] += order.Remaining;
        }

        return owned;
    }

    public int TrainingSeconds(int unitId, double speed)
    {
        var unit = GameRules.Unit(unitId);
        var seconds = unit.TrainSeconds
            * GameRules.TrainingTimePercent(unit.BuildingId, LevelOf(unit.BuildingId)) / 100.0 / speed;

        return Math.Max(1, (int)Math.Round(seconds, MidpointRounding.AwayFromZero));
    }

    public IEnumerable<BuildingRequirement> MissingUnitRequirements(int unitId) =>
        GameRules.UnitRequirements(unitId).Where(required => LevelOf(required.BuildingId) < required.Level);

    public (TrainingOrder? Order, TrainError? Error) Train(
        int unitId, int count, IReadOnlyCollection<TrainingOrder> training,
        IEnumerable<ArmyMovement> marching, DateTimeOffset now, double speed, IEnumerable<Stationed>? abroad = null)
    {
        if (unitId is < 1 or > UnitIds.Count)
        {
            return (null, TrainError.InvalidUnit);
        }

        if (count <= 0)
        {
            return (null, TrainError.InvalidCount);
        }

        if (MissingUnitRequirements(unitId).Any())
        {
            return (null, TrainError.MissingRequirement);
        }

        if (!HasResearched(unitId))
        {
            return (null, TrainError.NotResearched);
        }

        if (unitId == UnitIds.Settler && HasFounded)
        {
            return (null, TrainError.SettlerSpent);
        }

        var owned = Owned(marching, training, abroad);
        if (unitId == UnitIds.Settler && (long)owned[unitId - 1] + count > 1)
        {
            return (null, TrainError.SettlerLimit);
        }

        if (unitId == UnitIds.Missionary && (long)owned[unitId - 1] + count > MaxMissionaries)
        {
            return (null, TrainError.MissionaryLimit);
        }

        var unit = GameRules.Unit(unitId);
        double wood = unit.Cost.Wood * count, clay = unit.Cost.Clay * count, iron = unit.Cost.Iron * count;
        if (Wood < wood || Clay < clay || Iron < iron)
        {
            return (null, TrainError.NotEnoughResources);
        }

        if (PopulationUsed(owned) + (long)unit.Population * count > PopulationCapacity)
        {
            return (null, TrainError.NotEnoughPopulation);
        }

        Wood -= wood;
        Clay -= clay;
        Iron -= iron;

        var startsAt = training.Where(o => o.BuildingId == unit.BuildingId)
            .Select(o => o.EndsAt).Append(now).Max();
        var seconds = TrainingSeconds(unitId, speed);

        return (new TrainingOrder
        {
            VillageId = Id,
            UnitId = unitId,
            BuildingId = unit.BuildingId,
            Remaining = count,
            UnitSeconds = seconds,
            DueAt = startsAt.AddSeconds(seconds),
        }, null);
    }

    /// <summary>Takes in the unit that is ready. True when the batch is finished.</summary>
    public bool CompleteUnit(TrainingOrder order)
    {
        var units = Units.ToArray();
        units[order.UnitId - 1]++;
        Units = units;

        order.Remaining--;
        if (order.Remaining == 0)
        {
            return true;
        }

        order.DueAt = order.DueAt.AddSeconds(order.UnitSeconds);
        return false;
    }

    /// <summary>
    /// Takes in every unit the batch still owes and moves the later batches of the same building forward.
    /// The caller removes the order.
    /// </summary>
    public CancelError? FinishTraining(long orderId, IReadOnlyCollection<TrainingOrder> training, DateTimeOffset now)
    {
        if (training.SingleOrDefault(o => o.Id == orderId) is not { } finished)
        {
            return CancelError.NotFound;
        }

        CloseGap(finished, training, now);

        var units = Units.ToArray();
        units[finished.UnitId - 1] += finished.Remaining;
        Units = units;
        return null;
    }

    private static void CloseGap(TrainingOrder leaving, IReadOnlyCollection<TrainingOrder> training, DateTimeOffset now)
    {
        var queue = training.Where(o => o.BuildingId == leaving.BuildingId)
            .OrderBy(o => o.DueAt).ThenBy(o => o.Id).ToList();
        var index = queue.IndexOf(leaving);
        var start = index == 0 ? now : queue[index - 1].EndsAt;
        foreach (var order in queue.Skip(index + 1))
        {
            order.DueAt = start.AddSeconds(order.UnitSeconds);
            start = order.EndsAt;
        }
    }

    /// <summary>
    /// Refunds 75% of the untrained units and moves the later batches of the same building forward.
    /// The caller removes the order.
    /// </summary>
    public CancelError? CancelTraining(long orderId, IReadOnlyCollection<TrainingOrder> training, DateTimeOffset now)
    {
        if (training.SingleOrDefault(o => o.Id == orderId) is not { } cancelled)
        {
            return CancelError.NotFound;
        }

        CloseGap(cancelled, training, now);

        var cost = GameRules.Unit(cancelled.UnitId).Cost;
        var share = cancelled.Remaining * CancelRefund;
        Receive(new ResourceAmounts(cost.Wood * share, cost.Clay * share, cost.Iron * share));
        return null;
    }
}
