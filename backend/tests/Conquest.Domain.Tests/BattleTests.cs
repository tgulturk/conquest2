using Conquest.Domain.Combat;
using Conquest.Domain.Villages;

namespace Conquest.Domain.Tests;

// Expected numbers are worked out by hand from the BinaKontrol procedure and the spy rules.
public class BattleTests
{
    private const int Spear = UnitIds.Spearman, Sword = UnitIds.Swordsman, Axe = UnitIds.Axeman;
    private const int Spy = UnitIds.Spy, Light = UnitIds.LightCavalry, Missionary = UnitIds.Missionary;

    private static void Losses(BattleOutcome outcome, int[] attacker, int[] defender)
    {
        Assert.Equal(attacker, outcome.AttackerLosses);
        Assert.Equal(defender, outcome.DefenderLosses);
    }

    [Fact]
    public void Nobody_dies_attacking_an_empty_village() =>
        Losses(Battle.Fight(Army.Of((Axe, 100)), Army.None(), 0, 0), Army.None(), Army.None());

    [Fact]
    public void Infantry_that_is_too_weak_dies_and_takes_half_its_ratio_with_it()
    {
        // 100*40 against 1000*15 is 26.67%: the defender loses 13.33%.
        var outcome = Battle.Fight(Army.Of((Axe, 100)), Army.Of((Spear, 1000)), 0, 0);

        Losses(outcome, Army.Of((Axe, 100)), Army.Of((Spear, 133)));
    }

    [Theory]
    [InlineData(44, 0, 93)]   // PS = 15000 * 1.44
    [InlineData(0, 25, 178)]  // PS = 15000 * 0.75: a lucky attacker meets less defense
    [InlineData(0, -25, 107)] // PS = 15000 * 1.25
    public void Wall_and_luck_scale_the_defense(int wall, int luck, int defenderLosses)
    {
        var outcome = Battle.Fight(Army.Of((Axe, 100)), Army.Of((Spear, 1000)), wall, luck);

        Assert.Equal(Army.Of((Spear, defenderLosses)), outcome.DefenderLosses);
    }

    [Fact]
    public void Stronger_infantry_wipes_out_the_defense_and_halves_round_up()
    {
        // 20 swordsmen defend with 1000 against 4000: the attacker loses 12.5% of 100 = 12.5 -> 13.
        var outcome = Battle.Fight(Army.Of((Axe, 100)), Army.Of((Sword, 20)), 0, 0);

        Losses(outcome, Army.Of((Axe, 13)), Army.Of((Sword, 20)));
    }

    [Fact]
    public void Cavalry_that_covers_the_defense_alone_loses_half_the_inverse_ratio()
    {
        // 4500 / 13000 / 2 = 17.3%.
        var outcome = Battle.Fight(Army.Of((Light, 100)), Army.Of((Spear, 100)), 0, 0);

        Losses(outcome, Army.Of((Light, 17)), Army.Of((Spear, 100)));
    }

    [Fact]
    public void Infantry_only_meets_what_the_cavalry_left_standing()
    {
        // Cavalry 1300/4500 = 28.9%, so the axes face 1500 * 71.1% and win; losses 1500/4000/2 = 18.75%.
        var outcome = Battle.Fight(Army.Of((Light, 10), (Axe, 100)), Army.Of((Spear, 100)), 0, 0);

        Losses(outcome, Army.Of((Light, 2), (Axe, 19)), Army.Of((Spear, 100)));
    }

    [Fact]
    public void When_both_arms_fail_the_defender_loses_the_mean_of_the_two_ratios()
    {
        // Infantry 400/1066.7 = 37.5%, cavalry 28.9%: the mean is 33.2%.
        var outcome = Battle.Fight(Army.Of((Light, 10), (Axe, 10)), Army.Of((Spear, 100)), 0, 0);

        Losses(outcome, Army.Of((Light, 10), (Axe, 10)), Army.Of((Spear, 33)));
    }

    [Fact]
    public void Losses_never_pass_the_whole_army()
    {
        // The old formula asks for 1875% here.
        var outcome = Battle.Fight(Army.Of((Light, 34), (Axe, 1)), Army.Of((Spear, 100)), 0, 0);

        Losses(outcome, Army.Of((Light, 34), (Axe, 1)), Army.Of((Spear, 100)));
    }

