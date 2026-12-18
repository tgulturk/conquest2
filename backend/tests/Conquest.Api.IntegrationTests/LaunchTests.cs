using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;

namespace Conquest.Api.IntegrationTests;

public sealed class LaunchTests : ApiTest
{
    private HttpClient Closed(DateTimeOffset at) =>
        _factory.WithWebHostBuilder(builder => builder.UseSetting("Launch:At", at.ToString("O"))).CreateClient();

    [Fact]
    public async Task Without_a_launch_time_the_game_is_open()
    {
        var launch = await _factory.CreateClient().GetFromJsonAsync<LaunchResponse>("/api/launch");

        Assert.True(launch!.Open);
    }

    [Fact]
    public async Task Before_the_launch_nobody_can_register_or_sign_in()
    {
        var client = Closed(Clock.GetUtcNow().AddHours(1));

        var launch = await client.GetFromJsonAsync<LaunchResponse>("/api/launch");
        Assert.False(launch!.Open);

        await Fails(Register(client, "Deniz"), HttpStatusCode.Forbidden, Launch.NotLaunched);
        await Fails(
            Post(client, "/api/auth/login", new LoginRequest("Deniz", Password)),
            HttpStatusCode.Forbidden, Launch.NotLaunched);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/villages")).StatusCode);
    }

    [Fact]
    public async Task Before_the_launch_the_admin_panel_and_health_check_still_answer()
    {
        var client = Closed(Clock.GetUtcNow().AddHours(1));

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/catalkopru/players")).StatusCode);
    }

    [Fact]
    public async Task At_the_launch_time_registration_opens()
    {
        var client = Closed(Clock.GetUtcNow().AddHours(1));

        Clock.Advance(TimeSpan.FromHours(1));

        Assert.True((await client.GetFromJsonAsync<LaunchResponse>("/api/launch"))!.Open);
        await Succeeds(Register(client, "Deniz"));
    }

    [Fact]
    public async Task With_the_preview_key_the_owners_can_play_a_closed_game()
    {
        var client = _factory.WithWebHostBuilder(builder => builder
                .UseSetting("Launch:At", Clock.GetUtcNow().AddHours(1).ToString("O"))
                .UseSetting("Launch:PreviewKey", "open-sesame"))
            .CreateClient(new() { AllowAutoRedirect = false, HandleCookies = true });

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/launch/preview?key=wrong")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/villages")).StatusCode);

        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/api/launch/preview?key=open-sesame")).StatusCode);

        Assert.True((await client.GetFromJsonAsync<LaunchResponse>("/api/launch"))!.Open);
        Assert.NotEqual(HttpStatusCode.Forbidden, (await client.GetAsync("/api/villages")).StatusCode);
    }

    [Fact]
    public async Task Without_a_preview_key_setting_nobody_gets_past_the_gate()
    {
        var client = Closed(Clock.GetUtcNow().AddHours(1));

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/launch/preview?key=")).StatusCode);
        Assert.False((await client.GetFromJsonAsync<LaunchResponse>("/api/launch"))!.Open);
    }
}
