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

    /// <summary>One side of an accepted offer. The other side is already under way, so it cannot be recalled.</summary>
    public bool Bound { get; set; }

    /// <summary>
    /// Sent to the trade ministry, which is <see cref="GameEvent.VillageId"/> as far as the map goes: the target is
    /// the village itself. The merchants swap what they carry for <see cref="ExchangeAmount"/> of
    /// <see cref="ExchangeKind"/> on arrival and bring it home.
    /// </summary>
    public bool Exchange { get; set; }
    public ResourceKind ExchangeKind { get; set; }
    public int ExchangeAmount { get; set; }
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
    SameResource,
    OwnOffer,
    ExchangeClosed,
}

public sealed partial class Village
{
    public const int MerchantCapacity = 1000;

    /// <summary>Every merchant walks a field in 30 seconds (the legacy rate was 90, slower than the spearman).</summary>
    public const int MerchantSecondsPerField = 30;

    public int Merchants => GameRules.Merchants(LevelOf(BuildingIds.Market));

    /// <param name="trips">This village's own trips.</param>
    /// <param name="offers">This village's open offers, which keep their merchants waiting at home.</param>
    public int FreeMerchants(IEnumerable<MerchantTrip> trips, IEnumerable<TradeOffer> offers) =>
        Math.Max(0, Merchants
            - trips.Where(t => t.VillageId == Id).Sum(t => t.Merchants)
            - offers.Where(o => o.VillageId == Id).Sum(o => o.Merchants));

    private static int MerchantsFor(long amount) => (int)((amount + MerchantCapacity - 1) / MerchantCapacity);

