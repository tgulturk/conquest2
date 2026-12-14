using Npgsql;

namespace Conquest.Api;

public sealed record HealthResponse(string Status, string Database);

public static class HealthEndpoint
{
    public static IEndpointRouteBuilder MapHealth(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/health", async (NpgsqlDataSource dataSource, ILogger<HealthResponse> logger, CancellationToken cancellationToken) =>
            {
                try
                {
                    await using var command = dataSource.CreateCommand("select 1");
                    await command.ExecuteScalarAsync(cancellationToken);
                    return Results.Ok(new HealthResponse("ok", "ok"));
                }
                catch (NpgsqlException exception)
                {
                    logger.LogError(exception, "Database health check failed");
                    return Results.Json(new HealthResponse("degraded", "unreachable"), statusCode: StatusCodes.Status503ServiceUnavailable);
                }
            })
            .WithName("GetHealth")
            .Produces<HealthResponse>()
            .Produces<HealthResponse>(StatusCodes.Status503ServiceUnavailable);

        return routes;
    }
}
