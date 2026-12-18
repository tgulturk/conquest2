using System.Collections.Concurrent;
using System.Security.Claims;
using Conquest.Application;
using Microsoft.AspNetCore.DataProtection;

namespace Conquest.Api;

/// <summary>
/// Decides when a player has to prove they are at the screen before sending an attack: when the day's record
/// looks like a program's, or after half an hour of playing without a stop. Only while Turnstile is on. A
/// player who plays a short while and looks like a person never meets it.
/// </summary>
public sealed class ChallengeGate(
    TurnstileVerifier turnstile, IRuntimeSettings settings, IServiceScopeFactory scopes, IConfiguration configuration,
    TimeProvider time)
{
    public const string Required = "ChallengeRequired";

    private const int Remembered = 10_000;

    private readonly int _suspicious = configuration.GetValue("Challenge:SuspiciousScore", 30);
    private readonly TimeSpan _suspectEvery = TimeSpan.FromMinutes(configuration.GetValue("Challenge:SuspectMinutes", 10));
    private readonly TimeSpan _everyone = TimeSpan.FromMinutes(configuration.GetValue("Challenge:LongSessionMinutes", 30));

    /// <summary>A break this long ends a session; the next request starts a new one.</summary>
    private readonly TimeSpan _break = TimeSpan.FromMinutes(configuration.GetValue("Challenge:BreakMinutes", 15));

    private readonly TimeSpan _scoreFor = TimeSpan.FromMinutes(3);
    private readonly ConcurrentDictionary<Guid, State> _players = new();

    private sealed class State
    {
        public DateTimeOffset SessionStart;
        public DateTimeOffset LastSeen;
        public DateTimeOffset LastPassed;
        public int Score;
        public DateTimeOffset ScoredAt;
    }

    /// <summary>
    /// Needs Turnstile, and the switch in the admin panel (on until it is turned off; Challenge:Enabled sets where
    /// it starts). Login and registration are not affected.
    /// </summary>
    public bool Enabled => turnstile.Enabled && settings.ChallengeEnabled;

    /// <summary>Called on every request of a signed-in player; tells the session from the breaks between.</summary>
    public void Touch(Guid player)
    {
        // Keeps count while the switch is off too, so that turning it on finds the sessions as they are.
        if (!turnstile.Enabled)
        {
            return;
        }

        var now = time.GetUtcNow();
        if (_players.Count > Remembered)
        {
            _players.Clear();
        }

        var state = _players.GetOrAdd(player, _ => new State { SessionStart = now });
        lock (state)
        {
            if (now - state.LastSeen > _break)
            {
                state.SessionStart = now;
            }

            state.LastSeen = now;
        }
    }

    /// <param name="proved">Whether the request carries the cookie the last pass gave. Without it the pass does not count,
    /// so that a program that only has the sign-in cookie cannot ride on a pass the player made in the browser.</param>
    public async Task<bool> NeededAsync(Guid player, bool proved, CancellationToken cancellationToken)
    {
        if (!Enabled)
        {
            return false;
        }

        var now = time.GetUtcNow();
        var state = _players.GetOrAdd(player, _ => new State { SessionStart = now, LastSeen = now });
        bool refresh;
        lock (state)
        {
            refresh = now - state.ScoredAt > _scoreFor;
            if (refresh)
            {
                state.ScoredAt = now;
            }
        }

        if (refresh)
        {
            await using var scope = scopes.CreateAsyncScope();
            var score = await scope.ServiceProvider.GetRequiredService<IBotSignalService>()
                .ScoreAsync(player, cancellationToken);
            lock (state)
            {
                state.Score = score;
            }
        }

        lock (state)
        {
            var sincePass = proved ? now - state.LastPassed : TimeSpan.MaxValue;
            if (state.Score >= _suspicious && sincePass > _suspectEvery)
            {
                return true;
            }

            return now - state.SessionStart >= _everyone && sincePass > _everyone;
        }
    }

    public void Passed(Guid player) =>
        _players.GetOrAdd(player, _ => new State { SessionStart = time.GetUtcNow() }).LastPassed = time.GetUtcNow();
}

/// <summary>Holds an attack back with ChallengeRequired until the player has passed the challenge.</summary>
public sealed class ChallengeFilter(ChallengeGate gate, IDataProtectionProvider protection) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;

        if (Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var player)
            && await gate.NeededAsync(player, ChallengeEndpoints.HoldsPass(http, protection, player), http.RequestAborted))
        {
            return TypedResults.Json(
                new ErrorResponse([ChallengeGate.Required]), statusCode: StatusCodes.Status428PreconditionRequired);
        }

        return await next(context);
    }
}

public static class ChallengeEndpoints
{
    private const string PassCookie = "challenge_pass";
    private const string Purpose = "Conquest.ChallengePass";

    /// <summary>The cookie given at a pass: the player it was given to, signed and sealed by the server.</summary>
    internal static bool HoldsPass(HttpContext http, IDataProtectionProvider protection, Guid player)
    {
        if (!http.Request.Cookies.TryGetValue(PassCookie, out var value) || string.IsNullOrEmpty(value))
        {
            return false;
        }

        try
        {
            return protection.CreateProtector(Purpose).Unprotect(value) == player.ToString();
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return false;
        }
    }

    public static IEndpointRouteBuilder MapChallenge(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/challenge", async (
            HttpContext context, TurnstileVerifier turnstile, ChallengeGate gate, IDataProtectionProvider protection,
            CancellationToken ct) =>
        {
            var token = context.Request.Headers[TurnstileVerifier.Header].ToString();
            if (!await turnstile.VerifyAsync(token, context.Connection.RemoteIpAddress?.ToString(), ct))
            {
                return Results.Json(new ErrorResponse(["TurnstileFailed"]), statusCode: StatusCodes.Status400BadRequest);
            }

            var player = Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            gate.Passed(player);
            context.Response.Cookies.Append(PassCookie, protection.CreateProtector(Purpose).Protect(player.ToString()), new CookieOptions
            {
                HttpOnly = true,
                Secure = context.Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                MaxAge = TimeSpan.FromDays(1),
            });
            return Results.NoContent();
        }).RequireAuthorization().RequireRateLimiting(RateLimiting.AuthPolicy);

        return app;
    }
}
