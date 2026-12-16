using System.Text.Json;
using Conquest.Domain.Villages;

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

    /// <summary>
    /// As far down as catapults can take a building. A village cannot do without its main building, its farm
    /// or its warehouse; the rest can be razed.
    /// </summary>
    public static int LowestLevel(int buildingId) =>
        buildingId is BuildingIds.Main or BuildingIds.Farm or BuildingIds.Warehouse ? 1 : 0;

    public static int ResourceCapacity(int warehouseLevel) =>
        Data.ResourceCapacity.Single(row => row.BLevel == warehouseLevel).Capacity;

    /// <summary>Hourly output of a mine at normal world speed: the value the legacy screens showed.</summary>
    public static double HourlyProduction(int mineLevel) =>
        // A razed mine still yields a trickle, or a village with all three razed could never rebuild one.
        mineLevel <= 0 ? 5 : Data.ResourceIncrement.Single(row => row.BLevel == mineLevel).Increment * 360;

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

    /// <summary>The units of the first release, in number order (unit 1 first).</summary>
    public static IReadOnlyList<UnitType> Units { get; } = Data.Units
        .Where(row => row.UID <= UnitIds.Count)
        .OrderBy(row => row.UID)
        .Select(row => new UnitType(
            row.UID, new ResourceAmounts(row.U1price, row.U2price, row.U3price), row.UPopulation,
            row.UAttack, row.UGDefense, row.UCDefense, row.USpeed, row.UCarry, row.UTime, row.BId))
        .ToList();

    public static UnitType Unit(int unitId) => Units[unitId - 1];

    /// <summary>Buildings a unit needs: the one that trains it, and whatever the data adds.</summary>
    public static IEnumerable<BuildingRequirement> UnitRequirements(int unitId) =>
        Data.UnitRequirement
            .Where(row => row.UID == unitId)
            .Select(row => new BuildingRequirement(row.BID, row.BLevel))
            .Prepend(new BuildingRequirement(Unit(unitId).BuildingId, 1))
            .GroupBy(required => required.BuildingId)
            .Select(group => group.MaxBy(required => required.Level)!);

    /// <summary>Percent of the training time that remains; 100 for buildings without a reduction.</summary>
    public static int TrainingTimePercent(int buildingId, int level) =>
        Data.TimeReduce.SingleOrDefault(row => row.BID == buildingId && row.BLevel == level)?.TimeReduce ?? 100;

    public static int PopulationCapacity(int farmLevel) =>
        Data.Population.SingleOrDefault(row => row.BLevel == farmLevel)?.Population ?? 0;

    public static int WallDefense(int wallLevel) =>
        Data.WallDefense.SingleOrDefault(row => row.BLevel == wallLevel)?.WDefense ?? 0;

    /// <summary>
    /// The level the wall fights at: the rams that arrive knock it down before the battle, by half of it at
    /// most. This is for the battle only; what the wall loses for good is <see cref="WallDrop"/>.
    /// </summary>
    public static int WallInBattle(int wallLevel, int rams)
    {
        if (wallLevel <= 0 || rams <= 0)
        {
            return wallLevel;
        }

        var knocked = (int)Math.Round(wallLevel - rams / (4 * Math.Pow(1.09, wallLevel)), MidpointRounding.AwayFromZero);
        return Math.Max(knocked, (int)Math.Round(wallLevel / 2.0, MidpointRounding.AwayFromZero));
    }

    /// <summary>Levels the wall loses to this many effective rams.</summary>
    public static int WallDrop(int wallLevel, double rams) =>
        SiegeDrop(wallLevel, rams, Data.SiegeRams.Select(row => row.Rams).ToList());

    /// <summary>Levels a building loses to this many effective catapults.</summary>
    public static int BuildingDrop(int level, double catapults) =>
        SiegeDrop(level, catapults, Data.SiegeCatapults.Select(row => row.Catapults).ToList());

    // The table holds how many siege units take level L down to nothing. What is left falls evenly with
    // the units and is rounded to a whole level, which is how the original game's simulator behaves. A
    // level only reads 0 once rounding says so, so the count that "just" clears it sits half a level
    // short of the straight line; the line is stretched to put the table's number exactly there.
    private static int SiegeDrop(int level, double units, List<int> table)
    {
        if (level <= 0 || units <= 0)
        {
            return 0;
        }

        var full = table[Math.Min(level, table.Count) - 1];
        var stretched = (2.0 * full - 1) * level / (2 * level - 1);
        var left = Math.Round(level * (1 - units / stretched), MidpointRounding.AwayFromZero);
        return Math.Clamp(level - (int)Math.Max(0, left), 0, level);
    }

    public static int Merchants(int marketLevel) =>
        Data.MarketMerchants.SingleOrDefault(row => row.BLevel == marketLevel)?.Merchants ?? 0;

    /// <summary>Amount of each resource a Hidden Store of this level keeps from looters.</summary>
    public static int HiddenResources(int level) =>
        Data.HiddenResources.SingleOrDefault(row => row.BLevel == level)?.HiddenResources ?? 0;

    /// <summary>What the smithy charges before a unit can be trained; null if none is needed.</summary>
    public static ResearchType? Research(int unitId) =>
        Data.UnitResearch
            .Where(row => row.UID == unitId)
            .Select(row => new ResearchType(new ResourceAmounts(row.Wood, row.Clay, row.Iron), row.Time))
            .SingleOrDefault();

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
        List<RequirementRow> BuildingRequirement,
        List<UnitRow> Units,
        List<UnitRequirementRow> UnitRequirement,
        List<PopulationRow> Population,
        List<WallRow> WallDefense,
        List<HiddenRow> HiddenResources,
        List<ResearchRow> UnitResearch,
        List<MerchantRow> MarketMerchants,
        List<RamRow> SiegeRams,
        List<CatapultRow> SiegeCatapults);

    private sealed record RamRow(int BLevel, int Rams);
    private sealed record CatapultRow(int BLevel, int Catapults);

    private sealed record UnitRow(
        int UID, int U1price, int U2price, int U3price, int UPopulation, int UAttack, int UGDefense,
        int UCDefense, int USpeed, int UCarry, int UTime, int BId);

    private sealed record UnitRequirementRow(int UID, int BID, int BLevel);

    private sealed record MerchantRow(int BLevel, int Merchants);

    private sealed record PopulationRow(int BLevel, int Population);

    private sealed record WallRow(int BLevel, int WDefense);

    private sealed record HiddenRow(int BLevel, int HiddenResources);

    private sealed record ResearchRow(int UID, int Wood, int Clay, int Iron, int Time);

    private sealed record BuildingPointRow(int BID, int BLevel, int Point);

    private sealed record CapacityRow(int BLevel, int Capacity);

    private sealed record IncrementRow(int BLevel, double Increment);

    private sealed record PriceRow(int BID, int BLevel, int RID, int Price);

    private sealed record BuildTimeRow(int BID, int BLevel, int Time);

    private sealed record TimeReduceRow(int BID, int BLevel, int TimeReduce);

    private sealed record RequirementRow(int BID, int RequireID, int RequireLevel);
}

public sealed record BuildingType(int BID, string BName, int StartingLevel);

/// <summary>Speed is the legacy value: a sixth of it is the seconds needed to walk one field.</summary>
public sealed record UnitType(
    int Id, ResourceAmounts Cost, int Population, int Attack, int InfantryDefense, int CavalryDefense,
    int Speed, int Carry, int TrainSeconds, int BuildingId);

public sealed record ResearchType(ResourceAmounts Cost, int Seconds);

public sealed record BuildingRequirement(int BuildingId, int Level);

public readonly record struct ResourceAmounts(double Wood, double Clay, double Iron);