    [Fact]
    public void A_spy_mission_costs_the_defender_nothing()
    {
        var outcome = Battle.Fight(Army.Of((Spy, 10)), Army.Of((Spy, 5), (Spear, 10)), 0, 0);

        Losses(outcome, Army.Of((Spy, 5)), Army.None());
    }

    [Fact]
    public void A_missionary_alone_dies_at_a_defended_village_and_passes_an_empty_one()
    {
        Losses(
            Battle.Fight(Army.Of((Missionary, 1)), Army.Of((Spear, 100)), 0, 0),
            Army.Of((Missionary, 1)), Army.None());
        Losses(Battle.Fight(Army.Of((Missionary, 1)), Army.None(), 0, 0), Army.None(), Army.None());
    }

    [Theory]
    [InlineData(20, 0, 0)]
    [InlineData(20, 1, 1)]
    [InlineData(20, 3, 2)]
    [InlineData(20, 5, 3)]
    [InlineData(20, 8, 6)]
    [InlineData(20, 10, 8)]
    [InlineData(20, 12, 10)]
    [InlineData(20, 15, 14)]
    [InlineData(20, 18, 19)]
    [InlineData(20, 20, 20)]
    [InlineData(100, 25, 13)]
    [InlineData(1000, 500, 355)]
    public void Spy_losses_match_the_measured_values(int attacking, int defending, int lost) =>
        Assert.Equal(lost, Battle.SpyLosses(attacking, defending));

    [Fact]
    public void Loot_takes_thirds_and_fills_the_rest_from_clay_first()
    {
        Assert.Equal(new ResourceAmounts(100, 490, 10), Loot.Split(new ResourceAmounts(100, 1000, 10), 600));
        Assert.Equal(new ResourceAmounts(33, 34, 33), Loot.Split(new ResourceAmounts(500, 500, 500), 100));
        Assert.Equal(new ResourceAmounts(1, 1, 0), Loot.Split(new ResourceAmounts(500, 500, 500), 2));
    }
}

