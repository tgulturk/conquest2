namespace Conquest.Domain.Villages;

public enum ResourceKind
{
    Wood,
    Clay,
    Iron,
}

public static class ResourceKinds
{
    /// <summary>One amount of one resource, as the three amounts the rest of the rules work with.</summary>
    public static (int Wood, int Clay, int Iron) Split(this ResourceKind kind, int amount) => kind switch
    {
        ResourceKind.Wood => (amount, 0, 0),
        ResourceKind.Clay => (0, amount, 0),
        _ => (0, 0, amount),
    };
}

/// <summary>
/// An exchange a village offers on the market. The goods have left its store and its merchants wait with
/// them, so whoever accepts is sure to be paid.
/// </summary>
public sealed class TradeOffer
{
    public const int MaxWantAmount = 10_000_000;

    public long Id { get; set; }
    public Guid VillageId { get; set; }

    /// <summary>Who made it. An offer does not survive the village changing hands.</summary>
    public Guid OwnerId { get; set; }

    public ResourceKind Give { get; set; }
    public int GiveAmount { get; set; }
    public ResourceKind Want { get; set; }
    public int WantAmount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public uint Version { get; set; }

    public int Merchants => (GiveAmount + Village.MerchantCapacity - 1) / Village.MerchantCapacity;
}
