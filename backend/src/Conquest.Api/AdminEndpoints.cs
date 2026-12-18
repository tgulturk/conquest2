using Conquest.Domain.Villages;
using Conquest.Application;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Conquest.Api;

public sealed record AdminLoginRequest(string UserName, string Password);
public sealed record BanRequest(string? Reason);
public sealed record SetResourcesRequest(double Wood, double Clay, double Iron);
public sealed record SetUnitsRequest(int[] Units);
public sealed record SetBuildingsRequest(AdminBuilding[] Buildings);
public sealed record SetSpeedRequest(double Speed);
public sealed record BotSettingsRequest(bool Challenge, bool Decoys);
public sealed record TrustedRequest(bool Trusted);
public sealed record ExchangeRequest(bool Enabled, int Distance, double Rate, int Minimum);

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdmin(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/catalkopru/login", async Task<Results<NoContent, JsonHttpResult<ErrorResponse>>> (
            AdminLoginRequest request, HttpContext context, ILogger<AdminLog> logger) =>
        {
            var signedIn = await AdminSecurity.SignInAsync(context, request.UserName ?? "", request.Password ?? "");
            logger.LogInformation("Admin sign-in from {IpAddress}, succeeded: {Succeeded}", Address(context), signedIn);

            return signedIn
                ? TypedResults.NoContent()
                : TypedResults.Json(
                    new ErrorResponse(["InvalidCredentials"]), statusCode: StatusCodes.Status401Unauthorized);
        }).RequireRateLimiting(RateLimiting.AuthPolicy).Produces<ErrorResponse>(StatusCodes.Status401Unauthorized);

        var admin = app.MapGroup("/api/catalkopru").RequireAuthorization(AdminSecurity.Policy);

        // A CSRF token belongs to who asked for it, so the panel cannot use the one from /api/auth/csrf.
        admin.MapGet("/csrf", (IAntiforgery antiforgery, HttpContext context) =>
            TypedResults.Ok(new CsrfResponse(antiforgery.GetAndStoreTokens(context).RequestToken!)));

        admin.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(AdminSecurity.Scheme);
            return TypedResults.NoContent();
        });

        admin.MapGet("/players", async (
            IAdminService players, PlayerConnections connections, CancellationToken ct, string? search, int page = 1,
            string? sort = null, bool desc = false) =>
        {
            var order = Enum.TryParse<AdminPlayerSort>(sort, ignoreCase: true, out var chosen) ? chosen : AdminPlayerSort.Name;
            var found = await players.PlayersAsync(search, page, order, desc, connections.Connected(), ct);
            return TypedResults.Ok(found with
            {
                Players = found.Players.Select(p => p with { Online = connections.IsConnected(p.Id) }).ToList(),
            });
        });

        admin.MapGet("/bot-settings", async (IAdminService settings) => TypedResults.Ok(await settings.BotSettingsAsync()));

        admin.MapPost("/bot-settings", async (
            BotSettingsRequest request, IAdminService settings, HttpContext context, ILogger<AdminLog> logger,
            CancellationToken ct) =>
        {
            await settings.SetBotSettingsAsync(new AdminBotSettings(request.Challenge, request.Decoys), ct);
            logger.LogInformation(
                "Admin at {IpAddress} set the challenge to {Challenge} and the decoys to {Decoys}",
                Address(context), request.Challenge, request.Decoys);
            return TypedResults.NoContent();
        });

        admin.MapGet("/bots", async (IBotSignalService bots, CancellationToken ct, int page = 1) =>
            TypedResults.Ok(await bots.BotsAsync(page, ct)));

        admin.MapPost("/bots/{id:guid}/trusted", async Task<Results<NoContent, NotFound>> (
            Guid id, TrustedRequest request, IBotSignalService bots, HttpContext context, ILogger<AdminLog> logger,
            CancellationToken ct) =>
        {
            if (await bots.BotAsync(id, ct) is null)
            {
                return TypedResults.NotFound();
            }

            await bots.SetTrustedAsync(id, request.Trusted, ct);
            logger.LogInformation(
                "Admin at {IpAddress} set player {PlayerId} trusted to {Trusted}", Address(context), id, request.Trusted);
            return TypedResults.NoContent();
        });

        admin.MapGet("/bots/{id:guid}", async Task<Results<Ok<AdminBotDetail>, NotFound>> (
            Guid id, IBotSignalService bots, CancellationToken ct) =>
            await bots.BotAsync(id, ct) is { } bot ? TypedResults.Ok(bot) : TypedResults.NotFound());

        admin.MapGet("/players/{id:guid}", async Task<Results<Ok<AdminPlayerDetail>, NotFound>> (
            Guid id, IAdminService players, PlayerConnections connections, CancellationToken ct) =>
            await players.PlayerAsync(id, ct) is { } player
                ? TypedResults.Ok(player with { Player = player.Player with { Online = connections.IsConnected(id) } })
                : TypedResults.NotFound());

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

        admin.MapGet("/reports", async Task<Results<Ok<AdminReportPage>, BadRequest<ErrorResponse>>> (
            IAdminService reports, CancellationToken ct, string? kind, string? player, int page = 1) =>
        {
            AdminReportKind? wanted = null;
            if (!string.IsNullOrEmpty(kind))
            {
                if (!Enum.GetNames<AdminReportKind>().Contains(kind))
                {
                    return TypedResults.BadRequest(new ErrorResponse(["InvalidKind"]));
                }

                wanted = Enum.Parse<AdminReportKind>(kind);
            }

            return TypedResults.Ok(await reports.ReportsAsync(wanted, player, page, ct));
        });

        admin.MapPost("/villages/{id:guid}/resources", async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            Guid id, SetResourcesRequest request, IVillageService villages,
            HttpContext context, ILogger<AdminLog> logger, CancellationToken ct) =>
        {
            var wanted = new AdminResources(request.Wood, request.Clay, request.Iron);
            var (error, old) = await villages.SetResourcesAsync(id, wanted, ct);
            if (error is not null)
            {
                return Refused(error);
            }

            logger.LogInformation(
                "Admin at {IpAddress} set resources of village {VillageId} from {@Old} to {@New}",
                Address(context), id, old, wanted);
            return TypedResults.NoContent();
        });

        admin.MapPost("/villages/{id:guid}/units", async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            Guid id, SetUnitsRequest request, IVillageService villages,
            HttpContext context, ILogger<AdminLog> logger, CancellationToken ct) =>
        {
            var (error, old) = await villages.SetUnitsAsync(id, request.Units, ct);
            if (error is not null)
            {
                return Refused(error);
            }

            logger.LogInformation(
                "Admin at {IpAddress} set troops at home in village {VillageId} from {Old} to {New}",
                Address(context), id, old, request.Units);
            return TypedResults.NoContent();
        });

        admin.MapPost("/villages/{id:guid}/buildings", async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            Guid id, SetBuildingsRequest request, IVillageService villages,
            HttpContext context, ILogger<AdminLog> logger, CancellationToken ct) =>
        {
            var (error, old) = await villages.SetBuildingsAsync(id, request.Buildings, ct);
            if (error is not null)
            {
                return Refused(error);
            }

            logger.LogInformation(
                "Admin at {IpAddress} set building levels of village {VillageId} from {@Old} to {@New}",
                Address(context), id, old, request.Buildings);
            return TypedResults.NoContent();
        });

        admin.MapPost("/villages/{id:guid}/construction/{orderId:long}/finish",
            async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            Guid id, long orderId, IVillageService villages, TimeProvider time,
            HttpContext context, ILogger<AdminLog> logger, CancellationToken ct) =>
        {
            var (error, old) = await villages.FinishConstructionAsync(id, orderId, ct);
            if (error is not null)
            {
                return Refused(error);
            }

            logger.LogInformation(
                "Admin at {IpAddress} finished construction {@Old} in village {VillageId}, due now: {New}",
                Address(context), old, id, time.GetUtcNow());
            return TypedResults.NoContent();
        });

        admin.MapPost("/villages/{id:guid}/training/{orderId:long}/finish",
            async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            Guid id, long orderId, IVillageService villages,
            HttpContext context, ILogger<AdminLog> logger, CancellationToken ct) =>
        {
            var (error, old) = await villages.FinishTrainingAsync(id, orderId, ct);
            if (error is not null)
            {
                return Refused(error);
            }

            logger.LogInformation(
                "Admin at {IpAddress} finished training {@Old} in village {VillageId}, units left: 0",
                Address(context), old, id);
            return TypedResults.NoContent();
        });

        admin.MapPost("/villages/{id:guid}/research/{orderId:long}/finish",
            async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            Guid id, long orderId, IVillageService villages, TimeProvider time,
            HttpContext context, ILogger<AdminLog> logger, CancellationToken ct) =>
        {
            var (error, old) = await villages.FinishResearchAsync(id, orderId, ct);
            if (error is not null)
            {
                return Refused(error);
            }

            logger.LogInformation(
                "Admin at {IpAddress} finished research {@Old} in village {VillageId}, due now: {New}",
                Address(context), old, id, time.GetUtcNow());
            return TypedResults.NoContent();
        });

        admin.MapPost("/movements/{id:long}/arrive", async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            long id, IAdminService movements, TimeProvider time,
            HttpContext context, ILogger<AdminLog> logger, CancellationToken ct) =>
        {
            var (error, old) = await movements.ArriveNowAsync(id, ct);
            if (error is not null)
            {
                return Refused(error);
            }

            logger.LogInformation(
                "Admin at {IpAddress} hurried movement {MovementId}, was {@Old}, due now: {New}",
                Address(context), id, old, time.GetUtcNow());
            return TypedResults.NoContent();
        });

        admin.MapGet("/feedback", async (IAdminService feedback, CancellationToken ct, int page = 1) =>
            TypedResults.Ok(await feedback.FeedbackAsync(page, ct)));

        admin.MapGet("/world", async (IAdminService world, CancellationToken ct) =>
            TypedResults.Ok(await world.WorldAsync(ct)));

        admin.MapPost("/world/speed", async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            SetSpeedRequest request, IAdminService world,
            HttpContext context, ILogger<AdminLog> logger, CancellationToken ct) =>
        {
            var (error, old) = await world.SetSpeedAsync(request.Speed, ct);
            if (error is not null)
            {
                return Refused(error);
            }

            logger.LogInformation(
                "Admin at {IpAddress} set the world speed from {Old} to {New}",
                Address(context), old!.Speed, request.Speed);
            return TypedResults.NoContent();
        });

        admin.MapPost("/world/exchange", async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            ExchangeRequest request, IAdminService world,
            HttpContext context, ILogger<AdminLog> logger, CancellationToken ct) =>
        {
            var error = await world.SetExchangeAsync(
                new ExchangeSettings(request.Enabled, request.Distance, request.Rate, request.Minimum), ct);
            if (error is not null)
            {
                return Refused(error);
            }

            logger.LogInformation(
                "Admin at {IpAddress} set the trade ministry to enabled {Enabled}, {Distance} fields, rate {Rate}, minimum {Minimum}",
                Address(context), request.Enabled, request.Distance, request.Rate, request.Minimum);
            return TypedResults.NoContent();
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

        admin.MapPost("/players/{id:guid}/logout", async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            Guid id, IAdminService players, PlayerConnections connections,
            HttpContext context, ILogger<AdminLog> logger) =>
        {
            var result = await players.SignOutAsync(id);
            if (!result.Succeeded)
            {
                return Refused(result);
            }

            connections.Disconnect(id);
            logger.LogInformation("Admin at {IpAddress} signed out player {PlayerId}", Address(context), id);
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

    private static Results<NoContent, NotFound, BadRequest<ErrorResponse>> Refused(string error) =>
        error == "NotFound" ? TypedResults.NotFound() : TypedResults.BadRequest(new ErrorResponse([error]));

    private static Results<NoContent, NotFound, BadRequest<ErrorResponse>> Refused(AccountResult result) =>
        result.Errors.Contains("NotFound")
            ? TypedResults.NotFound()
            : TypedResults.BadRequest(new ErrorResponse(result.Errors));

    private static string Address(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

/// <summary>Names the log category of everything done through the panel.</summary>
public sealed class AdminLog;