public class RaidTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddYears(56);

    private readonly Village _home = Village.Found(World.DefaultId, Guid.NewGuid(), "Saldıran", 0, 0, Now);
    private readonly Village _target = Village.Found(World.DefaultId, Guid.NewGuid(), "Savunan", 10, 0, Now);

    private int _loyaltyDrop = 25;
    private bool _conquerable = true;

    private (ArmyMovement Movement, BattleReport Report) Attack(int[] army, int? aim = null)
    {
        _home.Units = army.ToArray();
        var (movement, error) = _home.Attack(_target, army, Now, 1, aim);
        Assert.Null(error);
        return (movement!, Raid.Resolve(
            movement!, _home, _target, Army.Of((UnitIds.Axeman, 7)), 0, _loyaltyDrop, _conquerable, 1));
    }

    private void Level(Village village, int building, int level) =>
        village.Buildings.Single(b => b.BuildingId == building).Level = level;

    // The simulator must not drift from what a real attack does.
    [Theory]
    [InlineData(400, 120, 6, BuildingIds.Farm)]
    [InlineData(2000, 300, 10, BuildingIds.Farm)]
    [InlineData(2000, 300, 15, BuildingIds.Wall)]
    [InlineData(50, 900, 15, BuildingIds.Farm)]
    public void The_simulator_agrees_with_a_real_attack(int axemen, int spearmen, int wall, int aim)
    {
        Level(_target, BuildingIds.Wall, wall);
        Level(_target, BuildingIds.Farm, 12);
        _target.Units = Army.Of((UnitIds.Spearman, spearmen));
        var army = Army.Of((UnitIds.Axeman, axemen), (UnitIds.Ram, 40), (UnitIds.Catapult, 40));
        var expected = Simulation.Run(army, _target.Units, wall, 0, aim, _target.LevelOf(aim));

        var (_, report) = Attack(army, aim);

        Assert.Equal(report.AttackerWon, expected.AttackerWon);
        Assert.Equal(report.AttackerLosses, expected.AttackerLosses);
        Assert.Equal(report.DefenderLosses, expected.DefenderLosses);
        Assert.Equal(_target.LevelOf(BuildingIds.Wall), expected.WallAfter);
        Assert.Equal(_target.LevelOf(aim), expected.TargetAfter ?? _target.LevelOf(aim));
    }

    [Theory]
    [InlineData(UnitIds.Spearman, 600)]
    [InlineData(UnitIds.Swordsman, 717)]
    [InlineData(UnitIds.Axeman, 567)]
    [InlineData(UnitIds.Spy, 100)]
    [InlineData(UnitIds.LightCavalry, 217)]
    [InlineData(UnitIds.HeavyCavalry, 284)]
    [InlineData(UnitIds.Missionary, 1200)]
    [InlineData(UnitIds.Ram, 1000)]
    [InlineData(UnitIds.Catapult, 1000)]
    public void Ten_fields_take_a_sixth_of_the_unit_speed_each(int unit, int seconds) =>
        Assert.Equal(seconds, Village.TravelSeconds(_home, _target, Army.Of((unit, 1)), 1));

    [Fact]
    public void An_army_walks_with_its_slowest_unit()
    {
        var army = Army.Of((UnitIds.Spy, 1), (UnitIds.Swordsman, 1));

        Assert.Equal(717, Village.TravelSeconds(_home, _target, army, 1));
    }

    [Fact]
    public void Survivors_carry_the_loot_home_and_the_target_pays_for_it()
    {
        Level(_target, BuildingIds.HiddenStore, 1);
        _target.Units = Army.Of((UnitIds.Spearman, 100));

        var (movement, report) = Attack(Army.Of((UnitIds.Axeman, 1000)));

        Assert.True(report.AttackerWon);
        Assert.Equal(Army.Of((UnitIds.Axeman, 981)), movement.Units);
        Assert.Equal((600, 600, 600), (movement.Wood, movement.Clay, movement.Iron));
        Assert.Equal((150, 150, 150), (_target.Wood, _target.Clay, _target.Iron));
        Assert.Equal(Army.None(), _target.Units);
        Assert.True(movement.Returning);
        Assert.Equal(Now.AddSeconds(2 * movement.TravelSeconds), movement.DueAt);
        Assert.Null(report.SeenWood);
    }

    // Worked out in the original game's simulator: the wall, and a building, that this many survivors leave.
    [Theory]
    [InlineData(10, 1, 10)]
    [InlineData(10, 3, 9)]
    [InlineData(10, 8, 8)]
    [InlineData(10, 20, 6)]
    [InlineData(10, 30, 4)]
    [InlineData(10, 45, 0)]
    [InlineData(20, 8, 19)]
    [InlineData(20, 100, 11)]
    [InlineData(5, 15, 0)]
    public void Surviving_rams_take_levels_off_the_wall(int wall, int rams, int left)
    {
        Level(_target, BuildingIds.Wall, wall);
        _target.Units = Army.Of((UnitIds.Spearman, 10));

        var (movement, report) = Attack(Army.Of((UnitIds.Axeman, 40000), (UnitIds.Ram, rams)));

        Assert.True(report.AttackerWon);
        Assert.Equal(left, _target.LevelOf(BuildingIds.Wall));
        Assert.Equal(left == wall ? null : wall, report.WallBefore);
        Assert.Equal(left == wall ? null : left, report.WallAfter);
        Assert.Equal(rams, movement.Units[UnitIds.Ram - 1]);
    }

    [Fact]
    public void A_beaten_army_leaves_the_wall_and_the_building_alone()
    {
        Level(_target, BuildingIds.Wall, 10);
        _target.Units = Army.Of((UnitIds.Spearman, 3000));

        var (movement, report) = Attack(Army.Of((UnitIds.Axeman, 50), (UnitIds.Ram, 100), (UnitIds.Catapult, 100)), BuildingIds.Smithy);

        Assert.False(report.AttackerWon);
        Assert.Equal(10, _target.LevelOf(BuildingIds.Wall));
        Assert.Null(report.WallAfter);
        Assert.Null(report.TargetBuildingId);
        Assert.Equal(Army.None(), movement.Units);
    }

    [Theory]
    [InlineData(10, 20, 7)]
    [InlineData(10, 68, 1)]
    [InlineData(10, 2000, 1)] // never below level 1
    [InlineData(3, 2, 2)]
    public void Surviving_catapults_take_levels_off_the_building_they_aimed_at(int level, int catapults, int left)
    {
        Level(_target, BuildingIds.Smithy, level);
        _target.Units = Army.Of((UnitIds.Spearman, 10));

        var (_, report) = Attack(Army.Of((UnitIds.Axeman, 40000), (UnitIds.Catapult, catapults)), BuildingIds.Smithy);

        Assert.Equal(left, _target.LevelOf(BuildingIds.Smithy));
        Assert.Equal(BuildingIds.Smithy, report.TargetBuildingId);
        Assert.Equal(left == level ? null : level, report.TargetBefore);
        Assert.Equal(left == level ? null : left, report.TargetAfter);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(BuildingIds.Main)]
    [InlineData(BuildingIds.Workshop)]
    [InlineData(BuildingIds.HiddenStore)]
    [InlineData(99)]
    public void Catapults_need_a_building_that_can_be_shot(int? aim)
    {
        var army = Army.Of((UnitIds.Axeman, 10), (UnitIds.Catapult, 5));
        _home.Units = army.ToArray();

        var (movement, error) = _home.Attack(_target, army, Now, 1, aim);

        Assert.Null(movement);
        Assert.Equal(AttackError.InvalidTarget, error);
    }

    [Fact]
    public void The_target_only_counts_when_catapults_go()
    {
        var (movement, _) = Attack(Army.Of((UnitIds.Axeman, 10), (UnitIds.Ram, 5)), BuildingIds.Smithy);

        Assert.Null(movement.TargetBuildingId);
    }

    [Fact]
    public void Siege_units_alone_fall_to_the_defenders_and_bring_nothing_down()
    {
        Level(_target, BuildingIds.Wall, 10);
        _target.Units = Army.Of((UnitIds.Spearman, 1));

        var (movement, report) = Attack(Army.Of((UnitIds.Ram, 50), (UnitIds.Catapult, 50)), BuildingIds.Smithy);

        Assert.False(report.AttackerWon);
        Assert.Equal(10, _target.LevelOf(BuildingIds.Wall));
        Assert.Equal(Army.None(), movement.Units);
    }

    [Fact]
    public void A_beaten_army_learns_nothing_but_its_own_losses()
    {
        _target.Units = Army.Of((UnitIds.Spearman, 1000));

        var (movement, report) = Attack(Army.Of((UnitIds.Axeman, 100)));

        Assert.False(report.AttackerWon);
        Assert.False(report.AttackerSawDefenders);
        Assert.Equal(Army.None(), movement.Units);
        Assert.Equal((0, 0, 0), (report.Wood, report.Clay, report.Iron));
    }

    [Theory]
    [InlineData(0, true, true, true)]   // all survive
    [InlineData(1, true, true, true)]   // 9 of 10
    [InlineData(3, true, true, false)]  // 7 of 10: lose 3 to 3 spies (10 * (4/10)^1.5 = 2.53)
    [InlineData(5, true, false, false)] // 5 of 10: 10 * (6/10)^1.5 = 4.65
    [InlineData(7, false, false, false)] // 2 of 10: 10 * (8/10)^1.5 = 7.16 -> 3 left
    public void Spies_see_more_the_more_of_them_survive(int defenders, bool resources, bool buildings, bool outside)
    {
        _target.Units = Army.Of((UnitIds.Spy, defenders));

        var (_, report) = Attack(Army.Of((UnitIds.Spy, 10)));

        Assert.Equal(resources, report.SeenWood is not null);
        Assert.Equal(buildings, report.SeenBuildings is not null);
        Assert.Equal(outside, report.SeenOutsideUnits is not null);
        Assert.Equal(defenders > 0, report.DefenderInformed);
    }

    [Fact]
    public void Spies_report_even_when_the_army_is_destroyed()
    {
        _target.Units = Army.Of((UnitIds.Spearman, 1000));

        var (movement, report) = Attack(Army.Of((UnitIds.Spy, 10), (UnitIds.Axeman, 1)));

        Assert.False(report.AttackerWon);
        Assert.True(report.AttackerSawDefenders);
        Assert.NotNull(report.SeenOutsideUnits);
        Assert.Equal(Army.Of((UnitIds.Spy, 10)), movement.Units);
    }

    [Fact]
    public void Own_villages_cannot_be_attacked()
    {
        var other = Village.Found(World.DefaultId, _home.OwnerId!.Value, "İkinci", 5, 5, Now);
        _home.Units = Army.Of((UnitIds.Axeman, 1));

        Assert.Equal(AttackError.OwnVillage, _home.Attack(other, _home.Units, Now, 1).Error);
        Assert.Equal(AttackError.OwnVillage, _home.Attack(_home, _home.Units, Now, 1).Error);
    }

    [Fact]
    public void Impossible_armies_are_refused()
    {
        _home.Units = Army.Of((UnitIds.Axeman, 1));

        Assert.Equal(AttackError.InvalidCount, _home.Attack(_target, Army.Of((UnitIds.Axeman, -1)), Now, 1).Error);
        Assert.Equal(AttackError.NoUnits, _home.Attack(_target, Army.None(), Now, 1).Error);
        Assert.Equal(AttackError.NotEnoughUnits, _home.Attack(_target, Army.Of((UnitIds.Axeman, 2)), Now, 1).Error);
        Assert.Equal(Army.Of((UnitIds.Axeman, 1)), _home.Units);
    }

    [Fact]
    public void A_recalled_army_walks_back_as_long_as_it_has_walked()
    {
        _home.Units = Army.Of((UnitIds.Missionary, 1));
        var movement = _home.Attack(_target, _home.Units, Now, 1).Movement!;

        Assert.Equal(RecallError.TooLate, _home.Recall(movement, Now.AddSeconds(601)));
        Assert.Null(_home.Recall(movement, Now.AddSeconds(600)));
        Assert.Equal(Now.AddSeconds(1200), movement.DueAt);
        Assert.Equal(RecallError.NotFound, _home.Recall(movement, Now.AddSeconds(601)));
    }

    private static readonly int[] Escort = Army.Of((UnitIds.Axeman, 50), (UnitIds.Missionary, 2));

    [Fact]
    public void A_surviving_missionary_lowers_the_loyalty_once_per_attack()
    {
        var (movement, report) = Attack(Escort);

        Assert.Equal((100, 75, false), (report.LoyaltyBefore, report.LoyaltyAfter, report.Conquered));
        Assert.Equal(75, _target.LoyaltyAt(report.At, 1));
        Assert.Equal(2, movement.Units[UnitIds.Missionary - 1]);
    }

    [Fact]
    public void At_zero_loyalty_the_village_changes_hands_and_one_missionary_stays()
    {
        _loyaltyDrop = 100;
        var loser = _target.OwnerId;

        var (movement, report) = Attack(Escort);

        Assert.True(report.Conquered);
        Assert.Equal(_home.OwnerId, _target.OwnerId);
        Assert.Equal(loser, report.DefenderId);
        Assert.Equal(20, _target.Loyalty);
        Assert.Equal(Army.None(), _target.Units);
        Assert.Equal(1, movement.Units[UnitIds.Missionary - 1]);
    }

    [Fact]
    public void A_last_village_keeps_its_loyalty()
    {
        _conquerable = false;
        _loyaltyDrop = 100;
        var owner = _target.OwnerId;

        var (_, report) = Attack(Escort);

        Assert.Null(report.LoyaltyBefore);
        Assert.Equal((owner, 100), (_target.OwnerId, _target.Loyalty));
    }

    [Fact]
    public void A_beaten_army_leaves_the_loyalty_alone()
    {
        _target.Units = Army.Of((UnitIds.Spearman, 1000));

        var (_, report) = Attack(Army.Of((UnitIds.Axeman, 1), (UnitIds.Missionary, 1)));

        Assert.Null(report.LoyaltyBefore);
        Assert.Equal(100, _target.Loyalty);
    }

    [Fact]
    public void Loyalty_returns_by_one_an_hour_up_to_a_hundred_without_losing_part_hours()
    {
        _target.Sway(60, _home.OwnerId!.Value, Now, 1);

        Assert.Equal(40, _target.LoyaltyAt(Now.AddMinutes(59), 1));
        // Settling in between must not restart the hour.
        _target.Settle([], Now.AddMinutes(59), 1);
        Assert.Equal(41, _target.LoyaltyAt(Now.AddMinutes(60), 1));
        Assert.Equal(42, _target.LoyaltyAt(Now.AddHours(1), 2));
        Assert.Equal(100, _target.LoyaltyAt(Now.AddDays(30), 1));

        // A second missionary half way into an hour leaves that half standing.
        _target.Sway(10, _home.OwnerId!.Value, Now.AddMinutes(90), 1);
        Assert.Equal(31, _target.LoyaltyAt(Now.AddMinutes(90), 1));
        Assert.Equal(32, _target.LoyaltyAt(Now.AddMinutes(120), 1));
    }
}

