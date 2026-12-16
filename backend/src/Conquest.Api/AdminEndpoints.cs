using Conquest.Application;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Conquest.Api;

public sealed record AdminLoginRequest(string UserName, string Password);
public sealed record BanRequest(string? Reason);

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdmin(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/admin/login", async Task<Results<NoContent, JsonHttpResult<ErrorResponse>>> (
            AdminLoginRequest request, HttpContext context, ILogger<AdminLog> logger) =>
        {
            var signedIn = await AdminSecurity.SignInAsync(context, request.UserName ?? "", request.Password ?? "");
            logger.LogInformation("Admin sign-in from {IpAddress}, succeeded: {Succeeded}", Address(context), signedIn);

            return signedIn
                ? TypedResults.NoContent()
                : TypedResults.Json(
                    new ErrorResponse(["InvalidCredentials"]), statusCode: StatusCodes.Status401Unauthorized);
        }).RequireRateLimiting(RateLimiting.AuthPolicy).Produces<ErrorResponse>(StatusCodes.Status401Unauthorized);

        var admin = app.MapGroup("/api/admin").RequireAuthorization(AdminSecurity.Policy);

        // A CSRF token belongs to who asked for it, so the panel cannot use the one from /api/auth/csrf.
        admin.MapGet("/csrf", (IAntiforgery antiforgery, HttpContext context) =>
            TypedResults.Ok(new CsrfResponse(antiforgery.GetAndStoreTokens(context).RequestToken!)));

        admin.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(AdminSecurity.Scheme);
            return TypedResults.NoContent();
        });

        admin.MapGet("/players", async (IAdminService players, CancellationToken ct, string? search, int page = 1) =>
            TypedResults.Ok(await players.PlayersAsync(search, page, ct)));

        admin.MapGet("/players/{id:guid}", async Task<Results<Ok<AdminPlayerDetail>, NotFound>> (
            Guid id, IAdminService players, CancellationToken ct) =>
            await players.PlayerAsync(id, ct) is { } player ? TypedResults.Ok(player) : TypedResults.NotFound());

        admin.MapGet("/villages/{id:guid}", async Task<Results<Ok<AdminVillage>, NotFound>> (
            Guid id, IAdminService villages, CancellationToken ct) =>
            await villages.VillageAsync(id, ct) is { } village ? TypedResults.Ok(village) : TypedResults.NotFound());

        admin.MapGet("/movements", async Task<Results<Ok<AdminMovementPage>, BadRequest<ErrorResponse>>> (
            IAdminService movements, CancellationToken ct, string? kind, string? player, int page = 1) =>
        {
            AdminMovementKind? wanted = null;
            if (!string.IsNullOrEmpty(kind))
            {
                // By name only: TryParse would also take any number.
                if (!Enum.GetNames<AdminMovementKind>().Contains(kind))
                {
                    return TypedResults.BadRequest(new ErrorResponse(["InvalidKind"]));
                }

                wanted = Enum.Parse<AdminMovementKind>(kind);
            }

            return TypedResults.Ok(await movements.MovementsAsync(wanted, player, page, ct));
        });

        admin.MapPost("/players/{id:guid}/ban", async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            Guid id, BanRequest request, IAdminService players, PlayerConnections connections,
            HttpContext context, ILogger<AdminLog> logger) =>
        {
            var result = await players.BanAsync(id, request.Reason);
            if (!result.Succeeded)
            {
                return Refused(result);
            }

            connections.Disconnect(id);
            logger.LogInformation(
                "Admin at {IpAddress} banned player {PlayerId}, reason: {Reason}", Address(context), id, request.Reason);
            return TypedResults.NoContent();
        });

        admin.MapPost("/players/{id:guid}/unban", async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            Guid id, IAdminService players, HttpContext context, ILogger<AdminLog> logger) =>
        {
            var result = await players.UnbanAsync(id);
            if (!result.Succeeded)
            {
                return Refused(result);
            }

            logger.LogInformation("Admin at {IpAddress} unbanned player {PlayerId}", Address(context), id);
            return TypedResults.NoContent();
        });

        return app;
    }

    private static Results<NoContent, NotFound, BadRequest<ErrorResponse>> Refused(AccountResult result) =>
        result.Errors.Contains("NotFound")
            ? TypedResults.NotFound()
            : TypedResults.BadRequest(new ErrorResponse(result.Errors));

    private static string Address(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

/// <summary>Names the log category of everything done through the panel.</summary>
public sealed class AdminLog;
