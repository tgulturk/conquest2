using System.Net;
using System.Net.Http.Json;
using Conquest.Api;
using Conquest.Application;
using Conquest.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Conquest.Api.IntegrationTests;

public sealed class BotSignalTests : ConstructionTest
{
    private async Task<HttpClient> Admin()
    {
        var client = _factory.CreateClient();
        await Succeeds(Post(client, "/api/catalkopru/login", new AdminLoginRequest(AdminUserName, AdminPassword)));
        return client;
    }

    private async Task Flush()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IBotSignalService>().FlushAsync(CancellationToken.None);
    }

    [Fact]
    public async Task A_player_who_asks_for_an_address_no_page_uses_tops_the_admin_list()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");

        await Succeeds(deniz.GetAsync("/api/villages"));
        await Succeeds(Post(deniz, BotSignals.BeatPath, new { }));
        Assert.Equal(HttpStatusCode.NotFound, (await kaya.GetAsync("/api/villages/all")).StatusCode);
        await Flush();

        var page = (await (await Admin()).GetFromJsonAsync<AdminBotPage>("/api/catalkopru/bots"))!;

        Assert.Equal(["Kaya", "Deniz"], page.Items.Select(b => b.Player));
        Assert.Equal(100, page.Items[0].Score);
        Assert.Equal([BotScoring.Honeypot], page.Items[0].Reasons);
        Assert.Equal(0, page.Items[1].Score);
        Assert.Equal(1, page.Items[1].Beats);
    }

    [Fact]
    public async Task The_admin_sees_the_addresses_and_user_agents_a_player_came_with()
    {
        var (deniz, _) = await Player("Deniz");
        deniz.DefaultRequestHeaders.UserAgent.ParseAdd("python-requests/2.32");
        await Succeeds(deniz.GetAsync("/api/villages"));
        await Flush();

        var admin = await Admin();
        var id = (await admin.GetFromJsonAsync<AdminBotPage>("/api/catalkopru/bots"))!.Items.Single().PlayerId;
        var detail = (await admin.GetFromJsonAsync<AdminBotDetail>($"/api/catalkopru/bots/{id}"))!;

        Assert.Contains(detail.UserAgents, a => a.Value.StartsWith("python-requests"));
        Assert.NotEmpty(detail.Addresses);
    }

    [Fact]
    public async Task A_player_cannot_read_the_list()
    {
        var (deniz, _) = await Player("Deniz");

        Assert.Equal(HttpStatusCode.Unauthorized, (await deniz.GetAsync("/api/catalkopru/bots")).StatusCode);
    }

    [Fact]
    public async Task Notes_older_than_three_days_are_dropped()
    {
        var (deniz, _) = await Player("Deniz");
        await Succeeds(deniz.GetAsync("/api/villages"));
        await Flush();

        Clock.Advance(TimeSpan.FromDays(4));
        await Flush();

        var page = (await (await Admin()).GetFromJsonAsync<AdminBotPage>("/api/catalkopru/bots"))!;
        Assert.Empty(page.Items);
    }

    [Fact]
    public async Task A_trusted_player_scores_zero_until_the_admin_takes_that_back()
    {
        var (kaya, _) = await Player("Kaya");
        Assert.Equal(HttpStatusCode.NotFound, (await kaya.GetAsync("/api/villages/all")).StatusCode);
        await Flush();
        var admin = await Admin();
        var id = (await admin.GetFromJsonAsync<AdminBotPage>("/api/catalkopru/bots"))!.Items.Single().PlayerId;
        var token = (await admin.GetFromJsonAsync<CsrfResponse>("/api/catalkopru/csrf"))!.Token;

        async Task<AdminBot> Bot() => (await admin.GetFromJsonAsync<AdminBotDetail>($"/api/catalkopru/bots/{id}"))!.Bot;
        Task<HttpResponseMessage> Trust(bool trusted) =>
            Send(admin, HttpMethod.Post, $"/api/catalkopru/bots/{id}/trusted", JsonContent.Create(new TrustedRequest(trusted)), token);

        Assert.Equal((100, false), ((await Bot()).Score, (await Bot()).Trusted));

        await Succeeds(Trust(true));
        Assert.Equal((0, true), ((await Bot()).Score, (await Bot()).Trusted));
        Assert.Equal(0, (await admin.GetFromJsonAsync<AdminBotPage>("/api/catalkopru/bots"))!.Items.Single().Score);

        await Succeeds(Trust(false));
        Assert.Equal((100, false), ((await Bot()).Score, (await Bot()).Trusted));
    }
}
