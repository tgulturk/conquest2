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

    /// <summary>
    /// The battle was for the obelisk: the defenders never learn who attacked, and the attacker never learns
    /// who defended. The defender is then the holder of the obelisk.
    /// </summary>
    public bool Obelisk { get; set; }

    /// <summary>The obelisk bonus, in percent, each side fought with; 0 for a side that had none.</summary>
    public int AttackerBonus { get; set; }

    public int DefenderBonus { get; set; }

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

    /// <summary>
    /// The report a village that stood in the defence reads: the same battle, with its own troops as the
    /// defenders. It belongs to no attacker, so that the attacker's list does not show it twice.
    /// </summary>
    public BattleReport ForSupporter(Guid owner, int[] units, int[] losses, int defenderBonus = 0) => new()
    {
        At = At,
        AttackerId = null,
        Obelisk = Obelisk,
        AttackerBonus = AttackerBonus,
        DefenderBonus = defenderBonus,
        DefenderId = owner,
        AttackerVillage = AttackerVillage,
        AttackerX = AttackerX,
        AttackerY = AttackerY,
        DefenderVillage = DefenderVillage,
        DefenderX = DefenderX,
        DefenderY = DefenderY,
        Luck = Luck,
        AttackerWon = AttackerWon,
        Conquered = Conquered,
        DefenderInformed = DefenderInformed,
        AttackerUnits = AttackerUnits.ToArray(),
        AttackerLosses = AttackerLosses.ToArray(),
        DefenderUnits = units,
        DefenderLosses = losses,
        WallBefore = WallBefore,
        WallAfter = WallAfter,
        TargetBuildingId = TargetBuildingId,
        TargetBefore = TargetBefore,
        TargetAfter = TargetAfter,
    };

    /// <summary>The attacker only learns the defenders if somebody lives to tell.</summary>
    public bool AttackerSawDefenders => AttackerUnits.Zip(AttackerLosses).Any(u => u.First > u.Second);
}

/// <summary>The part of a defending army that stood in the target for another village, as it was and what it lost.</summary>
public sealed record SupportingArmy(Village Home, int[] Units, int[] Losses);

public sealed record RaidResult(BattleReport Report, IReadOnlyList<SupportingArmy> Supporters);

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
    /// <param name="conquerable">False for a player's capital, which cannot be taken.</param>
    public static BattleReport Resolve(
        ArmyMovement movement, Village source, Village target, int[] targetOutside, int luck,
        int loyaltyDrop, bool conquerable, double speed) =>
        ResolveWithSupport(movement, source, target, [], targetOutside, luck, loyaltyDrop, conquerable, speed).Report;

    /// <summary>
    /// The same, with other villages' troops standing in the target. They defend with everyone else and lose
    /// the same share of themselves; their rows are cut down in place, and left empty ones are for the caller
    /// to remove. The report totals everyone.
    /// </summary>
    public static RaidResult ResolveWithSupport(
        ArmyMovement movement, Village source, Village target, IReadOnlyList<(Stationed Row, Village Home)> garrisons,
        int[] targetOutside, int luck, int loyaltyDrop, bool conquerable, double speed,
        Func<Guid?, int>? bonusOf = null)
    {
        var sent = movement.Units;
        var atHome = target.Units;
        var defenders = garrisons.Aggregate(atHome, (sum, g) => Army.Add(sum, g.Row.Units));

        // Whoever is in the clan that holds the obelisk fights stronger, on either side. The bandits at home get nothing.
        var bonus = bonusOf ?? (_ => 0);
        var groups = new List<(int[] Units, int Bonus)> { (atHome, target.IsObelisk ? 0 : bonus(target.OwnerId)) };
        groups.AddRange(garrisons.Select(g => (g.Row.Units, bonus(g.Home.OwnerId))));
        var outcome = Battle.Fight(sent, defenders, target.LevelOf(BuildingIds.Wall), luck, bonus(source.OwnerId), groups);
        var survivors = Army.Subtract(sent, outcome.AttackerLosses);
        var loot = Loot.Split(Loot.Exposed(target), Loot.Capacity(sent, outcome));

        int[] Fallen(int[] group) => group.Select(count => Battle.Share(count, outcome.DefenderLossPercent)).ToArray();
        var homeLosses = Fallen(atHome);
        var supporters = new List<SupportingArmy>();
        var defenderLosses = homeLosses;
        foreach (var (row, home) in garrisons)
        {
            var fallen = Fallen(row.Units);
            supporters.Add(new SupportingArmy(home, row.Units.ToArray(), fallen));
            row.Units = Army.Subtract(row.Units, fallen);
            defenderLosses = Army.Add(defenderLosses, fallen);
        }

        target.Units = Army.Subtract(atHome, homeLosses);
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
            DefenderId = target.IsObelisk ? target.ObeliskHolderId : target.OwnerId,
            Obelisk = target.IsObelisk,
            AttackerBonus = bonus(source.OwnerId),
            DefenderBonus = bonus(target.IsObelisk ? target.ObeliskHolderId : target.OwnerId),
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
            DefenderLosses = defenderLosses,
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

        // A lost battle still costs walls and buildings, by how many defenders it took.
        Demolish(report, movement, target, outcome);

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

        return new RaidResult(report, supporters);
    }

    /// <summary>What the siege units of the attack bring down, won or lost.</summary>
    private static void Demolish(BattleReport report, ArmyMovement movement, Village target, BattleOutcome outcome)
    {
        int? aimed = movement.TargetBuildingId is { } id && Village.CanBeShot(id) && movement.Units[UnitIds.Catapult - 1] > 0
            ? id
            : null;
        var wall = target.LevelOf(BuildingIds.Wall);
        var level = aimed is { } building ? target.LevelOf(building) : 0;
        var result = Siege.Resolve(movement.Units, outcome, wall, aimed, level);

        // The report's wall line is the rams'; catapults aimed at the wall get the target line.
        if (result.WallAfterRams < wall)
        {
            target.Buildings.Single(b => b.BuildingId == BuildingIds.Wall).Level = result.WallAfterRams;
            (report.WallBefore, report.WallAfter) = (wall, result.WallAfterRams);
        }

        if (aimed is not { } shot || result.TargetAfter is not { } after)
        {
            return;
        }

        report.TargetBuildingId = shot;
        // At the wall the rams have been first.
        var before = shot == BuildingIds.Wall ? result.WallAfterRams : level;

        if (after < before)
        {
            target.Buildings.Single(b => b.BuildingId == shot).Level = after;
            (report.TargetBefore, report.TargetAfter) = (before, after);
        }
    }
}
