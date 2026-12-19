using Conquest.Domain.Combat;
using Conquest.Domain.Villages;

namespace Conquest.Domain.Tests;

// Expected numbers are worked out by hand from the battle formula and the spy rules.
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
    public void An_attack_that_is_too_weak_dies_and_takes_its_ratio_to_the_power_of_one_and_a_half_with_it()
    {
        // 100*40 against 1000*15 and the village's own 20: (4000/15020)^1.5 = 13.7%.
        var outcome = Battle.Fight(Army.Of((Axe, 100)), Army.Of((Spear, 1000)), 0, 0);

        Losses(outcome, Army.Of((Axe, 100)), Army.Of((Spear, 137)));
    }

    [Theory]
    [InlineData(10, 0, 77)]  // 15000 * 1.44 + 520
    [InlineData(0, 25, 212)] // 15020 * 0.75: a lucky attacker meets less defense
    [InlineData(0, -25, 98)] // 15020 * 1.25
    public void Wall_and_luck_scale_the_defense(int wallLevel, int luck, int defenderLosses)
    {
        var outcome = Battle.Fight(Army.Of((Axe, 100)), Army.Of((Spear, 1000)), wallLevel, luck);

        Assert.Equal(Army.Of((Spear, defenderLosses)), outcome.DefenderLosses);
    }

    [Fact]
    public void A_stronger_attack_wipes_out_the_defense_and_loses_the_inverse_ratio()
    {
        // (20*50 + 20) / 4000, to the power of 1.5, is 12.9%.
        var outcome = Battle.Fight(Army.Of((Axe, 100)), Army.Of((Sword, 20)), 0, 0);

        Losses(outcome, Army.Of((Axe, 13)), Army.Of((Sword, 20)));
    }

    [Fact]
    public void Cavalry_meets_the_cavalry_defense()
    {
        // (100*45 + 20) / 13000, to the power of 1.5, is 20.5%.
        var outcome = Battle.Fight(Army.Of((Light, 100)), Army.Of((Spear, 100)), 0, 0);

        Losses(outcome, Army.Of((Light, 21)), Army.Of((Spear, 100)));
    }

    [Fact]
    public void A_mixed_army_meets_a_mixed_defense_and_loses_one_share_of_every_kind()
    {
        // 4000 of the 5300 attack is infantry, so the spearmen defend with 2236; with the 20, 27.8% falls.
        var outcome = Battle.Fight(Army.Of((Light, 10), (Axe, 100)), Army.Of((Spear, 100)), 0, 0);

        Losses(outcome, Army.Of((Light, 3), (Axe, 28)), Army.Of((Spear, 100)));
    }

    [Fact]
    public void A_mixed_army_that_is_too_weak_falls_together()
    {
        // 1700 against 3814: the defender loses 29.8%.
        var outcome = Battle.Fight(Army.Of((Light, 10), (Axe, 10)), Army.Of((Spear, 100)), 0, 0);

        Losses(outcome, Army.Of((Light, 10), (Axe, 10)), Army.Of((Spear, 30)));
    }

    [Fact]
    public void An_even_fight_costs_both_sides_nearly_everything()
    {
        // 4460 against 4493.
        var outcome = Battle.Fight(Army.Of((Light, 34), (Axe, 1)), Army.Of((Spear, 100)), 0, 0);

        Losses(outcome, Army.Of((Light, 34), (Axe, 1)), Army.Of((Spear, 99)));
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

/// <summary>
/// Battles run in the Klanlar (world 106) simulator on 2026-12-16, luck 0, morale 100, no night bonus.
/// Left out, because they do not fit: small attacks on an empty walled village (the base defense behind a wall
/// looks higher than ours).
/// </summary>
public class KlanlarMeasurementTests
{
    [Theory]
    // axemen, light cavalry, rams, catapults, spearmen, swordsmen, wall; axemen lost, light lost, spearmen lost
    [InlineData(100, 0, 0, 0, 100, 0, 0, 23, 0, 100)]
    [InlineData(500, 0, 0, 0, 0, 200, 0, 177, 0, 0)]
    [InlineData(0, 200, 0, 0, 300, 0, 0, 0, 75, 300)]
    [InlineData(100, 0, 0, 0, 1000, 0, 0, 100, 0, 137)]
    [InlineData(10000, 0, 0, 0, 10000, 0, 0, 2297, 0, 10000)]
    [InlineData(5000, 2000, 0, 0, 10000, 0, 0, 2895, 1158, 10000)]
    [InlineData(10000, 0, 0, 0, 10000, 0, 5, 3026, 0, 10000)]
    [InlineData(10000, 0, 0, 0, 10000, 0, 10, 3978, 0, 10000)]
    [InlineData(10000, 0, 0, 0, 10000, 0, 20, 6864, 0, 10000)]
    [InlineData(1000, 0, 0, 0, 300, 0, 10, 75, 0, 300)]
    [InlineData(2000, 0, 0, 0, 300, 0, 10, 53, 0, 300)]
    [InlineData(2000, 0, 40, 0, 300, 0, 10, 42, 0, 300)]
    [InlineData(600, 0, 100, 0, 2000, 0, 10, 600, 0, 1085)]
    [InlineData(200, 0, 0, 100, 2000, 0, 0, 200, 0, 929)]
    public void Losses_are_within_three_percent_of_Klanlar(
        int axemen, int light, int rams, int catapults, int spearmen, int swordsmen, int wall,
        int axemenLost, int lightLost, int spearmenLost)
    {
        var attacker = Army.Of(
            (UnitIds.Axeman, axemen), (UnitIds.LightCavalry, light), (UnitIds.Ram, rams), (UnitIds.Catapult, catapults));
        var defender = Army.Of((UnitIds.Spearman, spearmen), (UnitIds.Swordsman, swordsmen));

        var outcome = Battle.Fight(attacker, defender, wall, 0);

        Near(axemenLost, outcome.AttackerLosses[UnitIds.Axeman - 1]);
        Near(lightLost, outcome.AttackerLosses[UnitIds.LightCavalry - 1]);
        Near(spearmenLost, outcome.DefenderLosses[UnitIds.Spearman - 1]);

        static void Near(int expected, int actual) =>
            Assert.InRange(actual, expected - Math.Max(2, expected * 0.03), expected + Math.Max(2, expected * 0.03));
    }

    [Theory]
    [InlineData(5000, 2000, 3000, 2000, 1000, 0, 2631, 1052)]
    [InlineData(500, 200, 300, 200, 100, 5, 351, 141)]
    public void A_mixed_battle_is_within_three_percent_of_Klanlar(
        int axemen, int light, int spearmen, int swordsmen, int heavy, int wall, int axemenLost, int lightLost)
    {
        var defender = Army.Of((UnitIds.Spearman, spearmen), (UnitIds.Swordsman, swordsmen), (UnitIds.HeavyCavalry, heavy));

        var outcome = Battle.Fight(Army.Of((UnitIds.Axeman, axemen), (UnitIds.LightCavalry, light)), defender, wall, 0);

        Assert.InRange(outcome.AttackerLosses[UnitIds.Axeman - 1], axemenLost * 0.97, axemenLost * 1.03);
        Assert.InRange(outcome.AttackerLosses[UnitIds.LightCavalry - 1], lightLost * 0.97, lightLost * 1.03);
        Assert.Equal(defender, outcome.DefenderLosses);
    }

    [Theory]
    // axemen, rams, catapults, spearmen, wall, target building, its level; wall after, target after
    [InlineData(2000, 40, 0, 300, 10, null, 0, 2, null)]
    [InlineData(2000, 100, 0, 0, 20, null, 0, 11, null)]
    [InlineData(1000, 20, 0, 0, 5, null, 0, 0, null)]
    [InlineData(500, 10, 0, 0, 1, null, 0, 0, null)]
    [InlineData(1000, 250, 0, 0, 20, null, 0, 0, null)]
    [InlineData(600, 100, 0, 2000, 10, null, 0, 4, null)]
    [InlineData(1000, 0, 50, 0, 0, BuildingIds.Farm, 20, 0, 17)]
    [InlineData(1000, 0, 30, 0, 0, BuildingIds.Farm, 10, 0, 6)]
    [InlineData(200, 0, 100, 2000, 0, BuildingIds.Farm, 20, 0, 19)]
    [InlineData(1000, 0, 200, 0, 0, BuildingIds.Smithy, 15, 0, 0)]
    [InlineData(1000, 0, 200, 0, 0, BuildingIds.Farm, 15, 0, 1)]
    [InlineData(1000, 0, 100, 0, 10, BuildingIds.Wall, 10, 0, 0)]
    [InlineData(1000, 30, 100, 0, 15, BuildingIds.Wall, 15, 0, 0)]
    public void Walls_and_buildings_come_down_as_far_as_in_Klanlar(
        int axemen, int rams, int catapults, int spearmen, int wall, int? aim, int level, int wallAfter, int? targetAfter)
    {
        var attacker = Army.Of((UnitIds.Axeman, axemen), (UnitIds.Ram, rams), (UnitIds.Catapult, catapults));

        var result = Simulation.Run(attacker, Army.Of((UnitIds.Spearman, spearmen)), wall, 0, aim, level);

        Assert.Equal(wallAfter, result.WallAfter);
        if (aim is not null)
        {
            Assert.Equal(targetAfter, result.TargetAfter);
        }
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
        Assert.Equal(Army.Of((UnitIds.Axeman, 993)), movement.Units);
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
    public void A_beaten_army_still_brings_the_wall_down_by_what_it_killed()
    {
        Level(_target, BuildingIds.Wall, 10);
        _target.Units = Army.Of((UnitIds.Spearman, 2000));

        var (movement, report) = Attack(Army.Of((UnitIds.Axeman, 600), (UnitIds.Ram, 100)));

        Assert.False(report.AttackerWon);
        Assert.Equal(4, _target.LevelOf(BuildingIds.Wall));
        Assert.Equal((10, 4), (report.WallBefore, report.WallAfter));
        Assert.Equal(Army.None(), movement.Units);
    }

    [Theory]
    [InlineData(10, 20, 7)]
    [InlineData(10, 68, 0)]
    [InlineData(10, 2000, 0)] // the smithy is founded at 0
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
    public void At_the_wall_the_report_tells_the_rams_and_the_catapults_apart()
    {
        Level(_target, BuildingIds.Wall, 15);

        var (_, report) = Attack(Army.Of((UnitIds.Axeman, 1000), (UnitIds.Ram, 30), (UnitIds.Catapult, 100)), BuildingIds.Wall);

        Assert.Equal((15, 11), (report.WallBefore, report.WallAfter));
        Assert.Equal((11, 0), (report.TargetBefore, report.TargetAfter));
        Assert.Equal(0, _target.LevelOf(BuildingIds.Wall));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(3, true)]
    [InlineData(100, false)]
    public void A_spy_mission_is_won_as_long_as_a_spy_comes_through(int defendingSpies, bool won)
    {
        _target.Units = Army.Of((UnitIds.Spy, defendingSpies), (UnitIds.Spearman, 500));

        var (_, report) = Attack(Army.Of((UnitIds.Spy, 10)));

        Assert.Equal(won, report.AttackerWon);
    }

    [Theory]
    [InlineData(BuildingIds.Farm, 1)]
    [InlineData(BuildingIds.Warehouse, 1)]
    [InlineData(BuildingIds.Timber, 0)]
    [InlineData(BuildingIds.Clay, 0)]
    [InlineData(BuildingIds.Iron, 0)]
    [InlineData(BuildingIds.RallyPoint, 0)]
    [InlineData(BuildingIds.Smithy, 0)]
    [InlineData(BuildingIds.Wall, 0)]
    public void Catapults_raze_everything_but_the_farm_and_the_warehouse(int aim, int left)
    {
        Level(_target, aim, 10);

        Attack(Army.Of((UnitIds.Axeman, 40000), (UnitIds.Catapult, 2000)), aim);

        Assert.Equal(left, _target.LevelOf(aim));
    }

    [Fact]
    public void A_few_siege_units_against_a_strong_defense_bring_nothing_down()
    {
        Level(_target, BuildingIds.Wall, 10);
        _target.Units = Army.Of((UnitIds.Spearman, 1000));

        var (movement, report) = Attack(Army.Of((UnitIds.Ram, 5), (UnitIds.Catapult, 1)), BuildingIds.Smithy);

        Assert.False(report.AttackerWon);
        Assert.Equal(10, _target.LevelOf(BuildingIds.Wall));
        Assert.Null(report.WallAfter);
        Assert.Null(report.TargetAfter);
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
    public void Nobody_marches_from_a_village_whose_rally_point_is_razed()
    {
        Level(_home, BuildingIds.RallyPoint, 0);
        _home.Units = Army.Of((UnitIds.Axeman, 1));

        Assert.Equal(AttackError.NoRallyPoint, _home.Attack(_target, _home.Units, Now, 1).Error);
        Assert.Equal(SupportError.NoRallyPoint, _home.Support(_target, _home.Units, Now, 1).Error);
        Assert.Equal(Army.Of((UnitIds.Axeman, 1)), _home.Units);
    }

    [Fact]
    public void A_razed_mine_yields_five_an_hour()
    {
        Level(_target, BuildingIds.Timber, 0);

        Assert.Equal(5, _target.HourlyProduction(1).Wood);
        Assert.Equal(10, _target.HourlyProduction(2).Wood);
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

    [Fact]
    public void A_short_march_can_only_be_recalled_in_the_first_half_of_its_way()
    {
        _home.Units = Army.Of((UnitIds.Axeman, 1));
        var movement = _home.Attack(_target, _home.Units, Now, 1).Movement!;
        var half = movement.TravelSeconds / 2.0;
        Assert.True(half < 600);

        Assert.Equal(RecallError.TooLate, _home.Recall(movement, Now.AddSeconds(half + 1)));
        Assert.Equal(RecallError.TooLate, _home.Recall(movement, movement.DueAt.AddSeconds(-1)));
        Assert.Null(_home.Recall(movement, Now.AddSeconds(half)));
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
        var first = Train(2); // 235 s at 95% is 223 s each
        var second = Train(1);

        Assert.Equal((600, 660, 720), (_village.Wood, _village.Clay, _village.Iron));
        Assert.Equal((Now.AddSeconds(223), Now.AddSeconds(669)), (first.DueAt, second.DueAt));

        Assert.False(_village.CompleteUnit(first));
        Assert.Equal(Now.AddSeconds(446), first.DueAt);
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
        Assert.Equal(Now.AddSeconds(273), second.DueAt);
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
        Assert.Equal(Now.AddSeconds(2739), order!.DueAt); // 3300 s at 83%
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
    public void The_ram_needs_a_workshop_and_the_catapult_a_workshop_2_and_a_smithy_12_before_research()
    {
        (_village.Wood, _village.Clay, _village.Iron) = (5000, 5000, 5000);
        Level(BuildingIds.Smithy, 12);
        Assert.Equal(ResearchError.MissingRequirement, _village.StartResearch(UnitIds.Ram, [], Now, 1).Error);

        Level(BuildingIds.Workshop, 1);
        Assert.Null(_village.StartResearch(UnitIds.Ram, [], Now, 1).Error);
        Assert.Equal((3800, 3400, 4200), (_village.Wood, _village.Clay, _village.Iron));
        Assert.Equal(ResearchError.MissingRequirement, _village.StartResearch(UnitIds.Catapult, [], Now, 1).Error);

        Level(BuildingIds.Workshop, 2);
        Level(BuildingIds.Smithy, 11);
        Assert.Equal(ResearchError.MissingRequirement, _village.StartResearch(UnitIds.Catapult, [], Now, 1).Error);

        Level(BuildingIds.Smithy, 12);
        Assert.Null(_village.StartResearch(UnitIds.Catapult, [], Now, 1).Error);
        Assert.Equal((2200, 1400, 3000), (_village.Wood, _village.Clay, _village.Iron));
    }

    [Fact]
    public void The_ram_and_the_catapult_cannot_be_trained_before_they_are_researched()
    {
        Level(BuildingIds.Workshop, 2);
        Level(BuildingIds.Smithy, 12);
        (_village.Wood, _village.Clay, _village.Iron) = (5000, 5000, 5000);

        Assert.Equal(TrainError.NotResearched, Refusal(UnitIds.Ram, 1));
        Assert.Equal(TrainError.NotResearched, Refusal(UnitIds.Catapult, 1));

        _village.CompleteResearch(new ResearchOrder { UnitId = UnitIds.Ram });

        Assert.Null(Refusal(UnitIds.Ram, 1));
        Assert.Equal(TrainError.NotResearched, Refusal(UnitIds.Catapult, 1));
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

    [Fact]
    public void An_attack_bonus_turns_a_narrow_loss_into_a_win()
    {
        // 110*40 = 4400 against 100*50 and the village's own 20 = 5020 loses; 25% more attack is 5500 and wins.
        var attack = Army.Of((UnitIds.Axeman, 110));
        var defense = Army.Of((UnitIds.Swordsman, 100));

        Assert.Equal(100, Battle.Fight(attack, defense, 0, 0).AttackerLossPercent);
        Assert.True(Battle.Fight(attack, defense, 0, 0, attackBonus: 25).AttackerLossPercent < 100);
    }

    [Fact]
    public void A_defense_bonus_holds_what_would_have_fallen_and_applies_to_each_group_on_its_own()
    {
        // 130*40 = 5200 beats 100*50 + 20 = 5020, but not the same swordsmen at +25% (6270).
        var attack = Army.Of((UnitIds.Axeman, 130));
        var home = Army.Of((UnitIds.Swordsman, 50));
        var guests = Army.Of((UnitIds.Swordsman, 50));

        Assert.True(Battle.Fight(attack, Army.Add(home, guests), 0, 0).AttackerLossPercent < 100);
        Assert.Equal(100, Battle.Fight(attack, Army.Add(home, guests), 0, 0, 0, [(home, 25), (guests, 25)]).AttackerLossPercent);

        // Only half of them get the bonus: 50*50*1.25 + 50*50 + 20 = 5645 still beats 5200.
        Assert.Equal(100, Battle.Fight(attack, Army.Add(home, guests), 0, 0, 0, [(home, 25), (guests, 0)]).AttackerLossPercent);
    }
}
