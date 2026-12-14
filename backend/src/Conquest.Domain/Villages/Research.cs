namespace Conquest.Domain.Villages;

/// <summary>The smithy working out how to equip a unit, done at <see cref="GameEvent.DueAt"/>.</summary>
public sealed class ResearchOrder : GameEvent
{
    public int UnitId { get; set; }
}

public enum ResearchError
{
    InvalidUnit,
    AlreadyResearched,
    ResearchBusy,
    MissingRequirement,
    NotEnoughResources,
}

public sealed partial class Village
{
    /// <summary>Numbers of the units this village has researched.</summary>
    public int[] Researched { get; set; } = [];

    public bool HasResearched(int unitId) => GameRules.Research(unitId) is null || Researched.Contains(unitId);

    /// <summary>What the unit itself needs, and a smithy to do the work in.</summary>
    public IEnumerable<BuildingRequirement> MissingResearchRequirements(int unitId) =>
        GameRules.UnitRequirements(unitId)
            .Append(new BuildingRequirement(BuildingIds.Smithy, 1))
            .GroupBy(required => required.BuildingId)
            .Select(group => group.MaxBy(required => required.Level)!)
            .Where(required => LevelOf(required.BuildingId) < required.Level);

    public int ResearchSeconds(int unitId, double speed)
    {
        var seconds = GameRules.Research(unitId)!.Seconds
            * GameRules.TrainingTimePercent(BuildingIds.Smithy, LevelOf(BuildingIds.Smithy)) / 100.0 / speed;

        return Math.Max(1, (int)Math.Round(seconds, MidpointRounding.AwayFromZero));
    }

    /// <summary>The smithy works on one unit at a time.</summary>
    public (ResearchOrder? Order, ResearchError? Error) StartResearch(
        int unitId, IReadOnlyCollection<ResearchOrder> queue, DateTimeOffset now, double speed)
    {
        if (unitId is < 1 or > UnitIds.Count || GameRules.Research(unitId) is not { } research)
        {
            return (null, ResearchError.InvalidUnit);
        }

        if (HasResearched(unitId))
        {
            return (null, ResearchError.AlreadyResearched);
        }

        if (queue.Count > 0)
        {
            return (null, ResearchError.ResearchBusy);
        }

        if (MissingResearchRequirements(unitId).Any())
        {
            return (null, ResearchError.MissingRequirement);
        }

        var cost = research.Cost;
        if (Wood < cost.Wood || Clay < cost.Clay || Iron < cost.Iron)
        {
            return (null, ResearchError.NotEnoughResources);
        }

        Wood -= cost.Wood;
        Clay -= cost.Clay;
        Iron -= cost.Iron;

        return (new ResearchOrder
        {
            VillageId = Id,
            UnitId = unitId,
            DueAt = now.AddSeconds(ResearchSeconds(unitId, speed)),
        }, null);
    }

    public void CompleteResearch(ResearchOrder order) => Researched = [.. Researched, order.UnitId];

    /// <summary>Refunds 75%. The caller removes the order.</summary>
    public CancelError? CancelResearch(long orderId, IReadOnlyCollection<ResearchOrder> queue)
    {
        if (queue.SingleOrDefault(o => o.Id == orderId) is not { } order)
        {
            return CancelError.NotFound;
        }

        var cost = GameRules.Research(order.UnitId)!.Cost;
        Receive(new ResourceAmounts(cost.Wood * CancelRefund, cost.Clay * CancelRefund, cost.Iron * CancelRefund));
        return null;
    }
}
