using Conquest.Domain;
using Conquest.Domain.Villages;

namespace Conquest.Domain.Tests;

public class AffordableTests
{
    private static Village With(double wood, double clay, double iron)
    {
        var village = Village.Found(World.DefaultId, Guid.NewGuid(), "Deneme köyü", 3, 4, DateTimeOffset.UnixEpoch.AddYears(56));
        (village.Wood, village.Clay, village.Iron) = (wood, clay, iron);
        return village;
    }

    [Fact]
    public void Nothing_to_wait_for_when_it_is_already_in_store() =>
        Assert.Equal((0d, (AffordBlocker?)null), With(500, 500, 500).UntilAffordable(new(500, 400, 300), 1));

    [Fact]
    public void The_resource_that_takes_longest_decides()
    {
        var village = With(100, 100, 100);
        var rate = village.HourlyProduction(1);

        var (seconds, blocker) = village.UntilAffordable(
            new(100 + (int)rate.Wood, 100 + (int)(2 * rate.Clay), 100), 1);

        Assert.Null(blocker);
        Assert.Equal(Math.Max((int)rate.Wood / rate.Wood, (int)(2 * rate.Clay) / rate.Clay) * 3600, seconds!.Value, 3);
    }

    [Fact]
    public void A_faster_world_waits_less()
    {
        var village = With(100, 500, 500);
        var cost = new ResourceAmounts(400, 0, 0);

        Assert.Equal(
            village.UntilAffordable(cost, 1).Seconds!.Value / 4, village.UntilAffordable(cost, 4).Seconds!.Value, 3);
    }

    [Fact]
    public void A_price_over_the_warehouse_is_never_reached()
    {
        var village = With(100, 100, 100);

        Assert.Equal(
            ((double?)null, (AffordBlocker?)AffordBlocker.Capacity),
            village.UntilAffordable(new(0, village.Capacity + 1, 0), 1));
    }

    [Fact]
    public void A_price_of_exactly_the_warehouse_is_reached()
    {
        var village = With(100, 100, 100);

        Assert.Null(village.UntilAffordable(new(village.Capacity, 0, 0), 1).Blocker);
    }

    [Fact]
    public void More_than_the_warehouse_already_in_store_pays_for_itself()
    {
        var village = With(100_000, 100_000, 100_000);

        Assert.Equal((0d, (AffordBlocker?)null), village.UntilAffordable(new(village.Capacity + 1, 0, 0), 1));
    }

    [Fact]
    public void A_short_resource_nobody_produces_is_never_reached()
    {
        var village = With(100, 100, 100);
        village.Buildings.Single(b => b.BuildingId == BuildingIds.Iron).Level = 0;

        var rate = village.HourlyProduction(1).Iron;
        // Level 0 mines may still trickle, by the game's data; only a rate of nothing blocks.
        var expected = rate > 0 ? (AffordBlocker?)null : AffordBlocker.NoProduction;
        Assert.Equal(expected, village.UntilAffordable(new(0, 0, 500), 1).Blocker);
    }

    [Fact]
    public void A_world_that_stands_still_produces_nothing() =>
        Assert.Equal(
            ((double?)null, (AffordBlocker?)AffordBlocker.NoProduction),
            With(100, 500, 500).UntilAffordable(new(400, 0, 0), 0));
}
