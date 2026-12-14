using System.Text.Json;

namespace Conquest.Domain;

/// <summary>Typed access to the parts of <see cref="GameData"/> that the rules use.</summary>
public static class GameRules
{
    private const int MainBuildingId = 1;

    private static readonly Tables Data = Load();

    public static IReadOnlyList<BuildingType> Buildings => Data.Buildings;

    /// <summary>Points a building is worth: the sum of the points of every level it has reached.</summary>
    public static int Points(int buildingId, int level) =>
        Data.BuildingPoints.Where(row => row.BID == buildingId && row.BLevel <= level).Sum(row => row.Point);

    public static int ResourceCapacity(int warehouseLevel) =>
        Data.ResourceCapacity.Single(row => row.BLevel == warehouseLevel).Capacity;

    /// <summary>Hourly output of a mine at normal world speed: the value the legacy screens showed.</summary>
    public static double HourlyProduction(int mineLevel) =>
        mineLevel <= 0 ? 0 : Data.ResourceIncrement.Single(row => row.BLevel == mineLevel).Increment * 360;

    public static int MaxLevel(int buildingId) =>
        Data.BuildingPrices.Where(row => row.BID == buildingId).Max(row => row.BLevel);

    public static ResourceAmounts Price(int buildingId, int level)
    {
        double Of(int resourceId) => Data.BuildingPrices
            .Single(row => row.BID == buildingId && row.BLevel == level && row.RID == resourceId).Price;

        return new ResourceAmounts(Of(1), Of(2), Of(3));
    }

    /// <summary>Build time before the main building and the world speed shorten it.</summary>
    public static int BaseBuildSeconds(int buildingId, int level) =>
        Data.BuildTime.Single(row => row.BID == buildingId && row.BLevel == level).Time;

    /// <summary>Percent of the build time that remains with a main building of this level.</summary>
    public static int BuildTimePercent(int mainLevel) =>
        Data.TimeReduce.SingleOrDefault(row => row.BID == MainBuildingId && row.BLevel == mainLevel)?.TimeReduce ?? 100;

    public static IEnumerable<BuildingRequirement> Requirements(int buildingId) =>
        Data.BuildingRequirement
            .Where(row => row.BID == buildingId)
            .Select(row => new BuildingRequirement(row.RequireID, row.RequireLevel));

    private static Tables Load()
    {
        using var stream = GameData.OpenJson();
        return JsonSerializer.Deserialize<Tables>(stream, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException("Game data is empty.");
    }

    private sealed record Tables(
        List<BuildingType> Buildings,
        List<BuildingPointRow> BuildingPoints,
        List<CapacityRow> ResourceCapacity,
        List<IncrementRow> ResourceIncrement,
        List<PriceRow> BuildingPrices,
        List<BuildTimeRow> BuildTime,
        List<TimeReduceRow> TimeReduce,
        List<RequirementRow> BuildingRequirement);

    private sealed record BuildingPointRow(int BID, int BLevel, int Point);

    private sealed record CapacityRow(int BLevel, int Capacity);

    private sealed record IncrementRow(int BLevel, double Increment);

    private sealed record PriceRow(int BID, int BLevel, int RID, int Price);

    private sealed record BuildTimeRow(int BID, int BLevel, int Time);

    private sealed record TimeReduceRow(int BID, int BLevel, int TimeReduce);

    private sealed record RequirementRow(int BID, int RequireID, int RequireLevel);
}

public sealed record BuildingType(int BID, string BName, int StartingLevel);

public sealed record BuildingRequirement(int BuildingId, int Level);

public readonly record struct ResourceAmounts(double Wood, double Clay, double Iron);
