using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using Conquest.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conquest.Api.IntegrationTests;

public sealed class AdminTests : ApiTest
{
    private const string Players = "/api/catalkopru/players";

    [Fact]
    public async Task The_panel_needs_its_own_sign_in()
    {
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Players)).StatusCode);

        await SignIn(client);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Players)).StatusCode);
    }

    [Theory]
    [InlineData(AdminUserName, "wrong")]
    [InlineData("wrong", AdminPassword)]
    [InlineData("", "")]
    public async Task Wrong_credentials_are_refused(string userName, string password)
    {
        var client = _factory.CreateClient();

        await Fails(AdminLogin(client, userName, password), HttpStatusCode.Unauthorized, "InvalidCredentials");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Players)).StatusCode);
    }

    [Fact]
    public async Task The_panel_is_closed_when_no_password_is_configured()
    {
        await using var factory = CreateFactory(authRequestsPerMinute: 1000, adminPassword: "");

        await Fails(
            AdminLogin(factory.CreateClient(), AdminUserName, ""), HttpStatusCode.Unauthorized, "InvalidCredentials");
    }

    [Fact]
    public async Task Changing_the_password_ends_admin_sessions()
    {
        var response = await AdminLogin(_factory.CreateClient(), AdminUserName, AdminPassword);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("conquest_admin=")).Split(';')[0];

        using var before = new HttpRequestMessage(HttpMethod.Get, Players);
        before.Headers.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.OK, (await _factory.CreateClient().SendAsync(before)).StatusCode);

        await using var changed = CreateFactory(authRequestsPerMinute: 1000, adminPassword: "another one");
        using var after = new HttpRequestMessage(HttpMethod.Get, Players);
        after.Headers.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await changed.CreateClient().SendAsync(after)).StatusCode);
    }

    [Fact]
    public async Task A_player_session_does_not_open_the_panel()
    {
        var client = _factory.CreateClient();
        await Join(client, "Deniz");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Players)).StatusCode);
    }

    [Fact]
    public async Task An_admin_session_is_not_a_player_session()
    {
        var client = _factory.CreateClient();
        await SignIn(client);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Signing_out_closes_the_panel()
    {
        var client = _factory.CreateClient();
        await SignIn(client);

        await Succeeds(AdminPost(client, "/api/catalkopru/logout", new { }));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Players)).StatusCode);
    }

    [Fact]
    public async Task Players_are_listed_with_their_villages_and_sign_ins_and_can_be_searched()
    {
        await Join(_factory.CreateClient(), "Deniz");
        await Join(_factory.CreateClient(), "Toprak");
        var admin = _factory.CreateClient();
        await SignIn(admin);

        var all = await admin.GetFromJsonAsync<AdminPlayerPage>(Players);
        Assert.Equal(["Deniz", "Toprak"], all!.Players.Select(p => p.UserName));

        var found = await admin.GetFromJsonAsync<AdminPlayerPage>($"{Players}?search=den");
        var player = Assert.Single(found!.Players);
        Assert.Equal(1, found.Total);
        Assert.Equal(1, player.Villages);
        Assert.False(player.Banned);
        Assert.True(Assert.Single(player.Logins).Succeeded);
    }

    [Fact]
    public async Task A_ban_ends_the_session_and_refuses_new_ones_until_it_is_lifted()
    {
        var player = _factory.CreateClient();
        await Join(player, "Deniz");
        var admin = _factory.CreateClient();
        await SignIn(admin);
        var id = await IdOf("Deniz");

        await Succeeds(AdminPost(admin, $"{Players}/{id}/ban", new BanRequest("hile")));

        Assert.Equal(HttpStatusCode.Unauthorized, (await player.GetAsync("/api/auth/me")).StatusCode);
        await Fails(Login(_factory.CreateClient(), "Deniz"), HttpStatusCode.Unauthorized, "Banned");
        var listed = Assert.Single((await admin.GetFromJsonAsync<AdminPlayerPage>(Players))!.Players);
        Assert.True(listed.Banned);
        Assert.Equal("hile", listed.BanReason);
        Assert.Equal(1, listed.Villages);

        await Succeeds(AdminPost(admin, $"{Players}/{id}/unban", new { }));

        await Succeeds(Login(_factory.CreateClient(), "Deniz"));
        listed = Assert.Single((await admin.GetFromJsonAsync<AdminPlayerPage>(Players))!.Players);
        Assert.False(listed.Banned);
        Assert.Null(listed.BanReason);
    }

    [Fact]
    public async Task A_ban_is_not_revealed_to_someone_who_does_not_know_the_password()
    {
        await Join(_factory.CreateClient(), "Deniz");
        var admin = _factory.CreateClient();
        await SignIn(admin);
        await Succeeds(AdminPost(admin, $"{Players}/{await IdOf("Deniz")}/ban", new BanRequest(null)));

        await Fails(Login(_factory.CreateClient(), "Deniz", "not the password"), HttpStatusCode.Unauthorized, "InvalidCredentials");
    }

    [Fact]
    public async Task A_password_reset_does_not_lift_a_ban()
    {
        var client = _factory.CreateClient();
        await Join(client, "Deniz");
        var admin = _factory.CreateClient();
        await SignIn(admin);
        await Succeeds(AdminPost(admin, $"{Players}/{await IdOf("Deniz")}/ban", new BanRequest(null)));

        var anonymous = _factory.CreateClient();
        await Succeeds(Post(anonymous, "/api/auth/forgot-password", new EmailRequest("Deniz@example.test")));
        var reset = await LastLink("Deniz@example.test");
        await Succeeds(Post(anonymous, "/api/auth/reset-password",
            new ResetPasswordRequest(reset.UserId, reset.Token, "another long password")));

        await Fails(Login(anonymous, "Deniz", "another long password"), HttpStatusCode.Unauthorized, "Banned");
    }

    [Fact]
    public async Task The_player_list_tells_who_has_a_live_connection()
    {
        var response = await JoinAndLogin("Deniz");
        await JoinAndLogin("Toprak");
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("conquest_auth=")).Split(';')[0];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var sockets = _factory.Server.CreateWebSocketClient();
        sockets.ConfigureRequest = request => request.Headers.Cookie = cookie;
        using var socket = await sockets.ConnectAsync(new Uri($"ws://localhost{GameHub.Path}"), timeout.Token);
        await socket.SendAsync(
            Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"),
            WebSocketMessageType.Text, true, timeout.Token);
        await socket.ReceiveAsync(new byte[1024], timeout.Token);
        var connections = _factory.Services.GetRequiredService<PlayerConnections>();
        while (!connections.IsConnected(await IdOf("Deniz")))
        {
            await Task.Delay(20, timeout.Token);
        }

        var admin = _factory.CreateClient();
        await SignIn(admin);
        var listed = (await admin.GetFromJsonAsync<AdminPlayerPage>(Players))!.Players;
        Assert.True(listed.Single(p => p.UserName == "Deniz").Online);
        Assert.False(listed.Single(p => p.UserName == "Toprak").Online);
    }

    [Fact]
    public async Task The_player_list_can_be_ordered_by_who_is_online_and_reversed()
    {
        var response = await JoinAndLogin("Deniz");
        await JoinAndLogin("Toprak");
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("conquest_auth=")).Split(';')[0];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var sockets = _factory.Server.CreateWebSocketClient();
        sockets.ConfigureRequest = request => request.Headers.Cookie = cookie;
        using var socket = await sockets.ConnectAsync(new Uri($"ws://localhost{GameHub.Path}"), timeout.Token);
        await socket.SendAsync(
            Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"),
            WebSocketMessageType.Text, true, timeout.Token);
        await socket.ReceiveAsync(new byte[1024], timeout.Token);
        var connections = _factory.Services.GetRequiredService<PlayerConnections>();
        while (!connections.IsConnected(await IdOf("Deniz")))
        {
            await Task.Delay(20, timeout.Token);
        }

        var admin = _factory.CreateClient();
        await SignIn(admin);
        async Task<string[]> Names(string query) =>
            (await admin.GetFromJsonAsync<AdminPlayerPage>($"{Players}?{query}"))!.Players.Select(p => p.UserName).ToArray();

        Assert.Equal(["Deniz", "Toprak"], await Names("sort=online&desc=true"));
        Assert.Equal(["Toprak", "Deniz"], await Names("sort=online"));
        Assert.Equal(["Toprak", "Deniz"], await Names("sort=name&desc=true"));
        Assert.Equal(["Deniz", "Toprak"], await Names("sort=nonsense"));

        // Every order is one the database can carry out, either way round.
        foreach (var order in new[] { "email", "registered", "villages", "lastLogin", "banned" })
        {
            Assert.Equal(2, (await Names($"sort={order}")).Length);
            Assert.Equal(2, (await Names($"sort={order}&desc=true")).Length);
        }
    }

    [Fact]
    public async Task A_ban_closes_the_live_connection()
    {
        var response = await JoinAndLogin("Deniz");
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("conquest_auth=")).Split(';')[0];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var sockets = _factory.Server.CreateWebSocketClient();
        sockets.ConfigureRequest = request => request.Headers.Cookie = cookie;
        using var socket = await sockets.ConnectAsync(new Uri($"ws://localhost{GameHub.Path}"), timeout.Token);
        await socket.SendAsync(
            Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"),
            WebSocketMessageType.Text, true, timeout.Token);
        var buffer = new byte[1024];
        await socket.ReceiveAsync(buffer, timeout.Token);
        // The handshake is answered before the hub has been told of the connection.
        var connections = _factory.Services.GetRequiredService<PlayerConnections>();
        var id = await IdOf("Deniz");
        while (!connections.IsConnected(id))
        {
            await Task.Delay(20, timeout.Token);
        }

        var admin = _factory.CreateClient();
        await SignIn(admin);
        await Succeeds(AdminPost(admin, $"{Players}/{await IdOf("Deniz")}/ban", new BanRequest(null)));

        var closed = false;
        try
        {
            while (!closed)
            {
                var received = await socket.ReceiveAsync(buffer, timeout.Token);
                closed = received.MessageType == WebSocketMessageType.Close
                    || Encoding.UTF8.GetString(buffer, 0, received.Count).Contains("\"type\":7");
            }
        }
        catch (Exception exception) when (exception is WebSocketException or IOException)
        {
            closed = true;
        }

        Assert.True(closed);
        Assert.False(timeout.IsCancellationRequested);
    }

    [Fact]
    public async Task Banning_nobody_is_not_found()
    {
        var admin = _factory.CreateClient();
        await SignIn(admin);

        var response = await AdminPost(admin, $"{Players}/{Guid.NewGuid()}/ban", new BanRequest(null));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static Task<HttpResponseMessage> AdminLogin(HttpClient client, string userName, string password) =>
        Post(client, "/api/catalkopru/login", new AdminLoginRequest(userName, password));

    private static Task SignIn(HttpClient client) => Succeeds(AdminLogin(client, AdminUserName, AdminPassword));

    private static async Task<HttpResponseMessage> AdminPost<T>(HttpClient client, string url, T body)
    {
        var token = (await client.GetFromJsonAsync<CsrfResponse>("/api/catalkopru/csrf"))!.Token;
        return await Send(client, HttpMethod.Post, url, JsonContent.Create(body), token);
    }

    private async Task Join(HttpClient client, string userName)
    {
        await Confirmed(client, userName);
        await Succeeds(Login(client, userName));
    }

    private async Task<HttpResponseMessage> JoinAndLogin(string userName)
    {
        var client = _factory.CreateClient();
        await Confirmed(client, userName);
        return await Login(client, userName);
    }

    private async Task Confirmed(HttpClient client, string userName)
    {
        await Succeeds(Register(client, userName));
        var link = await LastLink($"{userName}@example.test");
        await Succeeds(Post(client, "/api/auth/confirm-email", new ConfirmEmailRequest(link.UserId, link.Token)));
    }

    private async Task<Guid> IdOf(string userName)
    {
        var id = Guid.Empty;
        await Db(async db => id = await db.Users.Where(u => u.UserName == userName).Select(u => u.Id).SingleAsync());
        return id;
    }
}
