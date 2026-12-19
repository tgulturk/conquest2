namespace Conquest.Domain.Villages;

/// <summary>
/// An army away from <see cref="GameEvent.VillageId"/>. <see cref="GameEvent.DueAt"/> is when it reaches
/// the target, or when it gets home if <see cref="Returning"/>.
/// </summary>
public sealed class ArmyMovement : GameEvent
{
    public Guid TargetVillageId { get; set; }
    public int[] Units { get; set; } = Army.None();

    /// <summary>The building the catapults aim at; null when none were sent.</summary>
    public int? TargetBuildingId { get; set; }
    public bool Returning { get; set; }

    /// <summary>The army goes to stand in the target and defend it, not to fight it.</summary>
    public bool Support { get; set; }

    /// <summary>
    /// A settler on its way to an empty clearing, <see cref="TargetX"/> and <see cref="TargetY"/>. There is no
    /// village there to name, so <see cref="TargetVillageId"/> holds the sender's own.
    /// </summary>
    public bool Founding { get; set; }
    public int? TargetX { get; set; }
    public int? TargetY { get; set; }
    public DateTimeOffset SentAt { get; set; }

    /// <summary>Length of one way, which the way back takes again.</summary>
    public int TravelSeconds { get; set; }

    /// <summary>Loot being carried home.</summary>
    public double Wood { get; set; }
    public double Clay { get; set; }
    public double Iron { get; set; }
}

public enum AttackError
{
    InvalidCount,
    NoUnits,
    NotEnoughUnits,
    NoVillageThere,
    OwnVillage,
    InvalidTarget,
    NoRallyPoint,
    SettlerSent,

    /// <summary>The obelisk cannot be spied on.</summary>
    ObeliskSpy,

    /// <summary>The obelisk has just changed hands and cannot be attacked yet.</summary>
    ObeliskProtected,
}

public enum FoundError
{
    NoRallyPoint,
    NoSettler,
    AlreadyFounded,
    NotAClearing,
    ClearingTaken,
}

public enum RecallError
{
    NotFound,
    TooLate,
}

public sealed partial class Village
{
    public static readonly TimeSpan MaxRecallWindow = TimeSpan.FromMinutes(10);

    /// <summary>How long after setting out a march can be turned around: the first half of its way, 10 minutes at most.</summary>
    public static TimeSpan RecallWindow(int travelSeconds)
    {
        var half = TimeSpan.FromSeconds(travelSeconds / 2.0);
        return half < MaxRecallWindow ? half : MaxRecallWindow;
    }

    /// <summary>The army walks at the pace of its slowest unit. Null when it is empty.</summary>
    public static int? TravelSeconds(Village from, Village to, int[] army, double speed) =>
        TravelSeconds(from.X, from.Y, to.X, to.Y, army, speed);

