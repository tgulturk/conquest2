namespace Conquest.Domain.Villages;

/// <summary>Unit numbers come from the legacy database; the catapult (9) comes from its prototype data.</summary>
public static class UnitIds
{
    public const int Spearman = 1;
    public const int Swordsman = 2;
    public const int Axeman = 3;
    public const int Spy = 4;
    public const int LightCavalry = 5;
    public const int HeavyCavalry = 6;
    public const int Missionary = 7;
    public const int Ram = 8;
    public const int Catapult = 9;

    /// <summary>Founds a village on an empty clearing; a village can send one in its whole life.</summary>
    public const int Settler = 10;

    public const int Count = 10;
}

/// <summary>An army is a count per unit, unit 1 first.</summary>
public static class Army
{
    public static int[] None() => new int[UnitIds.Count];

    public static int[] Of(params (int UnitId, int Count)[] units)
    {
        var army = None();
        foreach (var (unitId, count) in units)
        {
            army[unitId - 1] += count;
        }

        return army;
    }

    public static int[] Add(int[] left, int[] right) => left.Zip(right, (a, b) => a + b).ToArray();

    public static int[] Subtract(int[] left, int[] right) => left.Zip(right, (a, b) => a - b).ToArray();

    public static long Population(int[] army) =>
        GameRules.Units.Sum(unit => (long)army[unit.Id - 1] * unit.Population);
}
