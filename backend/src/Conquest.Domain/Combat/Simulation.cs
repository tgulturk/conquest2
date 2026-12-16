using Conquest.Domain.Villages;

namespace Conquest.Domain.Combat;

public sealed record SimulationResult(
    bool AttackerWon, int[] AttackerLosses, int[] DefenderLosses, int LootCapacity, int WallAfter, int? TargetAfter);

/// <summary>
/// A battle that happens to nobody: the rules of <see cref="Raid"/> applied to numbers the player typed in.
/// </summary>
public static class Simulation
{
    public const int MaxUnits = 1_000_000;

    /// <param name="targetBuildingId">What the catapults aim at; null when they aim at nothing.</param>
    /// <param name="targetLevel">The level of that building. At the wall the rams have been first, so it is not read.</param>
    public static SimulationResult Run(
        int[] attacker, int[] defender, int wallLevel, int luck, int? targetBuildingId, int? targetLevel)
    {
        var outcome = Battle.Fight(attacker, defender, GameRules.WallDefense(wallLevel), luck);
        var survivors = Army.Subtract(attacker, outcome.AttackerLosses);
        var won = outcome.AttackerLossPercent < 100 && survivors.Any(count => count > 0);

        var wallAfter = wallLevel;
        var targetAfter = targetLevel;
        if (won)
        {
            wallAfter -= GameRules.WallDrop(wallLevel, survivors[UnitIds.Ram - 1]);
            var atWall = targetBuildingId == BuildingIds.Wall;
            if ((atWall ? wallAfter : targetLevel) is { } level)
            {
                var drop = GameRules.BuildingDrop(level, survivors[UnitIds.Catapult - 1]);
                targetAfter = level - Math.Min(drop, Math.Max(0, level - 1));
                if (atWall)
                {
                    wallAfter = targetAfter.Value;
                }
            }
        }

        return new SimulationResult(
            won, outcome.AttackerLosses, outcome.DefenderLosses, Loot.Capacity(attacker, outcome), wallAfter, targetAfter);
    }
}
