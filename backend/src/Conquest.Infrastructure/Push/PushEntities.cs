namespace Conquest.Infrastructure.Persistence;

public sealed class PushSubscription
{
    public long Id { get; set; }
    public Guid UserId { get; set; }
    public required string Endpoint { get; set; }
    public required string P256dh { get; set; }
    public required string Auth { get; set; }
    public Conquest.Application.PushKinds Muted { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A notification waiting to be sent, written in the same transaction as what it is about.</summary>
public sealed class OutboxPush
{
    public long Id { get; set; }
    public Guid UserId { get; set; }
    public Conquest.Application.PushKinds Kind { get; set; }
    public required string Title { get; set; }
    public required string Body { get; set; }
    public required string Tag { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Which of a village's resources were full when last looked at, so that each filling is told once.</summary>
public sealed class WarehouseNotice
{
    public Guid VillageId { get; set; }
    public int Full { get; set; }
}

/// <summary>The server's VAPID key pair. A single row; replacing it would cut off every subscription.</summary>
public sealed class PushKey
{
    public int Id { get; set; }
    public required string PublicKey { get; set; }
    public required string PrivateKey { get; set; }
}
