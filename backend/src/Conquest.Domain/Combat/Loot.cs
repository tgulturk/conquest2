using Conquest.Domain.Villages;

namespace Conquest.Domain.Combat;

public static class Loot
{
    /// <summary>What an army takes: the legacy share of its carrying room, never more than survivors carry.</summary>
    public static int Capacity(int[] attacker, BattleOutcome outcome)
    {
        double sent = 0, surviving = 0;
        foreach (var unit in GameRules.Units)
        {
            var i = unit.Id - 1;
            sent += (double)attacker[i] * unit.Carry;
            surviving += (double)(attacker[i] - outcome.AttackerLosses[i]) * unit.Carry;
        }

        return (int)Math.Floor(Math.Min(surviving, sent * (100 - outcome.AttackerLossPercent) / 100));
    }

    /// <summary>What a looter can reach: stock above what the Hidden Store keeps.</summary>
    public static ResourceAmounts Exposed(Village village)
    {
        var hidden = GameRules.HiddenResources(village.LevelOf(BuildingIds.HiddenStore));
        double Of(double stock) => Math.Max(0, Math.Floor(stock) - hidden);

        return new ResourceAmounts(Of(village.Wood), Of(village.Clay), Of(village.Iron));
    }

    /// <summary>A third from each resource, then what room is left from clay, wood and iron in turn.</summary>
    public static ResourceAmounts Split(ResourceAmounts available, int capacity)
    {
        var third = Math.Round(capacity / 3.0, MidpointRounding.AwayFromZero);
        double wood = Math.Min(available.Wood, third),
            clay = Math.Min(available.Clay, third),
            iron = Math.Min(available.Iron, third);
        var room = capacity - (wood + clay + iron);

        // Rounding the thirds up can overfill by one.
        if (room < 0)
        {
            iron += room;
            room = 0;
        }

        void Fill(ref double taken, double stock)
        {
            var extra = Math.Min(room, stock - taken);
            taken += extra;
            room -= extra;
        }

        Fill(ref clay, available.Clay);
        Fill(ref wood, available.Wood);
        Fill(ref iron, available.Iron);

        return new ResourceAmounts(wood, clay, iron);
    }
}
