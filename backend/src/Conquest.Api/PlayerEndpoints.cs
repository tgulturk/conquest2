using System.Security.Claims;
using Conquest.Application;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Conquest.Api;

public sealed record IdsRequest(long[] Ids);
public sealed record MessageRequest(string To, string Subject, string Body);

public static class PlayerEndpoints
{
    public static IEndpointRouteBuilder MapPlayers(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/news", async (IPlayerService players, CancellationToken ct) =>
            TypedResults.Ok(await players.NewsAsync(ct)));

        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/rankings", async (IPlayerService players, CancellationToken ct) =>
            TypedResults.Ok(await players.RankingsAsync(ct)));

        api.MapGet("/players/{name}", async Task<Results<Ok<PlayerProfile>, NotFound>> (
            string name, IPlayerService players, CancellationToken ct) =>
            await players.ProfileAsync(name, ct) is { } profile ? TypedResults.Ok(profile) : TypedResults.NotFound());

        api.MapGet("/notices", async (ClaimsPrincipal user, IPlayerService players, CancellationToken ct) =>
            TypedResults.Ok(await players.NoticesAsync(VillageEndpoints.UserId(user), ct)));

        api.MapGet("/messages/{box}", async (
            Mailbox box, ClaimsPrincipal user, IPlayerService players, CancellationToken ct) =>
            TypedResults.Ok(await players.MessagesAsync(VillageEndpoints.UserId(user), box, ct)));

        api.MapPost("/messages", async Task<Results<NoContent, BadRequest<ErrorResponse>>> (
            MessageRequest request, ClaimsPrincipal user, IPlayerService players, CancellationToken ct) =>
        {
            var error = await players.SendMessageAsync(
                VillageEndpoints.UserId(user), request.To ?? "", request.Subject ?? "", request.Body ?? "", ct);
            return error is null ? TypedResults.NoContent() : TypedResults.BadRequest(new ErrorResponse([error]));
        }).RequireRateLimiting(RateLimiting.MessagePolicy);

        api.MapPost("/messages/read", async (
            IdsRequest request, ClaimsPrincipal user, IPlayerService players, CancellationToken ct) =>
        {
            await players.MarkMessagesReadAsync(VillageEndpoints.UserId(user), request.Ids ?? [], ct);
            return TypedResults.NoContent();
        });

        api.MapPost("/messages/restore", async (
            IdsRequest request, ClaimsPrincipal user, IPlayerService players, CancellationToken ct) =>
        {
            await players.RestoreMessagesAsync(VillageEndpoints.UserId(user), request.Ids ?? [], ct);
            return TypedResults.NoContent();
        });

        api.MapPost("/messages/{box}/delete", async (
            Mailbox box, IdsRequest request, ClaimsPrincipal user, IPlayerService players, CancellationToken ct) =>
        {
            await players.DeleteMessagesAsync(VillageEndpoints.UserId(user), box, request.Ids ?? [], ct);
            return TypedResults.NoContent();
        });

        return app;
    }
}
