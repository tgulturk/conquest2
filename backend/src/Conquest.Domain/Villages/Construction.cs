namespace Conquest.Domain.Villages;

public enum BuildError
{
    InvalidBuilding,
    QueueFull,
    MaxLevel,
    MissingRequirement,
    NotEnoughResources,
}

public enum CancelError
{
    NotFound,

    /// <summary>A later order raises the same building further and has to be cancelled first.</summary>
    CancelLaterFirst,
}

/// <summary>Why waiting alone will never pay for something.</summary>
public enum AffordBlocker
{
    /// <summary>It costs more of a resource than the warehouse holds.</summary>
    Capacity,

    /// <summary>A resource is short and the village produces none of it.</summary>
    NoProduction,
}

/// <summary>The next level a building could be raised to.</summary>
public sealed record Upgrade(int Level, ResourceAmounts Cost, int DurationSeconds);
