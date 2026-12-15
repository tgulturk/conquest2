using Conquest.Domain;
using Conquest.Application;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conquest.Api.IntegrationTests;

public sealed class AccountTests : ApiTest
{
    [Fact]
    public async Task A_new_player_registers_confirms_signs_in_and_sees_the_village()
    {
        var client = _factory.CreateClient();

        await Succeeds(Register(client, "Deniz"));
        var link = await LastLink("Deniz@example.test");
        await Succeeds(Post(client, "/api/auth/confirm-email", new ConfirmEmailRequest(link.UserId, link.Token)));
        await Succeeds(Login(client, "Deniz"));

        var village = Assert.Single((await client.GetFromJsonAsync<List<VillageResponse>>("/api/villages"))!);
        Assert.Equal("Deniz köyü", village.Name);
        Assert.Equal(
            (750, 750, 750),
            ((int)village.Resources.Wood, (int)village.Resources.Clay, (int)village.Resources.Iron));
        Assert.Equal((100, 39, 1000), (village.Loyalty, village.Points, village.Capacity));
        Assert.InRange(village.X, 0, 49);
        Assert.InRange(village.Y, 0, 49);
        Assert.All(village.Buildings, b => Assert.Equal(b.Id <= 7 ? 1 : 0, b.Level));

        await Db(async db =>
        {
            Assert.Equal(1, (await db.Villages.SingleAsync()).WorldId);
            var login = await db.LoginRecords.SingleAsync();
            Assert.True(login.Succeeded);
        });

        await Succeeds(Post(client, "/api/auth/logout", new { }));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/villages")).StatusCode);
    }

    [Fact]
    public async Task An_unconfirmed_account_cannot_sign_in()
    {
        var client = _factory.CreateClient();
        await Succeeds(Register(client, "Deniz"));

        await Fails(Login(client, "Deniz"), HttpStatusCode.Unauthorized, "EmailNotConfirmed");
        await Fails(Login(client, "Deniz", "wrong password"), HttpStatusCode.Unauthorized, "InvalidCredentials");
    }

    [Fact]
    public async Task A_name_or_address_can_be_used_only_once_and_a_refused_registration_leaves_nothing()
    {
        var client = _factory.CreateClient();
        await Succeeds(Register(client, "Deniz"));

        await Fails(
            Post(client, "/api/auth/register", new RegisterRequest("Deniz", "other@example.test", Password)),
            HttpStatusCode.BadRequest, "DuplicateUserName");
        // A taken address is answered like a free one; only its owner is told, by e-mail.
        await Succeeds(
            Post(client, "/api/auth/register", new RegisterRequest("Other", "deniz@example.test", Password)));

        await Db(async db => Assert.Equal((1, 1), (await db.Users.CountAsync(), await db.Villages.CountAsync())));
    }

    [Fact]
    public async Task Simultaneous_registrations_get_different_clearings_until_the_map_is_full()
    {
        var client = _factory.CreateClient();
        const int side = 20;
        await Db(db => db.Worlds.ExecuteUpdateAsync(set => set.SetProperty(w => w.MapSize, side)));
        var places = MapSlots.Cells.Count(cell => cell.X < side && cell.Y < side);

        await Task.WhenAll(Enumerable.Range(1, places).Select(i => Succeeds(Register(_factory.CreateClient(), $"player{i}"))));
        await Fails(Register(client, "extra"), HttpStatusCode.BadRequest, "MapFull");

        await Db(async db =>
        {
            Assert.Equal(places, await db.Users.CountAsync());
            Assert.Equal(places, await db.Villages.Select(v => new { v.X, v.Y }).Distinct().CountAsync());
        });
    }

    [Fact]
    public async Task Registering_a_confirmed_address_again_only_writes_to_its_owner()
    {
        var client = _factory.CreateClient();
        await Succeeds(Register(client, "Deniz"));
        var confirmation = await LastLink("Deniz@example.test");
        await Succeeds(Post(client, "/api/auth/confirm-email", new ConfirmEmailRequest(confirmation.UserId, confirmation.Token)));

        await Succeeds(
            Post(client, "/api/auth/register", new RegisterRequest("Other", "deniz@example.test", Password)));

        await Db(async db =>
        {
            var last = await db.OutboxEmails.OrderBy(e => e.Id).LastAsync();
            Assert.Equal("Deniz@example.test", last.To);
            Assert.Contains("parolami-unuttum", last.Body);
            Assert.Equal(1, await db.Users.CountAsync());
        });
    }

