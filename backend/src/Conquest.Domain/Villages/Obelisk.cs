namespace Conquest.Domain.Villages;

public sealed partial class Village
{
    public const string ObeliskName = "Obelisk";

    /// <summary>The obelisk as the world opens: held by bandits, with no buildings.</summary>
    public static Village CreateObelisk(World world, int x, int y, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        WorldId = world.Id,
        Name = ObeliskName,
        X = x,
        Y = y,
        Loyalty = MaxLoyalty,
        LoyaltyChangedAt = now,
        ResourcesUpdatedAt = now,
        CreatedAt = now,
        IsObelisk = true,
        Units = Army.Of((UnitIds.Spearman, world.ObeliskSpearmen), (UnitIds.Swordsman, world.ObeliskSwordsmen)),
    };
}
