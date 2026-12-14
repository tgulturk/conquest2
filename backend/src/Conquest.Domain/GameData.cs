namespace Conquest.Domain;

/// <summary>Balance data taken from the original game's database, plus the Hidden Store.</summary>
public static class GameData
{
    public static Stream OpenJson() =>
        typeof(GameData).Assembly.GetManifestResourceStream("Conquest.Domain.Data.game-data.json")
        ?? throw new InvalidOperationException("Embedded game data is missing.");
}
