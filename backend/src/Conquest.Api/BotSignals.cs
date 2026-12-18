using System.Security.Claims;
using System.Text.RegularExpressions;
using Conquest.Application;
using Conquest.Domain;

namespace Conquest.Api;

/// <summary>
/// Notes what signed-in players ask of the API, so that the admin panel can tell the ones who play from
/// the ones a program plays for. Nothing here refuses a player; it only watches.
/// </summary>
public static partial class BotSignals
{
    public const string BeatPath = "/api/telemetry/beat";

    /// <summary>
    /// Addresses no page of the game ever calls. Someone who asks for them read the API's address list
    /// or guessed, which a person playing in the browser never does.
    /// </summary>
    private static readonly string[] Decoys =
    [
        "/api/players/export",
        "/api/villages/all",
        "/api/map/full",
        "/api/accounts/list",
    ];

    [GeneratedRegex(
        "python|aiohttp|httpx|requests|curl|wget|go-http|okhttp|java/|axios|node-fetch|undici|libwww|scrapy|postman|insomnia|bot",
        RegexOptions.IgnoreCase)]
    private static partial Regex ScriptAgents();

    /// <summary>Goes after authentication.</summary>
    public static IApplicationBuilder UseBotSignals(this WebApplication app) =>
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            var decoy = Decoys.Any(d => path.Equals(d, StringComparison.OrdinalIgnoreCase));

            if (path.StartsWithSegments("/api")
                && !path.StartsWithSegments("/api/catalkopru")
                && Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var player))
            {
                var kind = decoy ? SampleKind.Honeypot
                    : path.Equals(BeatPath, StringComparison.OrdinalIgnoreCase) ? SampleKind.Beat
                    : HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)
                        ? SampleKind.Read
                        : SampleKind.Command;

                context.RequestServices.GetRequiredService<ChallengeGate>().Touch(player);

                var headers = context.Request.Headers;
                var agent = headers.UserAgent.ToString();

                context.RequestServices.GetRequiredService<IRequestSampler>().Enqueue(new RequestSample(
                    player,
                    context.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow(),
                    kind,
                    context.Request.Method,
                    path.Value ?? "",
                    context.Connection.RemoteIpAddress?.ToString(),
                    agent.Length == 0 ? null : agent,
                    LooksLikeBrowser(context.Request),
                    agent.Length == 0 || ScriptAgents().IsMatch(agent)));
            }

            if (decoy)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            await next(context);
        });

    /// <summary>
    /// What a browser sends from the game's own page and a script has to be told to copy: where the request
    /// came from, the language, and for a change the page's origin.
    /// </summary>
    private static bool LooksLikeBrowser(HttpRequest request)
    {
        var headers = request.Headers;
        var safe = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);

        return headers.SecFetchSite() is "same-origin" or "same-site"
            && headers.ContainsKey("Accept-Language")
            && (safe || headers.ContainsKey("Origin"));
    }

    private static string SecFetchSite(this IHeaderDictionary headers) => headers["Sec-Fetch-Site"].ToString();

    /// <summary>The page calls this once a minute while somebody is using it.</summary>
    public static IEndpointRouteBuilder MapTelemetry(this IEndpointRouteBuilder app)
    {
        app.MapPost(BeatPath, () => TypedResults.NoContent()).RequireAuthorization();
        return app;
    }
}
