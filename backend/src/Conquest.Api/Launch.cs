using System.Security.Cryptography;
using System.Text;

namespace Conquest.Api;

public sealed record LaunchResponse(DateTimeOffset? At, bool Open);

/// <summary>
/// Keeps the game closed until the time in "Launch:At". Until then nobody can register or sign in, and
/// a session from before the launch gets nothing either. Without the setting the game is open.
/// The admin panel, the health check and the launch time itself stay reachable.
/// With "Launch:PreviewKey" set, whoever opens /api/launch/preview?key=... gets a cookie that passes the gate, so the owners can test a closed game.
/// </summary>
public static class Launch
{
    public const string NotLaunched = "NotLaunched";

    public static IEndpointRouteBuilder MapLaunch(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/launch", (HttpContext context, IConfiguration configuration, TimeProvider time) =>
            {
                var at = At(configuration);
                return TypedResults.Ok(new LaunchResponse(at, IsOpen(at, time) || Previewing(context, configuration)));
            })
            .WithName("GetLaunch");

        app.MapGet("/api/launch/preview", (HttpContext context, IConfiguration configuration, string? key) =>
            {
                if (!Matches(configuration, key))
                {
                    return Results.NotFound();
                }

                context.Response.Cookies.Append(PreviewCookie, key!, new CookieOptions
                {
                    HttpOnly = true,
                    Secure = context.Request.IsHttps,
                    SameSite = SameSiteMode.Lax,
                    MaxAge = TimeSpan.FromHours(12),
                });
                return Results.Redirect("/");
            })
            .ExcludeFromDescription();

        return app;
    }

    public static IApplicationBuilder UseLaunchGate(this WebApplication app) =>
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            var game = path.StartsWithSegments("/api") || path.StartsWithSegments("/hubs");

            if (!game || Exempt(path)
                || IsOpen(At(app.Configuration), context.RequestServices.GetRequiredService<TimeProvider>())
                || Previewing(context, app.Configuration))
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
        || path == "/api/launch/preview"
        || path == "/api/health"
        || path == "/api/auth/csrf"
        || path == "/api/auth/logout";

    private const string PreviewCookie = "launch_preview";

    private static bool Previewing(HttpContext context, IConfiguration configuration) =>
        context.Request.Cookies.TryGetValue(PreviewCookie, out var key) && Matches(configuration, key);

    private static bool Matches(IConfiguration configuration, string? key)
    {
        var expected = configuration["Launch:PreviewKey"];
        return !string.IsNullOrEmpty(expected)
            && !string.IsNullOrEmpty(key)
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(key));
    }

    private static DateTimeOffset? At(IConfiguration configuration) =>
        configuration.GetValue<DateTimeOffset?>("Launch:At");

    private static bool IsOpen(DateTimeOffset? at, TimeProvider time) => at is not { } launch || time.GetUtcNow() >= launch;
}