    public static int? TravelSeconds(int fromX, int fromY, int toX, int toY, int[] army, double speed)
    {
        var slowest = GameRules.Units.Where(u => army[u.Id - 1] > 0).Select(u => u.Speed).DefaultIfEmpty().Max();
        if (slowest == 0)
        {
            return null;
        }

        double dx = fromX - toX, dy = fromY - toY;
        return Math.Max(1, (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy) * slowest / 6.0 / speed));
    }

    /// <summary>The clearing is one of the map's, inside the world's edge.</summary>
    public static bool IsClearing(int x, int y, int mapSize) =>
        x < mapSize && y < mapSize && MapSlots.Cells.Contains((x, y));

    /// <summary>
    /// Sends the settler to found a village on the clearing. The caller says whether somebody stands or is
    /// already heading there. The settler leaves the village at once; the right to found is spent only when
    /// the village stands, so a settler turned back or lost gives it back.
    /// </summary>
    public (ArmyMovement? Movement, FoundError? Error) SendSettler(
        int x, int y, int mapSize, bool occupied, DateTimeOffset now, double speed)
    {
        if (LevelOf(BuildingIds.RallyPoint) == 0)
        {
            return (null, FoundError.NoRallyPoint);
        }

        if (HasFounded)
        {
            return (null, FoundError.AlreadyFounded);
        }

        if (Units[UnitIds.Settler - 1] < 1)
        {
            return (null, FoundError.NoSettler);
        }

        if (!IsClearing(x, y, mapSize))
        {
            return (null, FoundError.NotAClearing);
        }

        if (occupied)
        {
            return (null, FoundError.ClearingTaken);
        }

        var army = Army.Of((UnitIds.Settler, 1));
        var seconds = TravelSeconds(X, Y, x, y, army, speed)!.Value;
        Units = Army.Subtract(Units, army);
        return (new ArmyMovement
        {
            VillageId = Id,
            TargetVillageId = Id,
            Units = army,
            Founding = true,
            TargetX = x,
            TargetY = y,
            SentAt = now,
            TravelSeconds = seconds,
            DueAt = now.AddSeconds(seconds),
        }, null);
    }

    /// <summary>Buildings the catapults may aim at: not the main building, the workshop or the hidden store.</summary>
    public static bool CanBeShot(int buildingId) =>
        buildingId is not (BuildingIds.Main or BuildingIds.Workshop or BuildingIds.HiddenStore)
        && GameRules.Buildings.Any(type => type.BID == buildingId);

    /// <param name="targetBuildingId">Needed when the army has catapults, and ignored otherwise.</param>
    public (ArmyMovement? Movement, AttackError? Error) Attack(
        Village target, int[] army, DateTimeOffset now, double speed, int? targetBuildingId = null)
    {
        if (army.Length != UnitIds.Count || army.Any(count => count < 0))
        {
            return (null, AttackError.InvalidCount);
        }

        if (LevelOf(BuildingIds.RallyPoint) == 0)
        {
            return (null, AttackError.NoRallyPoint);
        }

        if (army[UnitIds.Settler - 1] > 0)
        {
            return (null, AttackError.SettlerSent);
        }

        if (target.IsObelisk)
        {
            if (army[UnitIds.Spy - 1] > 0)
            {
                return (null, AttackError.ObeliskSpy);
            }

            if (target.ObeliskProtectedUntil is { } until && until > now)
            {
                return (null, AttackError.ObeliskProtected);
            }
        }

        // The obelisk has no buildings to aim at.
        var shooting = army[UnitIds.Catapult - 1] > 0 && !target.IsObelisk;
        if (shooting && (targetBuildingId is not { } aimed || !CanBeShot(aimed)))
        {
            return (null, AttackError.InvalidTarget);
        }

        var aim = shooting ? targetBuildingId : null;

        if (target.Id == Id || (target.OwnerId is not null && target.OwnerId == OwnerId)
            || (target.IsObelisk && target.ObeliskHolderId is not null && target.ObeliskHolderId == OwnerId))
        {
            return (null, AttackError.OwnVillage);
        }

        if (TravelSeconds(this, target, army, speed) is not { } seconds)
        {
            return (null, AttackError.NoUnits);
        }

        if (army.Where((count, i) => count > Units[i]).Any())
        {
            return (null, AttackError.NotEnoughUnits);
        }

        Units = Army.Subtract(Units, army);
        return (new ArmyMovement
        {
            VillageId = Id,
            TargetVillageId = target.Id,
            Units = army.ToArray(),
            TargetBuildingId = aim,
            SentAt = now,
            TravelSeconds = seconds,
            DueAt = now.AddSeconds(seconds),
        }, null);
    }

    /// <summary>Turns an attack around; it gets home after as long as it has been walking.</summary>
    public RecallError? Recall(ArmyMovement movement, DateTimeOffset now)
    {
        if (movement.VillageId != Id || movement.Returning || movement.DueAt <= now)
        {
            return RecallError.NotFound;
        }

        if (now - movement.SentAt > RecallWindow(movement.TravelSeconds))
        {
            return RecallError.TooLate;
        }

        movement.Returning = true;
        movement.DueAt = now + (now - movement.SentAt);
        return null;
    }

    /// <summary>
    /// Sends an army home without a fight, for one that arrives at a village its owner has taken since
    /// it set out.
    /// </summary>
    public static void TurnBack(ArmyMovement movement)
    {
        movement.Returning = true;
        movement.DueAt = movement.DueAt.AddSeconds(movement.TravelSeconds);
    }

    /// <summary>Takes a returning army and its loot back in.</summary>
    public void Welcome(ArmyMovement movement)
    {
        Units = Army.Add(Units, movement.Units);
        Receive(new ResourceAmounts(movement.Wood, movement.Clay, movement.Iron));
    }
}
