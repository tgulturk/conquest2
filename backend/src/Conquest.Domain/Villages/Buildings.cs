namespace Conquest.Domain.Villages;

/// <summary>Building numbers come from the legacy database.</summary>
public static class BuildingIds
{
    public const int Main = 1;
    public const int Timber = 2;
    public const int Clay = 3;
    public const int Iron = 4;
    public const int Farm = 5;
    public const int Warehouse = 7;
    public const int Barracks = 8;
    public const int Stable = 9;
    public const int Smithy = 10;
    public const int Wall = 11;
    public const int Market = 12;
    public const int Palace = 13;
    public const int HiddenStore = 15;

    /// <summary>Present in the data but left out of the first release (rule C7).</summary>
    public const int Workshop = 14;
}

public sealed class VillageBuilding
{
    public Guid VillageId { get; set; }
    public int BuildingId { get; set; }
    public int Level { get; set; }
}
