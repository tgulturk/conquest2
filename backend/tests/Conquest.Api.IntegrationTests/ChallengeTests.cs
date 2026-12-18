using System.Net;
using System.Net.Http.Json;
using System.Text;
using Conquest.Api;
using Conquest.Application;
using Conquest.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conquest.Api.IntegrationTests;

public sealed class ChallengeTests : ConstructionTest
{
    /// <summary>Cloudflare, answering that every token is good but the one called "bad".</summary>
    private sealed class Approving : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var form = await request.Content!.ReadAsStringAsync(cancellationToken);
            var good = !form.Contains("response=bad");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($"{{\"success\":{good.ToString().ToLowerInvariant()}}}", Encoding.UTF8, "application/json"),
            };
        }
    }

    /// <summary>Gives every request the page's answer to Turnstile, as the page does for login and registration.</summary>
    private sealed class PageAnswers : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Request.Headers.TryAdd(TurnstileVerifier.Header, "token");
                return nextMiddleware(context);
            });
            next(app);
        };
    }

    private async Task<(HttpClient Client, VillageResponse Village)> Challenged(bool on = true, bool switchedOn = true)
    {
        if (on)
        {
            _factory = _factory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Turnstile:SiteKey", "site");
                builder.UseSetting("Turnstile:SecretKey", "secret");
                builder.UseSetting("Challenge:Enabled", switchedOn.ToString().ToLowerInvariant());
                builder.ConfigureTestServices(services =>
                {
                    services.AddHttpClient<TurnstileVerifier>().ConfigurePrimaryHttpMessageHandler(() => new Approving());
                    services.AddTransient<IStartupFilter, PageAnswers>();
                });
            });
        }

        return await Player("Deniz");
    }

    private static Task<HttpResponseMessage> Attack(HttpClient client, VillageResponse village) =>
        Post(client, $"/api/villages/{village.Id}/attacks", new AttackRequest(0, 0, new int[GameRules.Units.Count]));

    private static async Task<HttpResponseMessage> AdminPost(HttpClient admin, BotSettingsRequest body)
    {
        var token = (await admin.GetFromJsonAsync<CsrfResponse>("/api/catalkopru/csrf"))!.Token;
        return await Send(admin, HttpMethod.Post, "/api/catalkopru/bot-settings", JsonContent.Create(body), token);
    }

    private static async Task<HttpResponseMessage> Prove(HttpClient client)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/challenge");
        request.Headers.Add(CookieSecurity.CsrfHeader, await CsrfToken(client));
        request.Headers.Add(TurnstileVerifier.Header, "token");
        return await client.SendAsync(request);
    }

    /// <summary>Plays on for the time, a request every five minutes, so that it counts as one session.</summary>
    private async Task Play(HttpClient client, TimeSpan time)
    {
        for (var spent = TimeSpan.Zero; spent < time; spent += TimeSpan.FromMinutes(5))
        {
            Clock.Advance(TimeSpan.FromMinutes(5));
            await Succeeds(client.GetAsync("/api/villages"));
        }
    }

    private static async Task Required(Task<HttpResponseMessage> sending)
    {
        var response = await sending;
        Assert.Equal(HttpStatusCode.PreconditionRequired, response.StatusCode);
        Assert.Contains(ChallengeGate.Required, await response.Content.ReadAsStringAsync());
    }

    private static async Task NotRequired(Task<HttpResponseMessage> sending) =>
        Assert.NotEqual(HttpStatusCode.PreconditionRequired, (await sending).StatusCode);

    [Fact]
    public async Task A_pass_gives_a_cookie_and_a_program_without_it_is_asked_again()
    {
        var (client, village) = await Challenged();
        await Play(client, TimeSpan.FromMinutes(35));

        var proof = await Prove(client);
        Assert.Contains(proof.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith("challenge_pass=") && cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase));

        // The same sign-in, sent without the pass cookie.
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/villages/{village.Id}/constructions")
        {
            Content = JsonContent.Create(new BuildRequest(1)),
        };
        request.Headers.Add(CookieSecurity.CsrfHeader, await CsrfToken(client));
        var cookies = proof.RequestMessage!.Headers.TryGetValues("Cookie", out var sent) ? string.Join("; ", sent) : "";
        var bare = _factory.CreateClient(new() { HandleCookies = false });
        request.Headers.Add("Cookie", cookies);
        await Required(bare.SendAsync(request));
    }

    [Fact]
    public async Task Building_training_and_trading_ask_just_as_attacks_do()
    {
        var (client, village) = await Challenged();
        await Play(client, TimeSpan.FromMinutes(35));

        await Required(Post(client, $"/api/villages/{village.Id}/constructions", new BuildRequest(1)));
        await Required(Post(client, $"/api/villages/{village.Id}/trainings", new TrainRequest(0, 1)));
        await Required(Post(client, $"/api/villages/{village.Id}/trades", new TradeRequest(0, 0, 1, 0, 0)));

        await Succeeds(Prove(client));
        await NotRequired(Post(client, $"/api/villages/{village.Id}/constructions", new BuildRequest(1)));
    }

    [Fact]
    public async Task A_player_who_has_just_begun_and_looks_like_a_person_is_not_asked()
    {
        var (client, village) = await Challenged();
        await Succeeds(client.GetAsync("/api/villages"));

        await NotRequired(Attack(client, village));
    }

    [Fact]
    public async Task After_half_an_hour_of_playing_the_next_attack_asks_and_then_not_again_for_half_an_hour()
    {
        var (client, village) = await Challenged();
        await Play(client, TimeSpan.FromMinutes(35));

        await Required(Attack(client, village));
        await Succeeds(Prove(client));
        await NotRequired(Attack(client, village));

        await Play(client, TimeSpan.FromMinutes(20));
        await NotRequired(Attack(client, village));

        await Play(client, TimeSpan.FromMinutes(15));
        await Required(Attack(client, village));
    }

    [Fact]
    public async Task A_break_starts_the_half_hour_again()
    {
        var (client, village) = await Challenged();
        await Play(client, TimeSpan.FromMinutes(35));
        Clock.Advance(TimeSpan.FromHours(1));
        await Succeeds(client.GetAsync("/api/villages"));

        await NotRequired(Attack(client, village));
    }

    [Fact]
    public async Task A_player_the_record_calls_a_program_is_asked_at_once()
    {
        var (client, village) = await Challenged();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/villages/all")).StatusCode);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IBotSignalService>().FlushAsync(CancellationToken.None);
        }

        await Required(Attack(client, village));
        await Succeeds(Prove(client));
        await NotRequired(Attack(client, village));

        Clock.Advance(TimeSpan.FromMinutes(11));
        await Required(Attack(client, village));
    }

    [Fact]
    public async Task A_wrong_proof_changes_nothing()
    {
        var (client, village) = await Challenged();
        await Play(client, TimeSpan.FromMinutes(35));

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/challenge");
        request.Headers.Add(CookieSecurity.CsrfHeader, await CsrfToken(client));
        request.Headers.Add(TurnstileVerifier.Header, "bad");
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await Required(Attack(client, village));
    }

    [Fact]
    public async Task The_switch_turns_the_game_challenge_off_and_login_keeps_its_own()
    {
        var (client, village) = await Challenged(switchedOn: false);
        await Play(client, TimeSpan.FromMinutes(90));

        await NotRequired(Attack(client, village));
    }

    [Fact]
    public async Task The_admin_turns_the_challenge_off_and_on_in_the_panel_while_the_game_runs()
    {
        var (client, village) = await Challenged();
        var admin = _factory.CreateClient();
        await Succeeds(Post(admin, "/api/catalkopru/login", new AdminLoginRequest(AdminUserName, AdminPassword)));
        var settings = (await admin.GetFromJsonAsync<AdminBotSettings>("/api/catalkopru/bot-settings"))!;
        Assert.True(settings.Challenge);
        Assert.False(settings.Decoys);

        await Succeeds(AdminPost(admin, new BotSettingsRequest(false, false)));
        await Play(client, TimeSpan.FromMinutes(35));
        await NotRequired(Attack(client, village));

        await Succeeds(AdminPost(admin, new BotSettingsRequest(true, true)));
        await Required(Attack(client, village));

        Assert.True((await admin.GetFromJsonAsync<AdminBotSettings>("/api/catalkopru/bot-settings"))!.Decoys);
        await Db(async db =>
        {
            var rows = await db.AppSettings.ToDictionaryAsync(s => s.Key, s => s.Value);
            Assert.Equal("True", rows["Challenge:Enabled"]);
            Assert.Equal("True", rows["Decoys:Enabled"]);
        });
    }

    [Fact]
    public async Task Nothing_is_asked_while_turnstile_is_off()
    {
        var (client, village) = await Challenged(on: false);
        await Play(client, TimeSpan.FromMinutes(90));

        await NotRequired(Attack(client, village));
    }
}
