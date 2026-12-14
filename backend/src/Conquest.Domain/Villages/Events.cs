namespace Conquest.Domain.Villages;

/// <summary>Something that happens in a village at a known time.</summary>
public abstract class GameEvent
{
    /// <summary>Grows with creation, which orders events that fall due at the same moment.</summary>
    public long Id { get; set; }

    public Guid VillageId { get; set; }
    public DateTimeOffset DueAt { get; set; }

    /// <summary>Optimistic concurrency token, so an event cannot be both cancelled and applied.</summary>
    public uint Version { get; set; }
}

/// <summary>One item of a village's construction queue, completed at <see cref="GameEvent.DueAt"/>.</summary>
public sealed class ConstructionOrder : GameEvent
{
    public int BuildingId { get; set; }
    public int TargetLevel { get; set; }

    /// <summary>What was paid, kept so that a refund does not depend on current prices.</summary>
    public double Wood { get; set; }
    public double Clay { get; set; }
    public double Iron { get; set; }

    public int DurationSeconds { get; set; }
    public DateTimeOffset StartsAt { get; set; }
}
