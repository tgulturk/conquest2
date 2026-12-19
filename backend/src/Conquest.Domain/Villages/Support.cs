namespace Conquest.Domain.Villages;

/// <summary>
/// Troops of <see cref="HomeVillageId"/> standing in <see cref="HostVillageId"/>, where they defend it. They are
/// still the home village's: its farm feeds them, and it can call them back at any time. There is one row per
/// pair of villages; a second arrival from the same home village is added to it.
/// </summary>
public sealed class Stationed
{
    public long Id { get; set; }
    public Guid HomeVillageId { get; set; }
    public Guid HostVillageId { get; set; }
    public int[] Units { get; set; } = Army.None();

    /// <summary>Optimistic concurrency token: a battle, a recall and a new arrival all write this row.</summary>
    public uint Version { get; set; }
}

public enum SupportError
{
    InvalidCount,
    NoUnits,
    NotEnoughUnits,
    NoVillageThere,
    SameVillage,
    MissionarySent,
    SettlerSent,
    NotFound,
    NoRallyPoint,

    /// <summary>The bandits hold the obelisk: there is nobody to defend it for.</summary>
    ObeliskNotHeld,

    /// <summary>The obelisk is held by somebody outside the sender's clan.</summary>
    ObeliskNotYours,
}

public sealed partial class Village
{
    /// <summary>
    /// Sends troops to stand in another village, whoever holds it, a bandit village included. They walk at
    /// the pace of the slowest unit, like an attack, and carry nothing. A missionary cannot go: it is for conquering.
    /// </summary>
    public (ArmyMovement? Movement, SupportError? Error) Support(
        Village target, int[] army, DateTimeOffset now, double speed)
    {
        if (army.Length != UnitIds.Count || army.Any(count => count < 0))
        {
            return (null, SupportError.InvalidCount);
        }

        if (LevelOf(BuildingIds.RallyPoint) == 0)
        {
            return (null, SupportError.NoRallyPoint);
        }

        if (target.Id == Id)
        {
            return (null, SupportError.SameVillage);
        }

        if (target.IsObelisk && target.ObeliskHolderId is null)
        {
            return (null, SupportError.ObeliskNotHeld);
        }

        if (army[UnitIds.Missionary - 1] > 0)
        {
            return (null, SupportError.MissionarySent);
        }

        if (army[UnitIds.Settler - 1] > 0)
        {
            return (null, SupportError.SettlerSent);
        }

        if (TravelSeconds(this, target, army, speed) is not { } seconds)
        {
            return (null, SupportError.NoUnits);
        }

        if (army.Where((count, i) => count > Units[i]).Any())
        {
            return (null, SupportError.NotEnoughUnits);
        }

        Units = Army.Subtract(Units, army);
        return (new ArmyMovement
        {
            VillageId = Id,
            TargetVillageId = target.Id,
            Units = army.ToArray(),
            Support = true,
            SentAt = now,
            TravelSeconds = seconds,
            DueAt = now.AddSeconds(seconds),
        }, null);
    }

    /// <summary>
    /// Sends stationed troops home: the way back takes as long as the way there. Used both by the home village
    /// calling them back and by the host sending them away.
    /// </summary>
    public static ArmyMovement Dismiss(Stationed stationed, Village home, Village host, DateTimeOffset now, double speed)
    {
        var seconds = TravelSeconds(home, host, stationed.Units, speed) ?? 1;
        return new ArmyMovement
        {
            VillageId = home.Id,
            TargetVillageId = host.Id,
            Units = stationed.Units.ToArray(),
            Returning = true,
            SentAt = now,
            TravelSeconds = seconds,
            DueAt = now.AddSeconds(seconds),
        };
    }
}
