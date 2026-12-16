using System.Security.Claims;
using Conquest.Application;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Conquest.Api;

public sealed record PushKeyResponse(string PublicKey);

public sealed record PushSubscribeRequest(string? Endpoint, string? P256dh, string? Auth, string[]? Muted = null);

/// <summary>The kinds of notification this browser has switched off.</summary>
public sealed record PushSubscriptionResponse(string[] Muted);

public sealed record PushUnsubscribeRequest(string? Endpoint);

public static class PushEndpoints
{
    private static readonly PushKinds[] Kinds =
        [PushKinds.Attack, PushKinds.Construction, PushKinds.Trade, PushKinds.Message, PushKinds.Support, PushKinds.Warehouse];

    public static void MapPush(this IEndpointRouteBuilder app)
    {
        var push = app.MapGroup("/api/push").RequireAuthorization();

        push.MapGet("/key", async (IPushService service, CancellationToken ct) =>
            TypedResults.Ok(new PushKeyResponse(await service.PublicKeyAsync(ct))));

        push.MapPut("/subscription", async Task<Results<Ok<PushSubscriptionResponse>, BadRequest<ErrorResponse>>> (
            PushSubscribeRequest request, ClaimsPrincipal user, IPushService service, CancellationToken ct) =>
        {
            PushKinds? muted = null;
            if (request.Muted is { } names)
            {
                muted = PushKinds.None;
                foreach (var name in names)
                {
                    if (!Kinds.Any(k => k.ToString() == name))
                    {
                        return TypedResults.BadRequest(new ErrorResponse(["InvalidSubscription"]));
                    }

                    muted |= Enum.Parse<PushKinds>(name);
                }
            }

            var (error, stored) = await service.SubscribeAsync(
                VillageEndpoints.UserId(user),
                new PushTarget(request.Endpoint ?? "", request.P256dh ?? "", request.Auth ?? ""),
                muted,
                ct);
            return error is null
                ? TypedResults.Ok(new PushSubscriptionResponse(
                    Kinds.Where(k => stored.HasFlag(k)).Select(k => k.ToString()).ToArray()))
                : TypedResults.BadRequest(new ErrorResponse([error]));
        });

        push.MapDelete("/subscription", async (
            [Microsoft.AspNetCore.Mvc.FromBody] PushUnsubscribeRequest request,
            ClaimsPrincipal user, IPushService service, CancellationToken ct) =>
        {
            await service.UnsubscribeAsync(VillageEndpoints.UserId(user), request.Endpoint ?? "", ct);
            return TypedResults.NoContent();
        });
    }
}
