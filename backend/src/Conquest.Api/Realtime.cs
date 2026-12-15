using Conquest.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Conquest.Api;

/// <summary>Server to client only: clients are told what to fetch again, and send nothing.</summary>
[Authorize]
public sealed class GameHub : Hub
{
    public const string Path = "/hubs/game";
    public const string VillageChanged = "villageChanged";
    public const string MessageReceived = "messageReceived";
    public const string ClanChanged = "clanChanged";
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
