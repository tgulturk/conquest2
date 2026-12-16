using System.Security.Claims;
using Conquest.Application;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Conquest.Api;

public sealed record IdsRequest(long[] Ids);
public sealed record MessageRequest(string To, string Subject, string Body);
public sealed record AboutRequest(string About);
public sealed record FeedbackRequest(string Kind, string Body);
public sealed record AvatarRequest(byte[] Image);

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

        api.MapGet("/players/{name}/avatar", async Task<Results<FileContentHttpResult, NotFound>> (
            string name, HttpContext context, IPlayerService players, CancellationToken ct) =>
        {
            if (await players.AvatarAsync(name, ct) is not { } avatar)
            {
                return TypedResults.NotFound();
            }

            // The client puts the picture's version in the address, so a new upload is a new address.
            context.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return TypedResults.File(avatar.Data, avatar.ContentType);
        });

        api.MapGet("/profile", async (ClaimsPrincipal user, IPlayerService players, CancellationToken ct) =>
            TypedResults.Ok(await players.OwnProfileAsync(VillageEndpoints.UserId(user), ct)));

        api.MapPut("/profile/about", async Task<Results<NoContent, BadRequest<ErrorResponse>>> (
            AboutRequest request, ClaimsPrincipal user, IPlayerService players, CancellationToken ct) =>
        {
            var error = await players.SetAboutAsync(VillageEndpoints.UserId(user), request.About ?? "", ct);
            return error is null ? TypedResults.NoContent() : TypedResults.BadRequest(new ErrorResponse([error]));
        });

        api.MapPut("/profile/avatar", async Task<Results<NoContent, BadRequest<ErrorResponse>>> (
            AvatarRequest request, ClaimsPrincipal user, IPlayerService players, CancellationToken ct) =>
        {
            var error = await players.SetAvatarAsync(VillageEndpoints.UserId(user), request.Image ?? [], ct);
            return error is null ? TypedResults.NoContent() : TypedResults.BadRequest(new ErrorResponse([error]));
        });

        api.MapDelete("/profile/avatar", async (ClaimsPrincipal user, IPlayerService players, CancellationToken ct) =>
        {
            await players.SetAvatarAsync(VillageEndpoints.UserId(user), null, ct);
            return TypedResults.NoContent();
        });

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

        api.MapPost("/feedback", async Task<Results<NoContent, BadRequest<ErrorResponse>>> (
            FeedbackRequest request, ClaimsPrincipal user, IPlayerService players, CancellationToken ct) =>
        {
            var error = await players.SendFeedbackAsync(
                VillageEndpoints.UserId(user), request.Kind ?? "", request.Body ?? "", ct);
            return error is null ? TypedResults.NoContent() : TypedResults.BadRequest(new ErrorResponse([error]));
        }).RequireRateLimiting(RateLimiting.FeedbackPolicy);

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