    [Fact]
    public async Task An_address_gets_at_most_three_account_emails_an_hour()
    {
        var client = _factory.CreateClient();
        await Succeeds(Register(client, "Deniz"));
        for (var i = 0; i < 4; i++)
        {
            await Succeeds(Post(client, "/api/auth/resend-confirmation", new EmailRequest("DENIZ@example.test")));
        }

        await Db(async db => Assert.Equal(3, await db.OutboxEmails.CountAsync()));

        Clock.Advance(TimeSpan.FromMinutes(61));
        await Succeeds(Post(client, "/api/auth/forgot-password", new EmailRequest("deniz@example.test")));
        await Db(async db => Assert.Equal(4, await db.OutboxEmails.CountAsync()));
    }

    [Fact]
    public async Task Wrong_passwords_do_not_lock_the_account()
    {
        var client = _factory.CreateClient();
        await Succeeds(Register(client, "Deniz"));
        var confirmation = await LastLink("Deniz@example.test");
        await Succeeds(Post(client, "/api/auth/confirm-email", new ConfirmEmailRequest(confirmation.UserId, confirmation.Token)));

        for (var i = 0; i < 8; i++)
        {
            await Fails(Login(client, "Deniz", "wrong password"), HttpStatusCode.Unauthorized, "InvalidCredentials");
        }

        await Succeeds(Login(client, "Deniz"));
    }

    [Fact]
    public async Task Accounts_left_unconfirmed_for_two_days_are_deleted_with_their_villages()
    {
        var client = _factory.CreateClient();
        await Succeeds(Register(client, "Deniz"));
        await Succeeds(Register(client, "Kaya"));
        var confirmation = await LastLink("Kaya@example.test");
        await Succeeds(Post(client, "/api/auth/confirm-email", new ConfirmEmailRequest(confirmation.UserId, confirmation.Token)));

        async Task<int> Cleanup()
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IAccountService>()
                .DeleteUnconfirmedAsync(CancellationToken.None);
        }

        Clock.Advance(TimeSpan.FromHours(47));
        Assert.Equal(0, await Cleanup());

        Clock.Advance(TimeSpan.FromHours(2));
        Assert.Equal(1, await Cleanup());
        await Db(async db =>
        {
            Assert.Equal("Kaya", (await db.Users.SingleAsync()).UserName);
            Assert.Equal(1, await db.Villages.CountAsync());
        });

        // The name is free again.
        await Succeeds(Register(client, "Deniz"));
    }

    [Fact]
    public async Task A_resent_link_keeps_the_unconfirmed_account_until_it_expires()
    {
        var client = _factory.CreateClient();
        await Succeeds(Register(client, "Deniz"));

        async Task<int> Cleanup()
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IAccountService>()
                .DeleteUnconfirmedAsync(CancellationToken.None);
        }

        Clock.Advance(TimeSpan.FromHours(30));
        await Succeeds(Post(client, "/api/auth/resend-confirmation", new EmailRequest("Deniz@example.test")));

        Clock.Advance(TimeSpan.FromHours(19));
        Assert.Equal(0, await Cleanup());

        Clock.Advance(TimeSpan.FromHours(6));
        Assert.Equal(1, await Cleanup());
    }

    [Fact]
    public async Task A_forgotten_password_can_be_reset_by_e_mail()
    {
        var client = _factory.CreateClient();
        await Succeeds(Register(client, "Deniz"));
        var confirmation = await LastLink("Deniz@example.test");
        await Succeeds(Post(client, "/api/auth/confirm-email", new ConfirmEmailRequest(confirmation.UserId, confirmation.Token)));

        await Succeeds(Post(client, "/api/auth/forgot-password", new EmailRequest("Deniz@example.test")));
        var reset = await LastLink("Deniz@example.test");
        var request = new ResetPasswordRequest(reset.UserId, reset.Token, "another long password");
        await Succeeds(Post(client, "/api/auth/reset-password", request));

        await Fails(Login(client, "Deniz"), HttpStatusCode.Unauthorized, "InvalidCredentials");
        await Succeeds(Login(client, "Deniz", "another long password"));
        await Fails(Post(client, "/api/auth/reset-password", request), HttpStatusCode.BadRequest, "InvalidToken");
    }

    [Fact]
    public async Task A_request_that_changes_data_needs_the_csrf_token()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest("Deniz", "deniz@example.test", Password));

        await Fails(Task.FromResult(response), HttpStatusCode.BadRequest, "InvalidCsrfToken");
        await Db(async db => Assert.Equal(0, await db.Users.CountAsync()));
    }

    [Fact]
    public async Task Sign_in_attempts_are_rate_limited()
    {
        await using var factory = CreateFactory(authRequestsPerMinute: 2);
        var client = factory.CreateClient();

        await Login(client, "nobody");
        await Login(client, "nobody");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Login(client, "nobody")).StatusCode);
    }
}
