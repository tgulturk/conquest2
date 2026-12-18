using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using Conquest.Api;

namespace Conquest.Api.IntegrationTests;

public sealed class SignOutTests : ConstructionTest
{
    private async Task<HttpClient> Admin()
    {
        var client = _factory.CreateClient();
        await Succeeds(Post(client, "/api/catalkopru/login", new AdminLoginRequest(AdminUserName, AdminPassword)));
        return client;
    }

    private static async Task<HttpResponseMessage> SignOut(HttpClient admin, Guid id)
    {
        var token = (await admin.GetFromJsonAsync<CsrfResponse>("/api/catalkopru/csrf"))!.Token;
        return await Send(admin, HttpMethod.Post, $"/api/catalkopru/players/{id}/logout", null, token);
    }

    private async Task<Guid> IdOf(string name)
    {
        Guid id = default;
        await Db(async db => id = await db.Users.Where(u => u.UserName == name).Select(u => u.Id).SingleAsync());
        return id;
    }

    [Fact]
    public async Task The_admin_ends_a_players_sessions_and_the_player_signs_in_again()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        Assert.Equal(HttpStatusCode.OK, (await deniz.GetAsync("/api/villages")).StatusCode);

        await Succeeds(SignOut(await Admin(), await IdOf("Deniz")));

        Assert.Equal(HttpStatusCode.Unauthorized, (await deniz.GetAsync("/api/villages")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await kaya.GetAsync("/api/villages")).StatusCode);
        await Succeeds(Login(deniz, "Deniz"));
        Assert.Equal(HttpStatusCode.OK, (await deniz.GetAsync("/api/villages")).StatusCode);
    }

    [Fact]
    public async Task An_unknown_player_is_not_found()
    {
        var response = await SignOut(await Admin(), Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
