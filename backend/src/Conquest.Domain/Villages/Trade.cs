namespace Conquest.Domain.Villages;

/// <summary>
/// Merchants away from <see cref="GameEvent.VillageId"/>. <see cref="GameEvent.DueAt"/> is when they reach
/// the target, or when they get home if <see cref="Returning"/>. They are busy until then.
/// </summary>
public sealed class MerchantTrip : GameEvent
{
    public Guid TargetVillageId { get; set; }
    public int Merchants { get; set; }
    public bool Returning { get; set; }
    public DateTimeOffset SentAt { get; set; }

    /// <summary>Length of one way, which the way back takes again.</summary>
    public int TravelSeconds { get; set; }

    /// <summary>What they carry: empty on the way back, unless the trip was recalled.</summary>
    public double Wood { get; set; }
    public double Clay { get; set; }
    public double Iron { get; set; }
}

/// <summary>Told to the sender and the receiver once the goods arrive.</summary>
public sealed class TradeReport
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }

    /// <summary>Null once the account is deleted.</summary>
    public Guid? SenderId { get; set; }

    /// <summary>Null for a bandit village.</summary>
    public Guid? ReceiverId { get; set; }

    public required string SenderVillage { get; set; }
    public int SenderX { get; set; }
    public int SenderY { get; set; }
    public required string ReceiverVillage { get; set; }
    public int ReceiverX { get; set; }
    public int ReceiverY { get; set; }

    /// <summary>What was sent; a full warehouse may have kept less.</summary>
    public double Wood { get; set; }
    public double Clay { get; set; }
    public double Iron { get; set; }

    // Each side reads and deletes its own copy.
    public bool SenderRead { get; set; }
    public bool SenderDeleted { get; set; }
    public bool ReceiverRead { get; set; }
    public bool ReceiverDeleted { get; set; }
}

public enum TradeError
{
    InvalidAmount,
    NothingToSend,
    NoVillageThere,
    SameVillage,
    NotEnoughResources,
    NotEnoughMerchants,
}

public sealed partial class Village
{
    public const int MerchantCapacity = 1000;

    /// <summary>The legacy rate for every merchant: 90 seconds a field.</summary>
    public const int MerchantSecondsPerField = 90;

    public int Merchants => GameRules.Merchants(LevelOf(BuildingIds.Market));

    /// <param name="trips">This village's own trips.</param>
    public int FreeMerchants(IEnumerable<MerchantTrip> trips) =>
        Math.Max(0, Merchants - trips.Where(t => t.VillageId == Id).Sum(t => t.Merchants));

    public static int TradeSeconds(Village from, Village to, double speed)
    {
        double dx = from.X - to.X, dy = from.Y - to.Y;
        return Math.Max(1, (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy) * MerchantSecondsPerField / speed));
    }

    /// <summary>Loads merchants with whole amounts of each resource and sends them off.</summary>
    public (MerchantTrip? Trip, TradeError? Error) Send(
        Village target, int wood, int clay, int iron,
        IReadOnlyCollection<MerchantTrip> trips, DateTimeOffset now, double speed)
    {
        if (wood < 0 || clay < 0 || iron < 0)
        {
            return (null, TradeError.InvalidAmount);
        }

        var total = (long)wood + clay + iron;
        if (total == 0)
        {
            return (null, TradeError.NothingToSend);
        }

        if (target.Id == Id)
        {
            return (null, TradeError.SameVillage);
        }

        if (wood > Wood || clay > Clay || iron > Iron)
        {
            return (null, TradeError.NotEnoughResources);
        }

        var needed = (total + MerchantCapacity - 1) / MerchantCapacity;
        if (needed > FreeMerchants(trips))
        {
            return (null, TradeError.NotEnoughMerchants);
        }

        Wood -= wood;
        Clay -= clay;
        Iron -= iron;

        var seconds = TradeSeconds(this, target, speed);
        return (new MerchantTrip
        {
            VillageId = Id,
            TargetVillageId = target.Id,
            Merchants = (int)needed,
            SentAt = now,
            TravelSeconds = seconds,
            DueAt = now.AddSeconds(seconds),
            Wood = wood,
            Clay = clay,
            Iron = iron,
        }, null);
    }

    /// <summary>Turns merchants around with their goods, within <see cref="RecallWindow"/> (rules C5, A4).</summary>
    public RecallError? Recall(MerchantTrip trip, DateTimeOffset now)
    {
        if (trip.VillageId != Id || trip.Returning || trip.DueAt <= now)
        {
            return RecallError.NotFound;
        }

        if (now - trip.SentAt > RecallWindow)
        {
            return RecallError.TooLate;
        }

        trip.Returning = true;
        trip.DueAt = now + (now - trip.SentAt);
        return null;
    }

    /// <summary>Unloads at the target, as far as its warehouse has room (rule B3), and starts the way back.</summary>
    public TradeReport Unload(MerchantTrip trip, Village sender)
    {
        Receive(new ResourceAmounts(trip.Wood, trip.Clay, trip.Iron));
        var report = new TradeReport
        {
            At = trip.DueAt,
            SenderId = sender.OwnerId,
            ReceiverId = OwnerId,
            SenderVillage = sender.Name,
            SenderX = sender.X,
            SenderY = sender.Y,
            ReceiverVillage = Name,
            ReceiverX = X,
            ReceiverY = Y,
            Wood = trip.Wood,
            Clay = trip.Clay,
            Iron = trip.Iron,
        };

        (trip.Wood, trip.Clay, trip.Iron) = (0, 0, 0);
        trip.Returning = true;
        trip.DueAt = trip.DueAt.AddSeconds(trip.TravelSeconds);
        return report;
    }

    /// <summary>Takes back what recalled merchants still carry. The caller removes the trip.</summary>
    public void Welcome(MerchantTrip trip) => Receive(new ResourceAmounts(trip.Wood, trip.Clay, trip.Iron));
}
