using Conquest.Domain.Villages;

namespace Conquest.Domain.Combat;

/// <param name="DefenderLossPercent">What share of every defending unit fell, spies aside; defenders in different
/// places each lose that share of their own.</param>
public sealed record BattleOutcome(
    int[] AttackerLosses, int[] DefenderLosses, double AttackerLossPercent, double DefenderLossPercent = 0);

/// <summary>
/// The legacy formula of the BinaKontrol procedure, with the spy rules that replaced the old ones.
/// </summary>
public static class Battle
{
    public const int MaxLuck = 25;

    /// <param name="attacker">The army that arrives.</param>
    /// <param name="defender">Units at home in the attacked village.</param>
    /// <param name="wallPercent">Defense the wall adds.</param>
    /// <param name="luck">-25 to +25; positive favours the attacker by lowering the defense.</param>
    public static BattleOutcome Fight(int[] attacker, int[] defender, int wallPercent, int luck)
    {
        // Spies and missionaries add no attack; every unit at home defends.
        double infantry = 0, cavalry = 0, againstInfantry = 0, againstCavalry = 0;
        foreach (var unit in GameRules.Units)
        {
            var i = unit.Id - 1;
            if (unit.Id <= UnitIds.Axeman)
            {
                infantry += (double)attacker[i] * unit.Attack;
            }
            else if (unit.Id is UnitIds.LightCavalry or UnitIds.HeavyCavalry)
            {
                cavalry += (double)attacker[i] * unit.Attack;
            }

            againstInfantry += (double)defender[i] * unit.InfantryDefense;
            againstCavalry += (double)defender[i] * unit.CavalryDefense;
        }

        var strength = (wallPercent + 100 - luck) / 100.0;
        againstInfantry *= strength;
        againstCavalry *= strength;

        var (attackerPercent, defenderPercent) = LossPercents(infantry, cavalry, againstInfantry, againstCavalry);

        // With no attack at all the old formula killed nobody, so a missionary sent alone walked past
        // any defense. Whoever cannot fight falls to the defenders; rams and catapults do not fight either.
        var bystanders = attacker[UnitIds.Missionary - 1] + attacker[UnitIds.Ram - 1] + attacker[UnitIds.Catapult - 1];
        if (infantry + cavalry == 0 && bystanders > 0 && againstInfantry + againstCavalry > 0)
        {
            (attackerPercent, defenderPercent) = (100, 0);
        }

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
        double infantry, double cavalry, double againstInfantry, double againstCavalry)
    {
        var cavalryRatio = againstCavalry == 0 ? 0 : cavalry * 100 / againstCavalry;
        var infantryRatio = againstInfantry == 0 ? 0 : infantry * 100 / againstInfantry;
        var cavalryDefenseRatio = cavalry == 0 ? 0 : againstCavalry * 100 / cavalry;
        var infantryDefenseRatio = infantry == 0 ? 0 : againstInfantry * 100 / infantry;

        if (cavalryRatio == 0 && infantryRatio == 0 && cavalryDefenseRatio == 0 && infantryDefenseRatio == 0)
        {
            return (0, 0);
        }

        double attacker, defender;
        var cavalryShare = Math.Min(100, cavalryRatio);
        if (cavalryShare >= 100)
        {
            (attacker, defender) = (cavalryDefenseRatio / 2, 100);
        }
        else
        {
            // The infantry only meets the defenders the cavalry left standing.
            var remaining = againstInfantry * (100 - cavalryShare) / 100;
            var ratio = remaining == 0 ? 0 : infantry * 100 / remaining;
            (attacker, defender) = ratio > 100
                ? (infantryDefenseRatio / 2, 100d)
                : (100d, (ratio + cavalryRatio) / 2);
        }

        // The old formula can pass 100%, which would leave negative troops.
        return (Math.Clamp(attacker, 0, 100), Math.Clamp(defender, 0, 100));
    }

    /// <summary>The units of one group that fall when the defenders lose <paramref name="percent"/>.</summary>
    public static int Share(int count, double percent) =>
        (int)Math.Round(count * percent / 100, MidpointRounding.AwayFromZero);
}
