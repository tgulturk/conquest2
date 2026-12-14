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

/// <summary>The next level a building could be raised to.</summary>
public sealed record Upgrade(int Level, ResourceAmounts Cost, int DurationSeconds);
