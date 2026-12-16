using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Api.IntegrationTests;

public sealed class PlayerTests : ConstructionTest
{
    private static async Task<List<MailItem>> Box(HttpClient client, string box) =>
        (await client.GetFromJsonAsync<List<MailItem>>($"/api/messages/{box}"))!;

    private static async Task<Notices> NoticesOf(HttpClient client) =>
        (await client.GetFromJsonAsync<Notices>("/api/notices"))!;

    private static Task<HttpResponseMessage> Ids(HttpClient client, string url, params long[] ids) =>
        Post(client, url, new IdsRequest(ids));

    [Fact]
    public async Task A_player_describes_themselves_and_others_see_the_text_and_the_picture()
    {
        var (deniz, _) = await Player("Deniz");
        var (other, _) = await Player("Other");
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

        var bare = (await other.GetFromJsonAsync<PlayerProfile>("/api/players/Deniz"))!;
        Assert.Equal(("", (long?)null), (bare.About, bare.AvatarVersion));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/players/Deniz/avatar")).StatusCode);

        await Succeeds(Send(deniz, HttpMethod.Put, "/api/profile/avatar", JsonContent.Create(new AvatarRequest(jpeg))));
        await Succeeds(Send(deniz, HttpMethod.Put, "/api/profile/about", JsonContent.Create(new AboutRequest("  Kuzeyin beyi  "))));

        var profile = (await other.GetFromJsonAsync<PlayerProfile>("/api/players/Deniz"))!;
        Assert.Equal("Kuzeyin beyi", profile.About);
        Assert.NotNull(profile.AvatarVersion);
        var picture = await other.GetAsync("/api/players/deniz/avatar");
        Assert.Equal("image/jpeg", picture.Content.Headers.ContentType?.MediaType);
        Assert.Equal(jpeg, await picture.Content.ReadAsByteArrayAsync());

        await Fails(
            Send(deniz, HttpMethod.Put, "/api/profile/avatar", JsonContent.Create(new AvatarRequest("<svg></svg>"u8.ToArray()))),
            HttpStatusCode.BadRequest, "InvalidAvatar");
        var huge = new byte[100 * 1024 + 1];
        jpeg.CopyTo(huge, 0);
        await Fails(
            Send(deniz, HttpMethod.Put, "/api/profile/avatar", JsonContent.Create(new AvatarRequest(huge))),
            HttpStatusCode.BadRequest, "InvalidAvatar");
        await Fails(
            Send(deniz, HttpMethod.Put, "/api/profile/about", JsonContent.Create(new AboutRequest(new string('a', 501)))),
            HttpStatusCode.BadRequest, "AboutTooLong");

        await Succeeds(Send(deniz, HttpMethod.Delete, "/api/profile/avatar"));
        var after = (await deniz.GetFromJsonAsync<OwnProfile>("/api/profile"))!;
        Assert.Equal(new OwnProfile("Kuzeyin beyi", null), after);
    }

    [Fact]
    public async Task A_message_moves_through_the_boxes_and_only_its_owners_can_touch_it()
    {
        var (deniz, _) = await Player("Deniz");
        var (other, _) = await Player("Other");
        var (third, _) = await Player("Third");

        await Fails(
            Post(deniz, "/api/messages", new MessageRequest("kimse", "Konu", "Metin")),
            HttpStatusCode.BadRequest, "UnknownPlayer");
        await Succeeds(Post(deniz, "/api/messages", new MessageRequest("other", "Konu", "Metin")));

        var received = Assert.Single(await Box(other, "Inbox"));
        Assert.Equal(("Deniz", "Konu", "Metin", false), (received.Other, received.Subject, received.Body, received.Read));
        Assert.Equal("Other", Assert.Single(await Box(deniz, "Outbox")).Other);
        Assert.Equal(1, (await NoticesOf(other)).Messages);
        Assert.Single(Notifier.Inboxes);

        // Neither a stranger nor the sender can change the recipient's copy.
        await Succeeds(Ids(third, "/api/messages/read", received.Id));
        await Succeeds(Ids(third, "/api/messages/Inbox/delete", received.Id));
        await Succeeds(Ids(deniz, "/api/messages/Inbox/delete", received.Id));
        Assert.False(Assert.Single(await Box(other, "Inbox")).Read);
        Assert.Empty(await Box(third, "Inbox"));

        await Succeeds(Ids(other, "/api/messages/read", received.Id));
        Assert.Equal(0, (await NoticesOf(other)).Messages);
        await Succeeds(Ids(other, "/api/messages/Inbox/delete", received.Id));
        Assert.Empty(await Box(other, "Inbox"));
        Assert.Single(await Box(other, "Trash"));
        await Succeeds(Ids(other, "/api/messages/restore", received.Id));
        Assert.Single(await Box(other, "Inbox"));
        await Succeeds(Ids(other, "/api/messages/Inbox/delete", received.Id));
        await Succeeds(Ids(other, "/api/messages/Trash/delete", received.Id));
        Assert.Empty(await Box(other, "Trash"));

        // The sender still has theirs until they remove it.
        Assert.Single(await Box(deniz, "Outbox"));
        await Succeeds(Ids(deniz, "/api/messages/Outbox/delete", received.Id));
        Assert.Empty(await Box(deniz, "Outbox"));
    }