    public static int TradeSeconds(Village from, Village to, double speed)
    {
        double dx = from.X - to.X, dy = from.Y - to.Y;
        return Math.Max(1, (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy) * MerchantSecondsPerField / speed));
    }

    /// <summary>Loads merchants with whole amounts of each resource and sends them off.</summary>
    public (MerchantTrip? Trip, TradeError? Error) Send(
        Village target, int wood, int clay, int iron,
        IReadOnlyCollection<MerchantTrip> trips, IReadOnlyCollection<TradeOffer> offers,
        DateTimeOffset now, double speed)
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

        if ((total + MerchantCapacity - 1) / MerchantCapacity > FreeMerchants(trips, offers))
        {
            return (null, TradeError.NotEnoughMerchants);
        }

        Wood -= wood;
        Clay -= clay;
        Iron -= iron;

        return (Depart(target, wood, clay, iron, now, speed), null);
    }

    /// <summary>Merchants of this village leaving with goods that have already been taken out of the store.</summary>
    private MerchantTrip Depart(Village target, int wood, int clay, int iron, DateTimeOffset now, double speed)
    {
        var seconds = TradeSeconds(this, target, speed);
        return new MerchantTrip
        {
            VillageId = Id,
            TargetVillageId = target.Id,
            Merchants = MerchantsFor((long)wood + clay + iron),
            SentAt = now,
            TravelSeconds = seconds,
            DueAt = now.AddSeconds(seconds),
            Wood = wood,
            Clay = clay,
            Iron = iron,
        };
    }

    /// <summary>What the ministry takes for the amount asked for, rounded up.</summary>
    public static int ExchangeCost(int wantAmount, double rate) => (int)Math.Ceiling(wantAmount * rate - 1e-9);

    /// <summary>Seconds one way to the ministry, the same from every village.</summary>
    public static int ExchangeSeconds(ExchangeSettings settings, double speed) =>
        Math.Max(1, (int)Math.Ceiling(settings.Distance * MerchantSecondsPerField / speed));

    /// <summary>
    /// Pays <paramref name="give"/> to the trade ministry for <paramref name="wantAmount"/> of <paramref name="want"/>.
    /// The merchants are away for the whole round trip and bring the goods home. It cannot be recalled.
    /// </summary>
    public (MerchantTrip? Trip, TradeError? Error) Swap(
        ResourceKind give, ResourceKind want, int wantAmount, ExchangeSettings settings,
        IReadOnlyCollection<MerchantTrip> trips, IReadOnlyCollection<TradeOffer> offers,
        DateTimeOffset now, double speed)
    {
        if (!settings.Enabled)
        {
            return (null, TradeError.ExchangeClosed);
        }

        if (!Enum.IsDefined(give) || !Enum.IsDefined(want)
            || wantAmount < settings.Minimum || wantAmount > TradeOffer.MaxWantAmount)
        {
            return (null, TradeError.InvalidAmount);
        }

        if (give == want)
        {
            return (null, TradeError.SameResource);
        }

        var cost = ExchangeCost(wantAmount, settings.Rate);
        if (cost > AmountOf(give))
        {
            return (null, TradeError.NotEnoughResources);
        }

        if (MerchantsFor(cost) > FreeMerchants(trips, offers))
        {
            return (null, TradeError.NotEnoughMerchants);
        }

        var (wood, clay, iron) = give.Split(cost);
        Wood -= wood;
        Clay -= clay;
        Iron -= iron;

        var seconds = ExchangeSeconds(settings, speed);
        return (new MerchantTrip
        {
            VillageId = Id,
            TargetVillageId = Id,
            Merchants = MerchantsFor(cost),
            SentAt = now,
            TravelSeconds = seconds,
            DueAt = now.AddSeconds(seconds),
            Wood = wood,
            Clay = clay,
            Iron = iron,
            Bound = true,
            Exchange = true,
            ExchangeKind = want,
            ExchangeAmount = wantAmount,
        }, null);
    }

    /// <summary>The ministry takes what the merchants brought and loads what was asked for. They start home.</summary>
    public static void Exchanged(MerchantTrip trip)
    {
        var (wood, clay, iron) = trip.ExchangeKind.Split(trip.ExchangeAmount);
        (trip.Wood, trip.Clay, trip.Iron) = (wood, clay, iron);
        trip.Returning = true;
        trip.DueAt = trip.DueAt.AddSeconds(trip.TravelSeconds);
    }

    /// <summary>Puts goods and the merchants to carry them aside, until someone accepts or the offer is withdrawn.</summary>
    public (TradeOffer? Offer, TradeError? Error) Offer(
        ResourceKind give, int giveAmount, ResourceKind want, int wantAmount,
        IReadOnlyCollection<MerchantTrip> trips, IReadOnlyCollection<TradeOffer> offers, DateTimeOffset now)
    {
        if (!Enum.IsDefined(give) || !Enum.IsDefined(want)
            || giveAmount <= 0 || wantAmount <= 0 || wantAmount > TradeOffer.MaxWantAmount)
        {
            return (null, TradeError.InvalidAmount);
        }

        if (give == want)
        {
            return (null, TradeError.SameResource);
        }

        if (giveAmount > AmountOf(give))
        {
            return (null, TradeError.NotEnoughResources);
        }

        if (MerchantsFor(giveAmount) > FreeMerchants(trips, offers))
        {
            return (null, TradeError.NotEnoughMerchants);
        }

        var (wood, clay, iron) = give.Split(giveAmount);
        Wood -= wood;
        Clay -= clay;
        Iron -= iron;

        return (new TradeOffer
        {
            VillageId = Id,
            OwnerId = OwnerId!.Value,
            Give = give,
            GiveAmount = giveAmount,
            Want = want,
            WantAmount = wantAmount,
            CreatedAt = now,
        }, null);
    }

    /// <summary>Puts the goods of an open offer back. The caller removes the offer.</summary>
    public void Withdraw(TradeOffer offer)
    {
        var (wood, clay, iron) = offer.Give.Split(offer.GiveAmount);
        Wood = Store(Wood, wood);
        Clay = Store(Clay, clay);
        Iron = Store(Iron, iron);
    }

    /// <summary>
    /// Takes another village's offer: merchants leave both villages at once, each side with what it owes.
    /// The caller removes the offer.
    /// </summary>
    public (IReadOnlyList<MerchantTrip>? Trips, TradeError? Error) Accept(
        TradeOffer offer, Village maker,
        IReadOnlyCollection<MerchantTrip> trips, IReadOnlyCollection<TradeOffer> offers,
        DateTimeOffset now, double speed)
    {
        if (offer.OwnerId == OwnerId)
        {
            return (null, TradeError.OwnOffer);
        }

        var (wood, clay, iron) = offer.Want.Split(offer.WantAmount);
        var (payment, error) = Send(maker, wood, clay, iron, trips, offers, now, speed);
        if (payment is null)
        {
            return (null, error);
        }

        var (givenWood, givenClay, givenIron) = offer.Give.Split(offer.GiveAmount);
        var goods = maker.Depart(this, givenWood, givenClay, givenIron, now, speed);
        payment.Bound = goods.Bound = true;
        return ([payment, goods], null);
    }

    private double AmountOf(ResourceKind kind) => kind switch
    {
        ResourceKind.Wood => Wood,
        ResourceKind.Clay => Clay,
        _ => Iron,
    };

    /// <summary>Turns merchants around with their goods, within <see cref="RecallWindow(int)"/> (rules C5, A4).</summary>
    public RecallError? Recall(MerchantTrip trip, DateTimeOffset now)
    {
        if (trip.VillageId != Id || trip.Returning || trip.Bound || trip.DueAt <= now)
        {
            return RecallError.NotFound;
        }

        if (now - trip.SentAt > RecallWindow(trip.TravelSeconds))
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
