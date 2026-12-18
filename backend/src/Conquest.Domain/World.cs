namespace Conquest.Domain;

public sealed class World
{
    /// <summary>The only world of the first release.</summary>
    public const int DefaultId = 1;

    public int Id { get; set; }
    public required string Name { get; set; }
    public double Speed { get; set; } = 1;
    public int MapSize { get; set; } = 100;
}
