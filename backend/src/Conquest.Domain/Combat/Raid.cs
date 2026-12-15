using Conquest.Domain.Villages;

namespace Conquest.Domain.Combat;

/// <summary>What happened in one attack, kept as it was at that moment.</summary>
public sealed class BattleReport
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }

    public Guid? AttackerId { get; set; }

    /// <summary>Null for a bandit village.</summary>
    public Guid? DefenderId { get; set; }

    public required string AttackerVillage { get; set; }
    public int AttackerX { get; set; }
    public int AttackerY { get; set; }
    public required string DefenderVillage { get; set; }
    public int DefenderX { get; set; }
    public int DefenderY { get; set; }

    public int Luck { get; set; }
    public bool AttackerWon { get; set; }

    // Set when a missionary got through; loyalty before and after.
    public int? LoyaltyBefore { get; set; }
    public int? LoyaltyAfter { get; set; }
    public bool Conquered { get; set; }

    // Each side reads and deletes its own copy.
    public bool AttackerRead { get; set; }
    public bool AttackerDeleted { get; set; }
    public bool DefenderRead { get; set; }
    public bool DefenderDeleted { get; set; }

    /// <summary>False after a spy mission in which nobody was caught.</summary>
    public bool DefenderInformed { get; set; }

    public int[] AttackerUnits { get; set; } = Army.None();
    public int[] AttackerLosses { get; set; } = Army.None();
    public int[] DefenderUnits { get; set; } = Army.None();
    public int[] DefenderLosses { get; set; } = Army.None();

    public double Wood { get; set; }
    public double Clay { get; set; }
    public double Iron { get; set; }

    // Set when surviving rams brought the wall down: the level before and after.
    public int? WallBefore { get; set; }
    public int? WallAfter { get; set; }

    // Set when surviving catapults hit a building: which one, and its level before and after.
    public int? TargetBuildingId { get; set; }
    public int? TargetBefore { get; set; }
    public int? TargetAfter { get; set; }

    // What the surviving spies saw; null when too few of them came through.
    public double? SeenWood { get; set; }
    public double? SeenClay { get; set; }
    public double? SeenIron { get; set; }

    /// <summary>Level per building, building 1 first.</summary>
    public int[]? SeenBuildings { get; set; }

    public int[]? SeenOutsideUnits { get; set; }

    /// <summary>The attacker only learns the defenders if somebody lives to tell.</summary>
    public bool AttackerSawDefenders => AttackerUnits.Zip(AttackerLosses).Any(u => u.First > u.Second);
}

public static class Raid
{
    public const int MinLoyaltyDrop = 20;
    public const int MaxLoyaltyDrop = 30;

