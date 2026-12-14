using System.Globalization;
using System.Text.Json;
using Conquest.Domain;

namespace Conquest.Domain.Tests;

/// <summary>The legacy database export (docs/eski-db) is the source of truth for balance data.</summary>
public class GameDataTests
{
    private const int HiddenStoreBuildingId = 15;

    private static readonly JsonElement Legacy = Parse(File.OpenRead(LegacyExportPath()));
    private static readonly JsonElement Current = Parse(GameData.OpenJson());

    public static TheoryData<string> LegacyTables() => new(Legacy.EnumerateObject().Select(table => table.Name));

    [Theory]
    [MemberData(nameof(LegacyTables))]
    public void Table_matches_the_legacy_database(string table)
    {
        var columns = Rows(Legacy, table).First().EnumerateObject().Select(column => column.Name).ToArray();

        var expected = Rows(Legacy, table).Select(row => Describe(row, columns)).Order().ToList();
        var actual = Rows(Current, table)
            .Where(row => !(row.TryGetProperty("bID", out var id) && id.GetInt32() == HiddenStoreBuildingId))
            .Select(row => Describe(row, columns))
            .Order()
            .ToList();

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Hidden_store_is_the_only_building_added_to_the_legacy_game()
    {
        var added = Rows(Current, "Buildings").Select(row => row.GetProperty("bID").GetInt32())
            .Except(Rows(Legacy, "Buildings").Select(row => int.Parse(row.GetProperty("bID").GetString()!, CultureInfo.InvariantCulture)));

        Assert.Equal([HiddenStoreBuildingId], added);
        Assert.NotEmpty(Rows(Current, "HiddenResources"));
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
