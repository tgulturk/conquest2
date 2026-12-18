using Conquest.Domain;
using Conquest.Domain.Villages;
using Xunit;

namespace Conquest.Domain.Tests;

public class SettlerTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddYears(56);
    private const int MapSize = 100;

    // A clearing of the map, and a village standing on another one.
    private static readonly (int X, int Y) Clearing = MapSlots.Cells[0];

    private readonly Village _village = Village.Found(World.DefaultId, Guid.NewGuid(), "Deneme köyü", 50, 50, Now);

    private void Level(int building, int level) =>
        _village.Buildings.Single(b => b.BuildingId == building).Level = level;

    private void Ready()
    {
        Level(BuildingIds.Main, 15);
        Level(BuildingIds.Smithy, 15);
        Level(BuildingIds.Market, 10);
        Level(BuildingIds.Warehouse, 15);
        Level(BuildingIds.RallyPoint, 1);
        (_village.Wood, _village.Clay, _village.Iron) = (30000, 30000, 30000);
        _village.CompleteResearch(new ResearchOrder { UnitId = UnitIds.Settler });
    }

    private TrainError? Refusal(int count = 1) => _village.Train(UnitIds.Settler, count, [], [], Now, 1).Error;

    [Fact]
    public void The_settler_needs_main_15_smithy_15_market_10_and_warehouse_15()
    {
        var missing = _village.MissingUnitRequirements(UnitIds.Settler)
            .Select(r => (r.BuildingId, r.Level)).OrderBy(r => r.BuildingId).ToList();

        Assert.Equal(
            [(BuildingIds.Main, 15), (BuildingIds.Warehouse, 15), (BuildingIds.Smithy, 15), (BuildingIds.Market, 10)],
            missing);
    }

    [Fact]
    public void Research_costs_ten_thousand_of_each_and_needs_the_same_buildings()
    {
        (_village.Wood, _village.Clay, _village.Iron) = (30000, 30000, 30000);
        Assert.Equal(ResearchError.MissingRequirement, _village.StartResearch(UnitIds.Settler, [], Now, 1).Error);

        Ready();
        _village.Researched = [];
        var (order, error) = _village.StartResearch(UnitIds.Settler, [], Now, 1);

        Assert.Null(error);
        Assert.NotNull(order);
        Assert.Equal((20000, 20000, 20000), (_village.Wood, _village.Clay, _village.Iron));
    }

    [Fact]
    public void Training_is_refused_before_the_research_and_costs_fifteen_thousand_of_each()
    {
        Ready();
        _village.Researched = [];
        Assert.Equal(TrainError.NotResearched, Refusal());

        _village.CompleteResearch(new ResearchOrder { UnitId = UnitIds.Settler });
        var (order, error) = _village.Train(UnitIds.Settler, 1, [], [], Now, 1);

        Assert.Null(error);
        Assert.Equal((15000, 15000, 15000), (_village.Wood, _village.Clay, _village.Iron));
        Assert.Equal(1, order!.Remaining);
    }

    [Fact]
    public void A_village_has_one_settler_at_a_time_wherever_it_is()
    {
        Ready();
        Assert.Equal(TrainError.SettlerLimit, Refusal(2));

        _village.Units = Army.Of((UnitIds.Settler, 1));
        Assert.Equal(TrainError.SettlerLimit, Refusal());

        _village.Units = Army.None();
        var marching = new[] { new ArmyMovement { VillageId = _village.Id, Units = Army.Of((UnitIds.Settler, 1)) } };
        Assert.Equal(
            TrainError.SettlerLimit, _village.Train(UnitIds.Settler, 1, [], marching, Now, 1).Error);

        var (training, _) = _village.Train(UnitIds.Settler, 1, [], [], Now, 1);
        Assert.Equal(TrainError.SettlerLimit, _village.Train(UnitIds.Settler, 1, [training!], [], Now, 1).Error);
    }

    [Fact]
    public void A_village_that_has_founded_never_trains_another_settler()
    {
        Ready();
        _village.HasFounded = true;

        Assert.Equal(TrainError.SettlerSpent, Refusal());
    }

    [Fact]
    public void The_settler_leaves_for_a_clearing_and_the_right_is_not_spent_yet()
    {
        Ready();
        _village.Units = Army.Of((UnitIds.Settler, 1));

        var (movement, error) = _village.SendSettler(Clearing.X, Clearing.Y, MapSize, false, Now, 1);

        Assert.Null(error);
        Assert.True(movement!.Founding);
        Assert.Equal((Clearing.X, Clearing.Y), (movement.TargetX!.Value, movement.TargetY!.Value));
        Assert.Equal(_village.Id, movement.TargetVillageId);
        Assert.Equal(Army.Of((UnitIds.Settler, 1)), movement.Units);
        Assert.Equal(Army.None(), _village.Units);
        Assert.False(_village.HasFounded);
        Assert.True(movement.DueAt > Now);
    }

    [Fact]
    public void Sending_the_settler_needs_a_rally_point_a_settler_a_free_right_and_a_free_clearing()
    {
        Ready();
        Level(BuildingIds.RallyPoint, 0);
        _village.Units = Army.Of((UnitIds.Settler, 1));
        Assert.Equal(FoundError.NoRallyPoint, Send(Clearing).Error);

        Level(BuildingIds.RallyPoint, 1);
        _village.Units = Army.None();
        Assert.Equal(FoundError.NoSettler, Send(Clearing).Error);

        _village.Units = Army.Of((UnitIds.Settler, 1));
        Assert.Equal(FoundError.NotAClearing, Send((Clearing.X + 1, Clearing.Y)).Error);
        Assert.Equal(FoundError.NotAClearing, _village.SendSettler(Clearing.X, Clearing.Y, 1, false, Now, 1).Error);
        Assert.Equal(FoundError.ClearingTaken, Send(Clearing, occupied: true).Error);

        _village.HasFounded = true;
        Assert.Equal(FoundError.AlreadyFounded, Send(Clearing).Error);
        Assert.Equal(Army.Of((UnitIds.Settler, 1)), _village.Units);
    }

    [Fact]
    public void A_settler_that_is_called_back_gets_home_whole()
    {
        Ready();
        _village.Units = Army.Of((UnitIds.Settler, 1));
        var movement = Send(Clearing).Movement!;
        movement.Id = 1;

        Assert.Null(_village.Recall(movement, Now.AddSeconds(5)));
        _village.Welcome(movement);

        Assert.Equal(Army.Of((UnitIds.Settler, 1)), _village.Units);
        Assert.False(_village.HasFounded);
    }

    [Fact]
    public void The_settler_goes_only_by_the_founding_march()
    {
        Ready();
        var other = Village.Found(World.DefaultId, Guid.NewGuid(), "Başka", 60, 60, Now);
        _village.Units = Army.Of((UnitIds.Settler, 1), (UnitIds.Spearman, 5));

        Assert.Equal(
            AttackError.SettlerSent,
            _village.Attack(other, Army.Of((UnitIds.Settler, 1), (UnitIds.Spearman, 5)), Now, 1).Error);
        Assert.Equal(
            SupportError.SettlerSent,
            _village.Support(other, Army.Of((UnitIds.Settler, 1)), Now, 1).Error);
    }

    [Fact]
    public void A_village_that_changes_hands_is_no_longer_a_capital_but_keeps_what_it_founded()
    {
        var village = Village.Found(World.DefaultId, Guid.NewGuid(), "Eski", 10, 10, Now, capital: true);
        village.HasFounded = true;
        Assert.True(village.IsCapital);

        Assert.True(village.Sway(100, Guid.NewGuid(), Now, 1));

        Assert.False(village.IsCapital);
        Assert.True(village.HasFounded);
    }

    private (ArmyMovement? Movement, FoundError? Error) Send((int X, int Y) at, bool occupied = false) =>
        _village.SendSettler(at.X, at.Y, MapSize, occupied, Now, 1);
}
