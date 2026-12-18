using System.Globalization;
using System.Text.Json;
using Conquest.Domain;
using Conquest.Domain.Villages;

namespace Conquest.Domain.Tests;

/// <summary>The legacy database export (docs/eski-db) is the source of truth for balance data.</summary>
public class GameDataTests
{
    private const int HiddenStoreBuildingId = 15;
    private const int FirstSiegeUnitId = 8;

    private static readonly JsonElement Legacy = Parse(File.OpenRead(LegacyExportPath()));
    private static readonly JsonElement Current = Parse(GameData.OpenJson());

    public static TheoryData<string> LegacyTables() => new(Legacy.EnumerateObject().Select(table => table.Name));

    [Theory]
    [MemberData(nameof(LegacyTables))]
    public void Table_matches_the_legacy_database(string table)
    {
        // Build and training times differ from the old database on purpose (see Building_times_follow_the_chosen_pace).
        if (table == "BuildTime")
        {
            return;
        }

        var columns = Rows(Legacy, table).First().EnumerateObject().Select(column => column.Name)
            .Where(column => !(table == "Units" && column == "uTime")).ToArray();

        var expected = Rows(Legacy, table)
            .Where(row => !(table == "Units" && int.Parse(row.GetProperty("uID").GetString()!, CultureInfo.InvariantCulture) >= FirstSiegeUnitId))
            .Select(row => Describe(row, columns))
            .Select(row => table == "Units" ? WithKlanlarSwordsman(row) : row)
            .Order()
            .ToList();
        var actual = Rows(Current, table)
            .Where(row => !(row.TryGetProperty("bID", out var id) && id.GetInt32() == HiddenStoreBuildingId))
            .Where(row => !(table is "Units" or "UnitRequirement" && row.GetProperty("uID").GetInt32() >= FirstSiegeUnitId))
            .Select(row => Describe(row, columns))
            .Order()
            .ToList();

        Assert.Equal(expected, actual);
    }

    // The one legacy unit number that was changed on purpose: the swordsman's defense against cavalry, 15 to 25,
    // to match the battles measured in Klanlar.
    private static string WithKlanlarSwordsman(string row) =>
        row.Contains("uID=2 |") ? row.Replace("uCDefense=15", "uCDefense=25") : row;

    [Fact]
    public void Hidden_store_is_the_only_building_added_to_the_legacy_game()
    {
        var added = Rows(Current, "Buildings").Select(row => row.GetProperty("bID").GetInt32())
            .Except(Rows(Legacy, "Buildings").Select(row => int.Parse(row.GetProperty("bID").GetString()!, CultureInfo.InvariantCulture)));

        Assert.Equal([HiddenStoreBuildingId], added);
        Assert.NotEmpty(Rows(Current, "HiddenResources"));
    }

    // The ram is the legacy row with a pace that fits it (the export has it walking six times as fast as a
    // spy), and the catapult comes from the prototype's data. Neither is in the legacy export's units.
    [Theory]
    [InlineData(8, "Şahmerdan", 300, 200, 200, 5)]
    [InlineData(9, "Mancınık", 320, 400, 100, 8)]
    public void Siege_units_are_slow_and_cost_what_the_prototype_says(
        int id, string name, int wood, int clay, int iron, int population)
    {
        var unit = Rows(Current, "Units").Single(row => row.GetProperty("uID").GetInt32() == id);

        Assert.Equal(name, unit.GetProperty("uName").GetString());
        Assert.Equal((wood, clay, iron, population), (
            unit.GetProperty("u1price").GetInt32(), unit.GetProperty("u2price").GetInt32(),
            unit.GetProperty("u3price").GetInt32(), unit.GetProperty("uPopulation").GetInt32()));
        Assert.Equal(600, unit.GetProperty("uSpeed").GetInt32());
        Assert.Equal(14, unit.GetProperty("bId").GetInt32());
    }

    // Not in the legacy export either: the smithy has to research the ram and the catapult first.
    [Fact]
    public void Siege_units_are_researched_in_the_smithy()
    {
        Assert.Equal((1200, 1600, 800), Cost(GameRules.Research(8)!));
        Assert.Equal((1600, 2000, 1200), Cost(GameRules.Research(9)!));
        Assert.Equal(
            [(14, 2), (10, 12)],
            GameRules.UnitRequirements(9).Select(required => (required.BuildingId, required.Level)).OrderByDescending(r => r.BuildingId));

        static (double, double, double) Cost(ResearchType research) => (research.Cost.Wood, research.Cost.Clay, research.Cost.Iron);
    }

    // Building times are Klanlar's 1x value divided by 4.35 (how much faster than Klanlar our resource income is)
    // and then halved. The Stable and the Workshop take half of that again, the Smithy 70% of it, and the
    // Palace keeps the unhalved value.
    [Theory]
    [InlineData(1, 1, 104)]
    [InlineData(1, 20, 3307)]
    [InlineData(8, 10, 1068)]
    [InlineData(9, 10, 1780)]
    [InlineData(14, 10, 1780)]
    [InlineData(10, 20, 15431)]
    [InlineData(12, 10, 1602)]
    [InlineData(13, 1, 28800)]
    public void Building_times_follow_the_chosen_pace(int buildingId, int level, int seconds) =>
        Assert.Equal(seconds, GameRules.BaseBuildSeconds(buildingId, level));

    [Theory]
    [InlineData(UnitIds.Spearman, 235)]
    [InlineData(UnitIds.LightCavalry, 414)]
    [InlineData(UnitIds.Catapult, 1656)]
    public void Training_times_follow_Klanlar(int unitId, int seconds) =>
        Assert.Equal(seconds, GameRules.Unit(unitId).TrainSeconds);

    [Fact]
    public void Siege_tables_cover_the_wall_and_the_buildings()
    {
        Assert.Equal(20, Rows(Current, "SiegeRams").Count());
        Assert.Equal(30, Rows(Current, "SiegeCatapults").Count());
        Assert.Equal(Enumerable.Range(1, 20), Rows(Current, "SiegeRams").Select(row => row.GetProperty("bLevel").GetInt32()));
    }

    private static IEnumerable<JsonElement> Rows(JsonElement data, string table)
    {
        var rows = data.GetProperty(table);
        return rows.ValueKind == JsonValueKind.Array ? rows.EnumerateArray() : [rows];
    }

    private static string Describe(JsonElement row, string[] columns) =>
        string.Join(" | ", columns.Select(column => $"{column}={Normalize(row.GetProperty(column))}"));

    // The export stores every value as text, and build times as HH:MM:SS.
    private static string Normalize(JsonElement value)
    {
        var text = value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();

        if (text.Contains(':') && TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var time))
        {
            return time.TotalSeconds.ToString(CultureInfo.InvariantCulture);
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? Math.Round(number, 10).ToString(CultureInfo.InvariantCulture)
            : text;
    }

    private static JsonElement Parse(Stream stream)
    {
        using (stream)
        {
            using var document = JsonDocument.Parse(stream);
            return document.RootElement.Clone();
        }
    }

    private static string LegacyExportPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, "docs", "eski-db", "oyun-verisi.json");
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException("docs/eski-db/oyun-verisi.json was not found above the test directory.");
    }
}
