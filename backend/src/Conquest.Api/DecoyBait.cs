using System.Collections.Concurrent;
using System.Security.Claims;
using Conquest.Application;
using Conquest.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Conquest.Api;

/// <summary>
/// Puts bait in the village list for programs that play by reading the API and not the screen, and notes who
/// takes it. The page takes the bait out again before it draws anything (see getVillages in the frontend), so a
/// person never sees it. Off until the admin turns it on in the panel: do that only once the page that filters it is
/// what players have, or they would see a made-up attack too.
/// </summary>
public sealed class DecoyBait(IRuntimeSettings settings, IRequestSampler sampler, TimeProvider time)
{
    private const int RememberedWindows = 10_000;

    // One note per player and window, however often the list is fetched.
    private readonly ConcurrentDictionary<(Guid, long, SampleKind), byte> _noted = new();

    public bool Enabled => settings.DecoysEnabled;

    public IReadOnlyList<VillageResponse> Apply(Guid player, IReadOnlyList<VillageResponse> villages)
    {
        if (!Enabled || villages.Count == 0)
        {
            return villages;
        }

        var now = time.GetUtcNow();
        var result = villages.ToList();

        // The real stock goes along in Stock, which the page puts back. The told one is full, as a program
        // would read it as: enough for anything.
        if (Decoys.ResourcesInflated(player, now))
        {
            for (var i = 0; i < result.Count; i++)
            {
                var village = result[i];
                var told = village.Capacity * 0.9;
                result[i] = village with
                {
                    Resources = new ResourcesResponse(
                        Math.Max(village.Resources.Wood, told),
                        Math.Max(village.Resources.Clay, told),
                        Math.Max(village.Resources.Iron, told)),
                    Stock = village.Resources,
                };
            }

            Note(player, now, SampleKind.DecoyOffered, "stock", (long)(now.ToUnixTimeSeconds() / Decoys.Slot.TotalSeconds));
        }

        if (Decoys.ActiveAttack(player, now) is { } attack)
        {
            // On the first village only, as an attack would be on one.
            var first = result[0];
            result[0] = first with
            {
                Movements =
                [
                    .. first.Movements,
                    new MovementResponse(
                        attack.Id, nameof(MovementKind.Incoming), attack.Village, attack.X, attack.Y,
                        null, null, attack.SecondsLeft, 0, false),
                ],
            };

            Note(player, now, SampleKind.DecoyShown, $"{attack.X}|{attack.Y}", attack.Slot);
        }

        return result;
    }

    internal void Note(Guid player, DateTimeOffset now, SampleKind kind, string what, long window)
    {
        if (_noted.Count > RememberedWindows)
        {
            _noted.Clear();
        }

        if (_noted.TryAdd((player, window, kind), 0))
        {
            sampler.Enqueue(new RequestSample(player, now, kind, "GET", $"decoy:{what}", null, null, true, false));
        }
    }

    /// <summary>Notes it when a request aims at a place only a made-up attack came from.</summary>
    internal void Takes(Guid player, DateTimeOffset now, string method, int x, int y)
    {
        if (Enabled && Decoys.RecentPlaces(player, now).Contains((x, y)))
        {
            sampler.Enqueue(new RequestSample(
                player, now, SampleKind.DecoyTargeted, method, $"decoy:aimed {x}|{y}", null, null, true, false));
        }
    }

    internal bool Inflated(Guid player, DateTimeOffset now) => Enabled && Decoys.ResourcesInflated(player, now);

    internal void Tripped(Guid player, DateTimeOffset now, string path) =>
        sampler.Enqueue(new RequestSample(player, now, SampleKind.DecoyResources, "POST", path, null, null, true, false));
}

/// <summary>
/// On the village endpoints: sees armies and goods sent to a place the bait came from, and payments the told
/// stock seemed to cover but the real one did not. The page's buttons go by the real stock, so a person
/// can hardly cause the second.
/// </summary>
public sealed class DecoyFilter(DecoyBait bait, TimeProvider time) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var safe = HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method);

        if (!bait.Enabled || safe || !Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var player))
        {
            return await next(context);
        }

        var now = time.GetUtcNow();
        foreach (var argument in context.Arguments)
        {
            switch (argument)
            {
                case AttackRequest a:
                    bait.Takes(player, now, http.Request.Method, a.X, a.Y);
                    break;
                case SupportRequest s:
                    bait.Takes(player, now, http.Request.Method, s.X, s.Y);
                    break;
                case TradeRequest t:
                    bait.Takes(player, now, http.Request.Method, t.X, t.Y);
                    break;
            }
        }

        var result = await next(context);

        // A route that can answer in several ways returns them wrapped.
        var answer = result is INestedHttpResult nested ? nested.Result : result;

        if (bait.Inflated(player, now)
            && answer is IValueHttpResult { Value: ErrorResponse { Errors: var errors } }
            && errors.Contains("NotEnoughResources"))
        {
            bait.Tripped(player, now, $"decoy:paid {http.Request.Path}");
        }

        return result;
    }
}
