namespace Conquest.Api;

public sealed record LaunchResponse(DateTimeOffset? At, bool Open);

/// <summary>
/// Keeps the game closed until the time in "Launch:At". Until then nobody can register or sign in, and
/// a session from before the launch gets nothing either. Without the setting the game is open.
/// The admin panel, the health check and the launch time itself stay reachable.
/// </summary>
public static class Launch
{
    public const string NotLaunched = "NotLaunched";

    public static IEndpointRouteBuilder MapLaunch(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/launch", (IConfiguration configuration, TimeProvider time) =>
            {
                var at = At(configuration);
                return TypedResults.Ok(new LaunchResponse(at, IsOpen(at, time)));
            })
            .WithName("GetLaunch");

        return app;
    }

    public static IApplicationBuilder UseLaunchGate(this WebApplication app) =>
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            var game = path.StartsWithSegments("/api") || path.StartsWithSegments("/hubs");

            if (!game || Exempt(path) || IsOpen(At(app.Configuration), context.RequestServices.GetRequiredService<TimeProvider>()))
            {
                await next(context);
                return;
            }

            // The page asks who is signed in on load. Nobody is, until the launch.
            context.Response.StatusCode = path == "/api/auth/me"
                ? StatusCodes.Status401Unauthorized
                : StatusCodes.Status403Forbidden;
            if (context.Response.StatusCode == StatusCodes.Status403Forbidden)
            {
                await context.Response.WriteAsJsonAsync(new ErrorResponse([NotLaunched]));
            }
        });

    private static bool Exempt(PathString path) =>
        path.StartsWithSegments("/api/catalkopru")
        || path == "/api/launch"
        || path == "/api/health"
        || path == "/api/auth/csrf"
        || path == "/api/auth/logout";

    private static DateTimeOffset? At(IConfiguration configuration) =>
        configuration.GetValue<DateTimeOffset?>("Launch:At");

    private static bool IsOpen(DateTimeOffset? at, TimeProvider time) => at is not { } launch || time.GetUtcNow() >= launch;
}
