using System.Security.Claims;
using Conquest.Application;
using Conquest.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Conquest.Api;

public sealed record CreateClanRequest(string Name, string Tag);
public sealed record DescriptionRequest(string Description);
public sealed record InviteRequest(string Player);
public sealed record RoleRequest(ClanRole Role);
public sealed record TransferRequest(Guid UserId);

/// <summary>Null is neutral.</summary>
public sealed record RelationRequest(Diplomacy? Kind);

public sealed record SayRequest(string Text);

public static class ClanEndpoints
{
    public static IEndpointRouteBuilder MapClans(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        var mine = api.MapGroup("/clans/mine");

        api.MapGet("/clans/mine", async Task<Results<Ok<ClanDetails>, NotFound>> (
            ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            await clans.MineAsync(UserId(user), ct) is { } clan ? TypedResults.Ok(clan) : TypedResults.NotFound());

        api.MapGet("/clans/{clanId:guid}", async Task<Results<Ok<ClanProfile>, NotFound>> (
            Guid clanId, IClanService clans, CancellationToken ct) =>
            await clans.ProfileAsync(clanId, ct) is { } clan ? TypedResults.Ok(clan) : TypedResults.NotFound());

        api.MapGet("/clan-rankings", async (IClanService clans, CancellationToken ct) =>
            TypedResults.Ok(await clans.RankingsAsync(ct)));

        api.MapGet("/invites", async (ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            TypedResults.Ok(await clans.InvitesAsync(UserId(user), ct)));

        api.MapPost("/clans", async (CreateClanRequest request, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.CreateAsync(UserId(user), request.Name ?? "", request.Tag ?? "", ct)));

        mine.MapPatch("/", async (DescriptionRequest request, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.DescribeAsync(UserId(user), request.Description ?? "", ct)));

        mine.MapDelete("/", async (ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.DisbandAsync(UserId(user), ct)));

        mine.MapPost("/invites", async (InviteRequest request, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.InviteAsync(UserId(user), request.Player ?? "", ct)));

        // Withdraws an invitation, or declines it.
        api.MapDelete("/invites/{inviteId:long}", async (
            long inviteId, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.RemoveInviteAsync(UserId(user), inviteId, ct)));

        api.MapPost("/invites/{inviteId:long}/accept", async (
            long inviteId, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.AcceptInviteAsync(UserId(user), inviteId, ct)));

        mine.MapPost("/leave", async (ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.LeaveAsync(UserId(user), ct)));

        mine.MapDelete("/members/{memberId:guid}", async (
            Guid memberId, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.KickAsync(UserId(user), memberId, ct)));

        mine.MapPut("/members/{memberId:guid}/role", async (
            Guid memberId, RoleRequest request, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.SetRoleAsync(UserId(user), memberId, request.Role, ct)));

        mine.MapPost("/transfer", async (TransferRequest request, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.TransferAsync(UserId(user), request.UserId, ct)));

        mine.MapPut("/relations/{clanId:guid}", async (
            Guid clanId, RelationRequest request, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.SetRelationAsync(UserId(user), clanId, request.Kind, ct)));

        mine.MapPost("/relations/{clanId:guid}/accept", async (
            Guid clanId, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.AcceptAllianceAsync(UserId(user), clanId, ct)));

        mine.MapGet("/chat", async Task<Results<Ok<ChatState>, NotFound>> (
            long? after, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            await clans.ChatAsync(UserId(user), after ?? 0, ct) is { } chat ? TypedResults.Ok(chat) : TypedResults.NotFound());

        mine.MapPost("/chat", async (SayRequest request, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.SayAsync(UserId(user), request.Text ?? "", ct))).RequireRateLimiting(RateLimiting.ChatPolicy);

        mine.MapDelete("/chat/{messageId:long}", async (
            long messageId, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.DeleteChatAsync(UserId(user), messageId, ct)));

        mine.MapPut("/chat/pin/{messageId:long}", async (
            long messageId, ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.PinChatAsync(UserId(user), messageId, ct)));

        mine.MapDelete("/chat/pin", async (ClaimsPrincipal user, IClanService clans, CancellationToken ct) =>
            ToResult(await clans.PinChatAsync(UserId(user), null, ct)));

        return app;
    }

    private static Guid UserId(ClaimsPrincipal user) => VillageEndpoints.UserId(user);

    private static Results<NoContent, NotFound<ErrorResponse>, BadRequest<ErrorResponse>> ToResult(string? error) =>
        error switch
        {
            null => TypedResults.NoContent(),
            "NotFound" => TypedResults.NotFound(new ErrorResponse([error])),
            _ => TypedResults.BadRequest(new ErrorResponse([error])),
        };
}
