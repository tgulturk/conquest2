namespace Conquest.Domain.Villages;

public sealed class Village
{
    public const double StartingResource = 750;
    public const int StartingLoyalty = 100;

    public Guid Id { get; set; }
    public int WorldId { get; set; }

    /// <summary>Null for a bandit village, left behind by a deleted account.</summary>
    public Guid? OwnerId { get; set; }

    public required string Name { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Loyalty { get; set; }

    /// <summary>Resource amounts as of <see cref="ResourcesUpdatedAt"/>.</summary>
    public double Wood { get; set; }
    public double Clay { get; set; }
    public double Iron { get; set; }
    public DateTimeOffset ResourcesUpdatedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Optimistic concurrency token, so the same resources cannot be spent twice.</summary>
    public uint Version { get; set; }

    public List<VillageBuilding> Buildings { get; set; } = [];

    public int Points => Buildings.Sum(building => GameRules.Points(building.BuildingId, building.Level));

    public int LevelOf(int buildingId) => Buildings.SingleOrDefault(b => b.BuildingId == buildingId)?.Level ?? 0;

    public static Village Found(int worldId, Guid ownerId, string name, int x, int y, DateTimeOffset now)
    {
        var id = Guid.CreateVersion7(now);

        return new Village
        {
            Id = id,
            WorldId = worldId,
            OwnerId = ownerId,
            Name = name,
            X = x,
            Y = y,
            Loyalty = StartingLoyalty,
            Wood = StartingResource,
            Clay = StartingResource,
            Iron = StartingResource,
            ResourcesUpdatedAt = now,
            CreatedAt = now,
            Buildings = GameRules.Buildings
                .Where(type => type.BID != BuildingIds.Workshop)
                .Select(type => new VillageBuilding { VillageId = id, BuildingId = type.BID, Level = type.StartingLevel })
                .ToList(),
        };
    }
}