public class TrainingTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddYears(56);

    private readonly Village _village = Village.Found(World.DefaultId, Guid.NewGuid(), "Deneme köyü", 1, 2, Now);
    private readonly List<TrainingOrder> _queue = [];

    public TrainingTests() => Level(BuildingIds.Barracks, 1);

    private void Level(int building, int level) =>
        _village.Buildings.Single(b => b.BuildingId == building).Level = level;

    private TrainingOrder Train(int count)
    {
        var (order, error) = _village.Train(UnitIds.Spearman, count, _queue, [], Now, 1);
        Assert.Null(error);
        order!.Id = _queue.Count + 1;
        _queue.Add(order);
        return order;
    }

    private TrainError? Refusal(int unit, int count) => _village.Train(unit, count, _queue, [], Now, 1).Error;

    [Fact]
    public void Units_are_ready_one_at_a_time_and_batches_wait_for_each_other()
    {
        var first = Train(2); // 45 s at 95% is 43 s each
        var second = Train(1);

        Assert.Equal((600, 660, 720), (_village.Wood, _village.Clay, _village.Iron));
        Assert.Equal((Now.AddSeconds(43), Now.AddSeconds(129)), (first.DueAt, second.DueAt));

        Assert.False(_village.CompleteUnit(first));
        Assert.Equal(Now.AddSeconds(86), first.DueAt);
        Assert.True(_village.CompleteUnit(first));
        Assert.Equal(Army.Of((UnitIds.Spearman, 2)), _village.Units);
    }

    [Fact]
    public void Cancelling_refunds_only_the_untrained_units_and_moves_the_queue_up()
    {
        var first = Train(2);
        var second = Train(1);
        _village.CompleteUnit(first);
        var before = _village.Wood;

        Assert.Null(_village.CancelTraining(first.Id, _queue, Now.AddSeconds(50)));

        Assert.Equal(before + 50 * 0.75, _village.Wood);
        Assert.Equal(Now.AddSeconds(93), second.DueAt);
    }

    [Fact]
    public void Training_needs_the_buildings_the_resources_and_room_on_the_farm()
    {
        Assert.Equal(TrainError.InvalidCount, Refusal(UnitIds.Spearman, -5));
        Assert.Equal(TrainError.InvalidUnit, Refusal(UnitIds.Count + 1, 1));
        Assert.Equal(TrainError.MissingRequirement, Refusal(UnitIds.Ram, 1));
        Assert.Equal(TrainError.MissingRequirement, Refusal(UnitIds.Swordsman, 1));
        Assert.Equal(TrainError.NotEnoughResources, Refusal(UnitIds.Spearman, 16));

        _village.Units = Army.Of((UnitIds.Spearman, 199));
        Assert.Equal(TrainError.NotEnoughPopulation, Refusal(UnitIds.Spearman, 2));
        Assert.Null(Refusal(UnitIds.Spearman, 1));
    }

    [Fact]
    public void A_unit_is_researched_in_the_smithy_before_it_can_be_trained()
    {
        Level(BuildingIds.Smithy, 2);
        (_village.Wood, _village.Clay, _village.Iron) = (1000, 1000, 1000);
        Assert.Equal(TrainError.NotResearched, Refusal(UnitIds.Axeman, 1));

        var (order, error) = _village.StartResearch(UnitIds.Axeman, [], Now, 1);

        Assert.Null(error);
        Assert.Equal((300, 160, 180), (_village.Wood, _village.Clay, _village.Iron));
        Assert.Equal(Now.AddSeconds(498), order!.DueAt); // 600 s at 83%
        Assert.Equal(
            ResearchError.ResearchBusy, _village.StartResearch(UnitIds.Axeman, [order], Now, 1).Error);

        _village.CompleteResearch(order);

        Assert.Null(Refusal(UnitIds.Axeman, 1));
        Assert.Equal(ResearchError.AlreadyResearched, _village.StartResearch(UnitIds.Axeman, [], Now, 1).Error);
    }

    [Fact]
    public void Research_needs_the_buildings_and_spearmen_and_swordsmen_need_none()
    {
        Assert.Equal(ResearchError.MissingRequirement, _village.StartResearch(UnitIds.Axeman, [], Now, 1).Error);
        Assert.Equal(ResearchError.InvalidUnit, _village.StartResearch(UnitIds.Spearman, [], Now, 1).Error);
        Assert.True(_village.HasResearched(UnitIds.Swordsman));
    }

    [Fact]
    public void A_village_may_own_three_missionaries()
    {
        Level(BuildingIds.Palace, 1);
        Level(BuildingIds.Main, 20);
        Level(10, 20);
        Level(12, 10);
        _village.Units = Army.Of((UnitIds.Missionary, 2));

        Assert.Equal(TrainError.MissionaryLimit, Refusal(UnitIds.Missionary, 2));
    }
}
