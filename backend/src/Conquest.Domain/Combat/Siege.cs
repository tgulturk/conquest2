using Conquest.Domain.Villages;

namespace Conquest.Domain.Combat;

/// <param name="WallAfterRams">The wall as the rams leave it, before any catapults aimed at it.</param>
/// <param name="TargetAfter">Null when the catapults aimed at nothing.</param>
public readonly record struct SiegeResult(int WallAfterRams, int WallAfter, int? TargetAfter);

/// <summary>What rams and catapults bring down. A real attack and the simulator both ask here.</summary>
public static class Siege
{
    /// <summary>What share of the siege units sent counts towards the damage.</summary>
    public static double Effect(BattleOutcome outcome) =>
        // Winners lose up to half their effect with their losses; losers get up to half, by what they killed.
        outcome.AttackerLossPercent < 100 ? 1 - outcome.AttackerLossPercent / 200 : outcome.DefenderLossPercent / 200;

    /// <param name="attacker">The army as it was sent.</param>
    /// <param name="wallLevel">The wall as it stood before the attack.</param>
    /// <param name="targetBuildingId">What the catapults aim at; null when they aim at nothing.</param>
    /// <param name="targetLevel">The level of that building. At the wall the rams have been first, so it is not read.</param>
    public static SiegeResult Resolve(
        int[] attacker, BattleOutcome outcome, int wallLevel, int? targetBuildingId, int targetLevel)
    {
        var effect = Effect(outcome);

        var wallAfter = wallLevel - GameRules.WallDrop(wallLevel, attacker[UnitIds.Ram - 1] * effect);
        if (targetBuildingId is not { } aimed)
        {
            return new SiegeResult(wallAfter, wallAfter, null);
        }

        var level = aimed == BuildingIds.Wall ? wallAfter : targetLevel;
        var drop = GameRules.BuildingDrop(level, attacker[UnitIds.Catapult - 1] * effect);
        var after = level - Math.Min(drop, Math.Max(0, level - GameRules.StartingLevel(aimed)));
        return new SiegeResult(wallAfter, aimed == BuildingIds.Wall ? after : wallAfter, after);
    }
}
