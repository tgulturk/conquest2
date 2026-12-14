using Conquest.Domain.Villages;

namespace Conquest.Domain.Tests;

public class VillageTests
{
    private static readonly Village Village =
        Village.Found(World.DefaultId, Guid.NewGuid(), "Deneme köyü", 3, 4, DateTimeOffset.UnixEpoch.AddYears(56));

    [Fact]
    public void New_village_has_750_of_each_resource_and_full_loyalty()
    {
        Assert.Equal((750, 750, 750), (Village.Wood, Village.Clay, Village.Iron));
        Assert.Equal(100, Village.Loyalty);
    }

    [Fact]
    public void Buildings_one_to_seven_start_at_level_one_and_the_rest_at_zero() =>
        Assert.All(Village.Buildings, b => Assert.Equal(b.BuildingId <= 7 ? 1 : 0, b.Level));

    [Fact]
    public void Workshop_is_left_out() =>
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 15], Village.Buildings.Select(b => b.BuildingId).Order());

    [Fact]
    public void New_village_is_worth_39_points_as_in_the_legacy_game() => Assert.Equal(39, Village.Points);
}
