namespace Conquest.Domain;

public sealed class World
{
    /// <summary>The only world of the first release.</summary>
    public const int DefaultId = 1;

    public int Id { get; set; }
    public required string Name { get; set; }
    public double Speed { get; set; } = 1;
    public int MapSize { get; set; } = 100;

    /// <summary>The bandits that hold the obelisk when the world opens: spearmen and swordsmen.</summary>
    public int ObeliskSpearmen { get; set; } = 200;

    public int ObeliskSwordsmen { get; set; } = 200;

    /// <summary>After the obelisk changes hands nobody can attack it for this long; support can still walk in.</summary>
    public int ObeliskProtectionMinutes { get; set; } = 30;

    /// <summary>What the clan (or the lone holder) gains on production, attack and defence, in percent.</summary>
    public int ObeliskBonusPercent { get; set; } = 25;
}
