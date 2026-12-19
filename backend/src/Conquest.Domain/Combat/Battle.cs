using Conquest.Domain.Villages;

namespace Conquest.Domain.Combat;

/// <param name="DefenderLossPercent">What share of every defending unit fell, spies aside; defenders in different
/// places each lose that share of their own.</param>
public sealed record BattleOutcome(
    int[] AttackerLosses, int[] DefenderLosses, double AttackerLossPercent, double DefenderLossPercent = 0);

/// <summary>
/// The battle rules measured on the Klanlar (world 106) simulator, with our own spy rules.
/// </summary>
public static class Battle
{
    public const int MaxLuck = 25;

    /// <summary>Every village defends itself a little, and more behind a wall, whoever is at home.</summary>
    private const int BaseDefense = 20;
    private const int BaseDefensePerWallLevel = 50;

    private const double LossExponent = 1.5;

    /// <param name="attacker">The army that arrives.</param>
    /// <param name="defender">Units defending the attacked village.</param>
    /// <param name="wallLevel">The wall as it stands when the army arrives; the rams work on it first.</param>
    /// <param name="luck">-25 to +25; positive favours the attacker by lowering the defense.</param>
    /// <param name="attackBonus">Percent added to the attacking units' strength.</param>
    /// <param name="defenseGroups">
    /// The defenders as groups with their own bonus in percent (the units of a village in the obelisk's clan fight
    /// stronger). Null means <paramref name="defender"/> as one group without a bonus. The bonus is on the units
    /// only, not on the wall or the village's base defense.
    /// </param>
    public static BattleOutcome Fight(
        int[] attacker, int[] defender, int wallLevel, int luck,
        int attackBonus = 0, IReadOnlyList<(int[] Units, int Bonus)>? defenseGroups = null)
    {
        // Spies and missionaries add no attack; rams and catapults fight as infantry. Every unit at home defends.
        double infantry = 0, cavalry = 0, againstInfantry = 0, againstCavalry = 0;
        foreach (var unit in GameRules.Units)
        {
            var i = unit.Id - 1;
            if (unit.Id is <= UnitIds.Axeman or UnitIds.Ram or UnitIds.Catapult)
            {
                infantry += (double)attacker[i] * unit.Attack * (100 + attackBonus) / 100;
            }
            else if (unit.Id is UnitIds.LightCavalry or UnitIds.HeavyCavalry)
            {
                cavalry += (double)attacker[i] * unit.Attack * (100 + attackBonus) / 100;
            }

            foreach (var (units, bonus) in defenseGroups ?? [(defender, 0)])
            {
                againstInfantry += (double)units[i] * unit.InfantryDefense * (100 + bonus) / 100;
                againstCavalry += (double)units[i] * unit.CavalryDefense * (100 + bonus) / 100;
            }
        }

        var wall = GameRules.WallInBattle(wallLevel, attacker[UnitIds.Ram - 1]);
        var (attackerPercent, defenderPercent) =
            LossPercents(attacker, infantry, cavalry, againstInfantry, againstCavalry, wall, luck);

        var attackerLosses = attacker.Select(count => Share(count, attackerPercent)).ToArray();
        var defenderLosses = defender.Select(count => Share(count, defenderPercent)).ToArray();

        var spy = UnitIds.Spy - 1;
        attackerLosses[spy] = SpyLosses(attacker[spy], defender[spy]);

        return new BattleOutcome(attackerLosses, defenderLosses, attackerPercent, defenderPercent);
    }

    /// <summary>Attacking spies lost to the defending ones; armies play no part.</summary>
    public static int SpyLosses(int attacking, int defending)
    {
        if (attacking <= 0 || defending <= 0)
        {
            return 0;
        }

        var share = Math.Min(1, Math.Pow((defending + 1.0) / attacking, 1.5));
        return (int)Math.Round(attacking * share, MidpointRounding.AwayFromZero);
    }

    private static (double Attacker, double Defender) LossPercents(
        int[] army, double infantry, double cavalry, double againstInfantry, double againstCavalry, int wall, int luck)
    {
        var attack = infantry + cavalry;
        if (attack == 0)
        {
            // A missionary sent alone does not walk past defenders, but nobody is there to stop one at an
            // empty village. Spies have their own rule.
            return army[UnitIds.Missionary - 1] > 0 && againstInfantry + againstCavalry > 0 ? (100, 0) : (0, 0);
        }

        // The defenders answer each kind of attack in proportion to how much of the attack it is.
        var units = (againstInfantry * infantry + againstCavalry * cavalry) / attack;
        var defense = (units * (100 + GameRules.WallDefense(wall)) / 100 + BaseDefense + BaseDefensePerWallLevel * wall)
            * (100 - luck) / 100;

        // The weaker side falls to the last; the stronger loses the ratio of the two, to the power of 1.5.
        return attack > defense
            ? (100 * Math.Pow(defense / attack, LossExponent), 100)
            : (100, 100 * Math.Pow(attack / defense, LossExponent));
    }

    /// <summary>The units of one group that fall when the defenders lose <paramref name="percent"/>.</summary>
    public static int Share(int count, double percent) =>
        (int)Math.Round(count * percent / 100, MidpointRounding.AwayFromZero);
}
