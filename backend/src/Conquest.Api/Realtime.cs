using System.Collections.Concurrent;
using System.Security.Claims;
using Conquest.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Conquest.Api;

/// <summary>Server to client only: clients are told what to fetch again, and send nothing.</summary>
[Authorize]
public sealed class GameHub(PlayerConnections connections) : Hub
{
    public const string Path = "/hubs/game";
    public const string VillageChanged = "villageChanged";
    public const string MessageReceived = "messageReceived";
    public const string ClanChanged = "clanChanged";

    public override Task OnConnectedAsync()
    {
        connections.Add(Context);
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context);
        return base.OnDisconnectedAsync(exception);
    }
}

/// <summary>
/// The open connections of each player. A connection is authenticated once, when it opens, so shutting
/// a player out has to close them.
/// </summary>
public sealed class PlayerConnections
{
    private readonly ConcurrentDictionary<string, HubCallerContext> _open = new();

    public void Add(HubCallerContext connection) => _open[connection.ConnectionId] = connection;

    public void Remove(HubCallerContext connection) => _open.TryRemove(connection.ConnectionId, out _);

    public bool IsConnected(Guid userId) =>
        _open.Values.Any(c => c.User?.FindFirstValue(ClaimTypes.NameIdentifier) == userId.ToString());

    /// <summary>Everyone with a connection open right now.</summary>
    public IReadOnlyCollection<Guid> Connected() =>
        _open.Values
            .Select(c => Guid.TryParse(c.User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .ToHashSet();

    public void Disconnect(Guid userId)
    {
        foreach (var connection in _open.Values)
        {
            if (connection.User?.FindFirstValue(ClaimTypes.NameIdentifier) == userId.ToString())
            {
                connection.Abort();
            }
        }
    }
}

internal sealed class HubVillageNotifier(IHubContext<GameHub> hub) : IVillageNotifier
{
    public Task VillageChangedAsync(Guid ownerId, Guid villageId, CancellationToken cancellationToken) =>
        hub.Clients.User(ownerId.ToString()).SendAsync(GameHub.VillageChanged, villageId, cancellationToken);

    public Task MessageReceivedAsync(Guid userId, CancellationToken cancellationToken) =>
        hub.Clients.User(userId.ToString()).SendAsync(GameHub.MessageReceived, cancellationToken);

    public Task ClanChangedAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        userIds.Count == 0
            ? Task.CompletedTask
            : hub.Clients.Users(userIds.Select(id => id.ToString())).SendAsync(GameHub.ClanChanged, cancellationToken);
}

public static class Realtime
{
    public static IServiceCollection AddRealtime(this IServiceCollection services)
    {
        services.AddSignalR();
        services.AddSingleton<PlayerConnections>();
        services.AddSingleton<IVillageNotifier, HubVillageNotifier>();
        return services;
    }

    /// <summary>
    /// A WebSocket handshake carries cookies but no CSRF header, so the hub is protected by refusing
    /// pages of other origins.
    /// </summary>
    public static IApplicationBuilder UseHubOriginCheck(this IApplicationBuilder app, string? publicUrl) =>
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/hubs")
                && context.Request.Headers.Origin is [{ } origin]
                && !SameOrigin(origin, $"{context.Request.Scheme}://{context.Request.Host}")
                && !SameOrigin(origin, publicUrl))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            await next(context);
        });

    private static bool SameOrigin(string origin, string? url) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var left)
        && Uri.TryCreate(url, UriKind.Absolute, out var right)
        && Uri.Compare(left, right, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;
}
