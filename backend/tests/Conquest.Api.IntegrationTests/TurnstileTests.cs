using System.Net;
using System.Net.Http.Json;
using Conquest.Api;

namespace Conquest.Api.IntegrationTests;

public sealed class TurnstileTests : ApiTest
{
    private HttpClient Guarded() => _factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("Turnstile:SiteKey", "site-key");
        builder.UseSetting("Turnstile:SecretKey", "secret-key");
    }).CreateClient();

    [Fact]
    public async Task The_page_is_told_no_key_while_turnstile_is_off()
    {
        var response = (await _factory.CreateClient().GetFromJsonAsync<TurnstileResponse>("/api/auth/turnstile"))!;

        Assert.Null(response.SiteKey);
    }

    [Fact]
    public async Task The_page_is_given_the_public_key_once_turnstile_is_on()
    {
        var response = (await Guarded().GetFromJsonAsync<TurnstileResponse>("/api/auth/turnstile"))!;

        Assert.Equal("site-key", response.SiteKey);
    }

    [Theory]
    [InlineData("/api/auth/login")]
    [InlineData("/api/auth/register")]
    public async Task Login_and_registration_are_refused_without_a_token_once_turnstile_is_on(string url)
    {
        var client = Guarded();

        await Fails(Post(client, url, new LoginRequest("Deniz", "password123")), HttpStatusCode.BadRequest, "TurnstileFailed");
    }

    [Fact]
    public async Task Nothing_changes_while_turnstile_is_off()
    {
        var client = _factory.CreateClient();

        var response = await Post(client, "/api/auth/login", new LoginRequest("nobody", "password123"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
