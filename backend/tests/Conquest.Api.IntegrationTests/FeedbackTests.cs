using System.Net;
using System.Net.Http.Json;
using Conquest.Api;
using Conquest.Application;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Api.IntegrationTests;

public sealed class FeedbackTests : ConstructionTest
{
    private const string Url = "/api/feedback";
    private const string AdminUrl = "/api/catalkopru/feedback";

    private async Task<HttpClient> Admin()
    {
        var client = _factory.CreateClient();
        await Succeeds(Post(client, "/api/catalkopru/login", new AdminLoginRequest(AdminUserName, AdminPassword)));
        return client;
    }

    [Fact]
    public async Task The_admin_reads_who_wrote_what_and_when_the_newest_first()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");

        await Succeeds(Post(deniz, Url, new FeedbackRequest("Bug", "  Harita açılmıyor.  ")));
        Clock.Advance(TimeSpan.FromMinutes(5));
        await Succeeds(Post(kaya, Url, new FeedbackRequest("Suggestion", "Gece modu olsun.")));

        var page = (await (await Admin()).GetFromJsonAsync<AdminFeedbackPage>(AdminUrl))!;

        Assert.Equal(2, page.Total);
        Assert.Equal(
            [("Kaya", "Suggestion", "Gece modu olsun."), ("Deniz", "Bug", "Harita açılmıyor.")],
            page.Items.Select(f => (f.Player!, f.Kind, f.Body)));
        Assert.True(page.Items[0].At > page.Items[1].At);
    }

    [Theory]
    [InlineData("Bug", "   ", "EmptyFeedback")]
    [InlineData("Bug", null, "EmptyFeedback")]
    [InlineData("Praise", "text", "InvalidFeedbackKind")]
    [InlineData("1", "text", "InvalidFeedbackKind")]
    [InlineData(null, "text", "InvalidFeedbackKind")]
    public async Task What_is_not_a_report_is_refused(string? kind, string? body, string error)
    {
        var (deniz, _) = await Player("Deniz");

        await Fails(Post(deniz, Url, new FeedbackRequest(kind!, body!)), HttpStatusCode.BadRequest, error);
        await Db(async db => Assert.False(await db.Feedback.AnyAsync()));
    }

    [Fact]
    public async Task A_message_can_be_as_long_as_the_limit_and_no_longer()
    {
        var (deniz, _) = await Player("Deniz");

        await Succeeds(Post(deniz, Url, new FeedbackRequest("Bug", new string('a', 2000))));
        await Fails(
            Post(deniz, Url, new FeedbackRequest("Bug", new string('a', 2001))),
            HttpStatusCode.BadRequest, "FeedbackTooLong");
    }

    [Fact]
    public async Task Only_a_signed_in_player_can_send()
    {
        var response = await Post(_factory.CreateClient(), Url, new FeedbackRequest("Bug", "text"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Sending_is_rate_limited()
    {
        var (deniz, _) = await Player("Deniz");
        for (var i = 0; i < 5; i++)
        {
            await Succeeds(Post(deniz, Url, new FeedbackRequest("Bug", "text")));
        }

        var response = await Post(deniz, Url, new FeedbackRequest("Bug", "text"));

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [Fact]
    public async Task What_was_sent_outlives_its_sender()
    {
        var (deniz, _) = await Player("Deniz");
        await Succeeds(Post(deniz, Url, new FeedbackRequest("Bug", "text")));
        await Succeeds(Send(deniz, HttpMethod.Post, "/api/account/delete",
            JsonContent.Create(new DeleteAccountRequest(Password))));

        var left = Assert.Single((await (await Admin()).GetFromJsonAsync<AdminFeedbackPage>(AdminUrl))!.Items);

        Assert.Null(left.Player);
        Assert.Equal("text", left.Body);
    }
}