    /// <summary>
    /// Fights the battle of an arriving army: the target loses units and loot, and the movement becomes
    /// the survivors' way home. With no survivors the movement is left empty for the caller to remove.
    /// The target has to be settled up to the arrival.
    /// </summary>
    /// <param name="loyaltyDrop">What a surviving missionary takes off, once per attack.</param>
    /// <param name="conquerable">False for a player's last village, which cannot be taken.</param>
    public static BattleReport Resolve(
        ArmyMovement movement, Village source, Village target, int[] targetOutside, int luck,
        int loyaltyDrop, bool conquerable, double speed)
    {
        var sent = movement.Units;
        var defenders = target.Units;
        var wall = GameRules.WallDefense(target.LevelOf(BuildingIds.Wall));
        var outcome = Battle.Fight(sent, defenders, wall, luck);
        var survivors = Army.Subtract(sent, outcome.AttackerLosses);
        var loot = Loot.Split(Loot.Exposed(target), Loot.Capacity(sent, outcome));

        target.Units = Army.Subtract(defenders, outcome.DefenderLosses);
        target.Wood -= loot.Wood;
        target.Clay -= loot.Clay;
        target.Iron -= loot.Iron;

        var spy = UnitIds.Spy - 1;
        var scoutOnly = sent.Where((count, i) => i != spy && count > 0).Any() is false;
        var survivingSpies = survivors[spy];
        bool SpiesSurvived(int percent) => survivingSpies > 0 && survivingSpies * 100L >= (long)sent[spy] * percent;

        var report = new BattleReport
        {
            At = movement.DueAt,
            AttackerId = source.OwnerId,
            DefenderId = target.OwnerId,
            AttackerVillage = source.Name,
            AttackerX = source.X,
            AttackerY = source.Y,
            DefenderVillage = target.Name,
            DefenderX = target.X,
            DefenderY = target.Y,
            Luck = luck,
            AttackerWon = outcome.AttackerLossPercent < 100 && survivors.Any(count => count > 0),
            DefenderInformed = !scoutOnly || outcome.AttackerLosses[spy] > 0,
            AttackerUnits = sent.ToArray(),
            AttackerLosses = outcome.AttackerLosses,
            DefenderUnits = defenders.ToArray(),
            DefenderLosses = outcome.DefenderLosses,
            Wood = loot.Wood,
            Clay = loot.Clay,
            Iron = loot.Iron,
        };

        if (SpiesSurvived(50))
        {
            var seen = Loot.Exposed(target);
            (report.SeenWood, report.SeenClay, report.SeenIron) = (seen.Wood, seen.Clay, seen.Iron);
        }

        if (SpiesSurvived(70))
        {
            report.SeenBuildings = Enumerable.Range(1, GameRules.Buildings.Max(b => b.BID))
                .Select(target.LevelOf).ToArray();
        }

        if (SpiesSurvived(90))
        {
            report.SeenOutsideUnits = targetOutside.ToArray();
        }

        if (report.AttackerWon)
        {
            Demolish(report, movement, target, survivors);
        }

        // A missionary who lives means the defenders are gone or there were none.
        var missionary = UnitIds.Missionary - 1;
        if (conquerable && report.AttackerWon && survivors[missionary] > 0 && source.OwnerId is { } attacker)
        {
            report.LoyaltyBefore = target.LoyaltyAt(movement.DueAt, speed);
            report.Conquered = target.Sway(loyaltyDrop, attacker, movement.DueAt, speed);
            report.LoyaltyAfter = target.Loyalty;

            // Taking a village uses up one missionary.
            if (report.Conquered)
            {
                survivors[missionary]--;
            }
        }

        movement.Units = survivors;
        (movement.Wood, movement.Clay, movement.Iron) = (loot.Wood, loot.Clay, loot.Iron);
        movement.Returning = true;
        movement.DueAt = movement.DueAt.AddSeconds(movement.TravelSeconds);

        return report;
    }

    /// <summary>
    /// What the siege units that lived through a won battle bring down. The battle itself was fought
    /// against the wall as it stood. A catapult never takes a building below level 1.
    /// </summary>
    private static void Demolish(BattleReport report, ArmyMovement movement, Village target, int[] survivors)
    {
        var wall = target.LevelOf(BuildingIds.Wall);
        var wallDrop = GameRules.WallDrop(wall, survivors[UnitIds.Ram - 1]);
        if (wallDrop > 0)
        {
            target.Buildings.Single(b => b.BuildingId == BuildingIds.Wall).Level = wall - wallDrop;
            (report.WallBefore, report.WallAfter) = (wall, wall - wallDrop);
        }

        if (movement.TargetBuildingId is not { } aimed || !Village.CanBeShot(aimed))
        {
            return;
        }

        var level = target.LevelOf(aimed);
        var drop = Math.Min(GameRules.BuildingDrop(level, survivors[UnitIds.Catapult - 1]), Math.Max(0, level - 1));
        report.TargetBuildingId = aimed;
        if (drop > 0)
        {
            target.Buildings.Single(b => b.BuildingId == aimed).Level = level - drop;
            (report.TargetBefore, report.TargetAfter) = (level, level - drop);
        }
    }
}
