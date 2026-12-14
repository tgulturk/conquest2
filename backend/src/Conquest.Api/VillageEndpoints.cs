using System.Security.Claims;
using Conquest.Application;
using Conquest.Domain.Villages;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Conquest.Api;

public sealed record ResourcesResponse(double Wood, double Clay, double Iron);
public sealed record RequirementResponse(int BuildingId, int Level);

/// <summary>Null when the building is at its top level.</summary>
public sealed record UpgradeResponse(int Level, ResourcesResponse Cost, int Seconds);

public sealed record BuildingResponse(
    int Id, int Level, UpgradeResponse? Next, IReadOnlyList<RequirementResponse> Missing);

public sealed record ConstructionResponse(long Id, int BuildingId, int Level, double SecondsLeft, bool Cancellable);

public sealed record VillageResponse(
    Guid Id,
    string Name,
    int X,
    int Y,
    int Loyalty,
    int Points,
    ResourcesResponse Resources,
    ResourcesResponse PerHour,
    int Capacity,
    int QueueSize,
    IReadOnlyList<ConstructionResponse> Queue,
    IReadOnlyList<BuildingResponse> Buildings);

public sealed record BuildRequest(int BuildingId);

public static class VillageEndpoints
{
    public static IEndpointRouteBuilder MapVillages(this IEndpointRouteBuilder app)
    {
        var villages = app.MapGroup("/api/villages").RequireAuthorization();

        villages.MapGet("", async (ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
        {
            var states = await service.OwnedByAsync(UserId(user), ct);
            return TypedResults.Ok(states.Select(ToResponse).ToList());
        });

        villages.MapPost("/{villageId:guid}/constructions", async (
            Guid villageId, BuildRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.BuildAsync(UserId(user), villageId, request.BuildingId, ct)));

        villages.MapDelete("/{villageId:guid}/constructions/{orderId:long}", async (
            Guid villageId, long orderId, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.CancelAsync(UserId(user), villageId, orderId, ct)));

        return app;
    }

    private static Guid UserId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static Results<NoContent, NotFound<ErrorResponse>, BadRequest<ErrorResponse>> ToResult(string? error) =>
        error switch
        {
            null => TypedResults.NoContent(),
            "NotFound" => TypedResults.NotFound(new ErrorResponse([error])),
            _ => TypedResults.BadRequest(new ErrorResponse([error])),
        };

    private static VillageResponse ToResponse(VillageState state)
    {
        var (village, queue, speed, now) = state;

        return new VillageResponse(
            village.Id,
            village.Name,
            village.X,
            village.Y,
            village.Loyalty,
            village.Points,
            new ResourcesResponse(village.Wood, village.Clay, village.Iron),
            ToResponse(village.HourlyProduction(speed)),
            village.Capacity,
            Village.MaxQueueLength,
            queue.Select(order => new ConstructionResponse(
                order.Id,
                order.BuildingId,
                order.TargetLevel,
                Math.Max(0, (order.DueAt - now).TotalSeconds),
                !queue.Any(other => other.BuildingId == order.BuildingId && other.TargetLevel > order.TargetLevel)))
                .ToList(),
            village.Buildings.Select(building => new BuildingResponse(
                building.BuildingId,
                building.Level,
                village.NextUpgrade(building.BuildingId, queue, speed) is { } next
                    ? new UpgradeResponse(next.Level, ToResponse(next.Cost), next.DurationSeconds)
                    : null,
                village.MissingRequirements(building.BuildingId)
                    .Select(r => new RequirementResponse(r.BuildingId, r.Level))
                    .ToList()))
                .ToList());
    }

    private static ResourcesResponse ToResponse(Conquest.Domain.ResourceAmounts amounts) =>
        new(amounts.Wood, amounts.Clay, amounts.Iron);
}
