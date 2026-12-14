using System.Security.Claims;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Villages;

namespace Conquest.Api;

public sealed record BuildingResponse(int Id, int Level);

public sealed record VillageResponse(
    Guid Id,
    string Name,
    int X,
    int Y,
    int Loyalty,
    int Points,
    int Wood,
    int Clay,
    int Iron,
    int Capacity,
    IReadOnlyList<BuildingResponse> Buildings);

public static class VillageEndpoints
{
    public static IEndpointRouteBuilder MapVillages(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/villages", async (ClaimsPrincipal user, IVillageQueries villages, CancellationToken ct) =>
        {
            var userId = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var owned = await villages.OwnedByAsync(userId, ct);
            return TypedResults.Ok(owned.Select(ToResponse).ToList());
        }).RequireAuthorization();

        return app;
    }

    private static VillageResponse ToResponse(Village village) => new(
        village.Id,
        village.Name,
        village.X,
        village.Y,
        village.Loyalty,
        village.Points,
        (int)village.Wood,
        (int)village.Clay,
        (int)village.Iron,
        GameRules.ResourceCapacity(village.LevelOf(BuildingIds.Warehouse)),
        village.Buildings.Select(b => new BuildingResponse(b.BuildingId, b.Level)).ToList());
}
