using System.Text.Json;

namespace Conquest.Domain;

/// <summary>Typed access to the parts of <see cref="GameData"/> that the rules use.</summary>
public static class GameRules
{
    private static readonly Tables Data = Load();

    public static IReadOnlyList<BuildingType> Buildings => Data.Buildings;

    /// <summary>Points a building is worth: the sum of the points of every level it has reached.</summary>
    public static int Points(int buildingId, int level) =>
        Data.BuildingPoints.Where(row => row.BID == buildingId && row.BLevel <= level).Sum(row => row.Point);

    public static int ResourceCapacity(int warehouseLevel) =>
        Data.ResourceCapacity.Single(row => row.BLevel == warehouseLevel).Capacity;

    private static Tables Load()
    {
        using var stream = GameData.OpenJson();
        return JsonSerializer.Deserialize<Tables>(stream, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException("Game data is empty.");
    }

    private sealed record Tables(
        List<BuildingType> Buildings,
        List<BuildingPointRow> BuildingPoints,
        List<CapacityRow> ResourceCapacity);

    private sealed record BuildingPointRow(int BID, int BLevel, int Point);

    private sealed record CapacityRow(int BLevel, int Capacity);
}

public sealed record BuildingType(int BID, string BName, int StartingLevel);
