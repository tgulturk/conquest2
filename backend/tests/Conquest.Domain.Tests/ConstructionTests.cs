using Conquest.Domain.Villages;

namespace Conquest.Domain.Tests;

public class ConstructionTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddYears(56);

    private readonly Village _village = Village.Found(World.DefaultId, Guid.NewGuid(), "Deneme köyü", 1, 2, Now);
    private readonly List<ConstructionOrder> _queue = [];

    private ConstructionOrder Build(int buildingId, double speed = 1)
    {
        var (order, error) = _village.Build(buildingId, _queue, Now, speed);
        Assert.Null(error);
        order!.Id = _queue.Count + 1;
        _queue.Add(order);
        return order;
    }

    private BuildError? Refusal(int buildingId) => _village.Build(buildingId, _queue, Now, 1).Error;

    [Fact]
    public void Production_adds_the_hourly_output()
    {
        _village.Settle([], Now.AddHours(1), 1);

        Assert.Equal(750 + GameRules.HourlyProduction(1), _village.Wood, 6);
    }

    [Fact]
    public void World_speed_multiplies_production_and_divides_build_time()
    {
        var normal = _village.NextUpgrade(BuildingIds.Timber, _queue, 1)!.DurationSeconds;
        var fast = _village.NextUpgrade(BuildingIds.Timber, _queue, 2)!.DurationSeconds;
        _village.Settle([], Now.AddHours(0.5), 2);

        Assert.Equal((int)Math.Round(normal / 2.0), fast);
        Assert.Equal(750 + GameRules.HourlyProduction(1), _village.Wood, 6);
    }

    [Fact]
    public void Stock_stops_at_the_warehouse_capacity()
    {
        _village.Settle([], Now.AddHours(1000), 1);

        Assert.Equal((1000, 1000, 1000), (_village.Wood, _village.Clay, _village.Iron));
    }

    [Fact]
    public void Production_never_takes_away_stock_above_the_capacity()
    {
        _village.Wood = 5000;
        _village.Settle([], Now.AddHours(1), 1);

        Assert.Equal(5000, _village.Wood);
    }

    [Fact]
    public void An_order_is_paid_up_front_and_completes_when_due()
    {
        var order = Build(BuildingIds.Timber);

        Assert.Equal(2, order.TargetLevel);
        Assert.Equal(750 - order.Wood, _village.Wood);
        Assert.Equal(Now.AddSeconds(order.DurationSeconds), order.DueAt);

        Assert.Empty(_village.Settle(_queue, order.DueAt.AddSeconds(-1), 1));
        Assert.Single(_village.Settle(_queue, order.DueAt, 1));
        Assert.Equal(2, _village.LevelOf(BuildingIds.Timber));
    }

    [Fact]
    public void The_old_rate_applies_until_completion_and_the_new_rate_after_it()
    {
        var order = Build(BuildingIds.Timber);
        var afterPaying = _village.Wood;

        _village.Settle(_queue, order.DueAt.AddHours(1), 1);

        var expected = afterPaying + GameRules.HourlyProduction(1) * order.DurationSeconds / 3600
            + GameRules.HourlyProduction(2);
        Assert.Equal(expected, _village.Wood, 6);
    }

    [Fact]
    public void The_queue_holds_two_orders_and_the_second_starts_after_the_first()
    {
        var first = Build(BuildingIds.Clay);
        var second = Build(BuildingIds.Iron);

        Assert.Equal(first.DueAt, second.StartsAt);
        Assert.Equal(BuildError.QueueFull, Refusal(BuildingIds.Timber));
    }

    [Fact]
    public void Requirements_and_resources_are_checked()
    {
        Assert.Equal(BuildError.MissingRequirement, Refusal(8));
        Assert.Equal(BuildError.InvalidBuilding, Refusal(99));

        _village.Wood = 0;
        Assert.Equal(BuildError.NotEnoughResources, Refusal(BuildingIds.Timber));
    }

    [Fact]
    public void The_workshop_waits_for_a_main_building_and_a_smithy_of_level_ten()
    {
        Assert.Equal(BuildError.MissingRequirement, Refusal(BuildingIds.Workshop));

        _village.Buildings.Single(b => b.BuildingId == BuildingIds.Main).Level = 10;
        _village.Buildings.Single(b => b.BuildingId == BuildingIds.Smithy).Level = 10;

        Assert.Equal(1, Build(BuildingIds.Workshop).TargetLevel);
    }

    [Fact]
    public void A_building_at_its_top_level_cannot_be_raised()
    {
        // The command centre has a single level.
        Assert.Equal(BuildError.MaxLevel, Refusal(6));
    }

    [Fact]
    public void A_higher_main_building_shortens_construction()
    {
        var slow = _village.NextUpgrade(BuildingIds.Timber, _queue, 1)!.DurationSeconds;
        _village.Buildings.Single(b => b.BuildingId == BuildingIds.Main).Level = 10;

        Assert.True(_village.NextUpgrade(BuildingIds.Timber, _queue, 1)!.DurationSeconds < slow);
    }

    [Fact]
    public void Cancelling_the_running_order_refunds_75_percent_and_starts_the_next_one_now()
    {
        var first = Build(BuildingIds.Clay);
        var second = Build(BuildingIds.Iron);
        var wood = _village.Wood;
        var later = Now.AddSeconds(5);

        Assert.Null(_village.Cancel(first.Id, _queue, later));

        Assert.Equal(wood + first.Wood * 0.75, _village.Wood, 6);
        Assert.Equal((later, later.AddSeconds(second.DurationSeconds)), (second.StartsAt, second.DueAt));
    }

    [Fact]
    public void A_refund_does_not_overfill_the_warehouse()
    {
        var order = Build(BuildingIds.Timber);
        _village.Wood = 1000;

        _village.Cancel(order.Id, _queue, Now);

        Assert.Equal(1000, _village.Wood);
    }

    [Fact]
    public void The_later_level_of_a_building_is_cancelled_first()
    {
        var first = Build(BuildingIds.Timber);
        Build(BuildingIds.Timber);

        Assert.Equal(CancelError.CancelLaterFirst, _village.Cancel(first.Id, _queue, Now));
    }
}
