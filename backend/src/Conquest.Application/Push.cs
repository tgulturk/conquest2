namespace Conquest.Application;

/// <summary>Where one browser receives its notifications, as the browser reports it.</summary>
public sealed record PushTarget(string Endpoint, string P256dh, string Auth);

[Flags]
public enum PushKinds
{
    None = 0,
    Attack = 1,
    Construction = 2,
    Trade = 4,
    Message = 8,
    Support = 16,
    Warehouse = 32,
}

public sealed record PushKeyPair(string PublicKey, string PrivateKey);

public interface IPushService
{
    /// <summary>The key browsers subscribe with. Made and stored on first use.</summary>
    Task<string> PublicKeyAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Returns an error code, or the kinds this browser has switched off. Without <paramref name="muted"/> the
    /// choice stays as it was. A browser that another player used before becomes this player's, with nothing off.
    /// </summary>
    Task<(string? Error, PushKinds Muted)> SubscribeAsync(
        Guid userId, PushTarget target, PushKinds? muted, CancellationToken cancellationToken);

    Task UnsubscribeAsync(Guid userId, string endpoint, CancellationToken cancellationToken);
}

public interface IPushDispatcher
{
    Task DispatchPendingAsync(CancellationToken cancellationToken);

    /// <summary>Queues a notification for every resource that has filled its warehouse since the last look.</summary>
    Task QueueFullWarehousesAsync(CancellationToken cancellationToken);
}

public interface IPushTransport
{
    /// <summary>False when the push service says the subscription no longer exists.</summary>
    Task<bool> SendAsync(PushTarget target, string payload, PushKeyPair keys, CancellationToken cancellationToken);
}