    [Fact]
    public async Task News_is_readable_without_signing_in_newest_first()
    {
        var client = _factory.CreateClient();
        await Db(async db =>
        {
            db.News.Add(new NewsItem { Date = new DateOnly(2026, 1, 1), Text = "eski" });
            db.News.Add(new NewsItem { Date = new DateOnly(2026, 2, 1), Text = "yeni" });
            await db.SaveChangesAsync();
        });

        var news = (await client.GetFromJsonAsync<List<NewsItem>>("/api/news"))!;

        Assert.Equal(["yeni", "eski"], news.Select(n => n.Text));
    }

    [Fact]
    public async Task Rankings_and_profiles_show_points_and_villages_but_no_address()
    {
        var (deniz, home) = await Player("Deniz");
        await Player("Other");
        await Db(db => db.Set<VillageBuilding>()
            .Where(b => b.VillageId == home.Id && b.BuildingId == BuildingIds.Main)
            .ExecuteUpdateAsync(set => set.SetProperty(b => b.Level, 10)));

        var rankings = (await deniz.GetFromJsonAsync<List<Ranking>>("/api/rankings"))!;
        Assert.Equal(["Deniz", "Other"], rankings.Select(r => r.Name));
        Assert.Equal([1, 2], rankings.Select(r => r.Rank));
        Assert.True(rankings[0].Points > rankings[1].Points);

        var raw = await deniz.GetStringAsync("/api/players/other");
        Assert.DoesNotContain("example.test", raw);
        var profile = (await deniz.GetFromJsonAsync<PlayerProfile>("/api/players/deniz"))!;
        Assert.Equal((1, home.X, home.Y), (profile.Rank, profile.Villages[0].X, profile.Villages[0].Y));
        Assert.Equal(HttpStatusCode.NotFound, (await deniz.GetAsync("/api/players/kimse")).StatusCode);
    }

    [Fact]
    public async Task Reports_are_read_and_deleted_by_each_side_for_itself()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        var army = Army.Of((UnitIds.Axeman, 10));
        await Db(db => db.Villages.Where(v => v.Id == home.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, army)));
        await Succeeds(Post(deniz, $"/api/villages/{home.Id}/attacks", new AttackRequest(away.X, away.Y, army)));
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();

        var report = (await other.GetFromJsonAsync<List<ReportResponse>>("/api/reports"))!.Single();
        Assert.False(report.Read);
        Assert.Equal(1, (await NoticesOf(other)).Reports);
        await Succeeds(Ids(other, "/api/reports/read", report.Id));
        Assert.Equal((0, 1), ((await NoticesOf(other)).Reports, (await NoticesOf(deniz)).Reports));
        await Succeeds(Ids(other, "/api/reports/delete", report.Id));
        Assert.Empty((await other.GetFromJsonAsync<List<ReportResponse>>("/api/reports"))!);
        Assert.Single((await deniz.GetFromJsonAsync<List<ReportResponse>>("/api/reports"))!);
    }

    [Fact]
    public async Task Password_and_address_change_after_the_password_is_given_again()
    {
        var (deniz, _) = await Player("Deniz");

        await Fails(
            Post(deniz, "/api/account/password", new ChangePasswordRequest("yanlış parola", "yeni parola 123")),
            HttpStatusCode.BadRequest, "PasswordMismatch");
        await Succeeds(Post(deniz, "/api/account/password", new ChangePasswordRequest(Password, "yeni parola 123")));
        await Fails(
            Post(deniz, "/api/account/email", new ChangeEmailRequest(Password, "yeni@example.test")),
            HttpStatusCode.BadRequest, "PasswordMismatch");
        await Succeeds(Post(deniz, "/api/account/email", new ChangeEmailRequest("yeni parola 123", "yeni@example.test")));

        // Nothing changes until the link sent to the new address is followed.
        var before = (await deniz.GetFromJsonAsync<AccountDetails>("/api/account"))!;
        Assert.Equal("Deniz@example.test", before.Email);
        Assert.NotEmpty(before.Logins);

        var (userId, token) = await LastLink("yeni@example.test");
        await Succeeds(Post(
            deniz, "/api/auth/confirm-email-change",
            new ConfirmEmailChangeRequest(userId, "yeni@example.test", token)));
        Assert.Equal("yeni@example.test", (await deniz.GetFromJsonAsync<AccountDetails>("/api/account"))!.Email);
        await Succeeds(Login(deniz, "Deniz", "yeni parola 123"));
    }
}
