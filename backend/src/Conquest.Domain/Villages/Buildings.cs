namespace Conquest.Domain.Villages;

/// <summary>Building numbers come from the legacy database.</summary>
public static class BuildingIds
{
    public const int Main = 1;
    public const int Timber = 2;
    public const int Clay = 3;
    public const int Iron = 4;
    public const int Warehouse = 7;

    /// <summary>Present in the data but left out of the first release (rule C7).</summary>
    public const int Workshop = 14;
}

public sealed class VillageBuilding
{
    public Guid VillageId { get; set; }
    public int BuildingId { get; set; }
    public int Level { get; set; }
}
