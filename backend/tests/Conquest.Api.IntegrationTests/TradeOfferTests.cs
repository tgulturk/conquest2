using System.Net;
using System.Net.Http.Json;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Api.IntegrationTests;

public sealed class TradeOfferTests : ConstructionTest
{
    private static string Offers(VillageResponse village) => $"/api/villages/{village.Id}/trade-offers";

    private static Task<HttpResponseMessage> Offer(
        HttpClient client, VillageResponse from, string give = "Iron", int giveAmount = 1000,
        string want = "Clay", int wantAmount = 1500) =>
        Post(client, Offers(from), new TradeOfferRequest(give, giveAmount, want, wantAmount));

    private static Task<HttpResponseMessage> Accept(HttpClient client, VillageResponse by, long offerId) =>
        Post(client, $"{Offers(by)}/{offerId}/acceptances", new { });

    private static Task<HttpResponseMessage> Withdraw(HttpClient client, VillageResponse from, long offerId) =>
        Send(client, HttpMethod.Delete, $"{Offers(from)}/{offerId}");

    private static async Task<List<TradeOfferResponse>> Listed(HttpClient client, VillageResponse from) =>
        (await client.GetFromJsonAsync<List<TradeOfferResponse>>(Offers(from)))!;

    private Task Market(VillageResponse village, int level) => Db(db => db.Set<VillageBuilding>()
        .Where(b => b.VillageId == village.Id && b.BuildingId == BuildingIds.Market)
        .ExecuteUpdateAsync(set => set.SetProperty(b => b.Level, level)));

    private Task Place(VillageResponse village, int x, int y) => Db(db => db.Villages.Where(v => v.Id == village.Id)
        .ExecuteUpdateAsync(set => set.SetProperty(v => v.X, x).SetProperty(v => v.Y, y)));

    private Task Stock(VillageResponse village, double amount) => Db(db => db.Villages.Where(v => v.Id == village.Id)
        .ExecuteUpdateAsync(set => set
            .SetProperty(v => v.Wood, amount).SetProperty(v => v.Clay, amount).SetProperty(v => v.Iron, amount)));

    /// <summary>Two villages ten fields apart, each with a market of level 3 and room for what they will trade.</summary>
    private async Task<(HttpClient, VillageResponse, HttpClient, VillageResponse)> Neighbours()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        await Place(home, 0, 0);
        await Place(away, 10, 0);
        foreach (var village in new[] { home, away })
        {
            await Market(village, 3);
            await Db(db => db.Set<VillageBuilding>()
                .Where(b => b.VillageId == village.Id && b.BuildingId == BuildingIds.Warehouse)
                .ExecuteUpdateAsync(set => set.SetProperty(b => b.Level, 15)));
            await Stock(village, 5000);
        }

        return (deniz, await VillageOf(deniz), other, await VillageOf(other));
    }

    [Fact]
    public async Task An_offer_is_listed_and_puts_its_goods_and_merchants_aside()
    {
        var (deniz, home, other, away) = await Neighbours();

        await Succeeds(Offer(deniz, home, giveAmount: 1200));

        var after = await VillageOf(deniz);
        Assert.Equal(3800, after.Resources.Iron, 0);
        Assert.Equal((1, 3), (after.Merchants.Free, after.Merchants.Total));

        var mine = Assert.Single(await Listed(deniz, home));
        Assert.Equal((true, true, 0), (mine.Own, mine.Here, mine.TravelSeconds));
        var seen = Assert.Single(await Listed(other, away));
        Assert.Equal((false, false, "Deniz", 300), (seen.Own, seen.Here, seen.Player, seen.TravelSeconds));
        Assert.Equal(("Iron", 1200, "Clay", 1500), (seen.Give, seen.GiveAmount, seen.Want, seen.WantAmount));
    }

    [Fact]
    public async Task Merchants_waiting_with_an_offer_cannot_be_sent_or_offered_again()
    {
        var (deniz, home, _, away) = await Neighbours();
        await Succeeds(Offer(deniz, home, giveAmount: 2500));

        await Fails(
            Post(deniz, $"/api/villages/{home.Id}/trades", new TradeRequest(away.X, away.Y, 100, 0, 0)),
            HttpStatusCode.BadRequest, "NotEnoughMerchants");
        await Fails(Offer(deniz, home, giveAmount: 100), HttpStatusCode.BadRequest, "NotEnoughMerchants");
    }

    [Fact]
    public async Task Withdrawing_gives_the_goods_and_the_merchants_back()
    {
        var (deniz, home, other, away) = await Neighbours();
        await Succeeds(Offer(deniz, home));
        var id = Assert.Single(await Listed(deniz, home)).Id;

        await Fails(Withdraw(other, away, id), HttpStatusCode.NotFound, "NotFound");
        await Fails(Withdraw(other, home, id), HttpStatusCode.NotFound, "NotFound");

        await Succeeds(Withdraw(deniz, home, id));
        var after = await VillageOf(deniz);
        Assert.Equal(5000, after.Resources.Iron, 0);
        Assert.Equal(3, after.Merchants.Free);
        Assert.Empty(await Listed(deniz, home));
    }

    [Fact]
    public async Task Accepting_sends_merchants_from_both_villages_and_both_are_paid()
    {
        var (deniz, home, other, away) = await Neighbours();
        await Succeeds(Offer(deniz, home));
        var id = Assert.Single(await Listed(other, away)).Id;

        await Succeeds(Accept(other, away, id));

        Assert.Empty(await Listed(other, away));
        var maker = await VillageOf(deniz);
        var taker = await VillageOf(other);
        Assert.Equal(3500, taker.Resources.Clay, 0);
        Assert.Equal((2, 1), (maker.Merchants.Free, taker.Merchants.Free));
        var goods = maker.Trades.Single(t => t.Kind == "Outgoing");
        Assert.Equal((1000d, 1, 0d), (goods.Cargo.Iron, goods.Merchants, goods.RecallSecondsLeft));
        var payment = taker.Trades.Single(t => t.Kind == "Outgoing");
        Assert.Equal((1500d, 2, 0d), (payment.Cargo.Clay, payment.Merchants, payment.RecallSecondsLeft));
        Assert.Equal(("Incoming", 1500d), (maker.Trades.Single(t => t.Kind == "Incoming").Kind,
            maker.Trades.Single(t => t.Kind == "Incoming").Cargo.Clay));
        Assert.Equal(1000d, taker.Trades.Single(t => t.Kind == "Incoming").Cargo.Iron);
        Assert.Contains(home.Id, Notifier.Villages);

        Clock.Advance(TimeSpan.FromSeconds(301));
        await ProcessEvents();

        maker = await VillageOf(deniz);
        taker = await VillageOf(other);
        Assert.InRange(maker.Resources.Clay, 6500, 6600);
        Assert.InRange(taker.Resources.Iron, 6000, 6100);
        Assert.Equal(2, (await deniz.GetFromJsonAsync<List<TradeReportResponse>>("/api/trade-reports"))!.Count);

        Clock.Advance(TimeSpan.FromSeconds(300));
        Assert.Equal(3, (await VillageOf(deniz)).Merchants.Free);
        Assert.Equal(3, (await VillageOf(other)).Merchants.Free);
    }

    [Fact]
    public async Task Neither_side_of_an_accepted_offer_can_be_recalled()
    {
        var (deniz, home, other, away) = await Neighbours();
        await Succeeds(Offer(deniz, home));
        await Succeeds(Accept(other, away, Assert.Single(await Listed(other, away)).Id));

        foreach (var (client, village) in new[] { (deniz, home), (other, away) })
        {
            var trip = (await VillageOf(client)).Trades.Single(t => t.Kind == "Outgoing");
            await Fails(
                Send(client, HttpMethod.Delete, $"/api/villages/{village.Id}/trades/{trip.Id}"),
                HttpStatusCode.NotFound, "NotFound");
        }
    }

    [Theory]
    [InlineData("Iron", 0, "Clay", 100, "InvalidAmount")]
    [InlineData("Iron", -5, "Clay", 100, "InvalidAmount")]
    [InlineData("Iron", 100, "Clay", 0, "InvalidAmount")]
    [InlineData("Iron", 100, "Clay", 2_000_000_000, "InvalidAmount")]
    [InlineData("Gold", 100, "Clay", 100, "InvalidAmount")]
    [InlineData("1", 100, "Clay", 100, "InvalidAmount")]
    [InlineData("Iron", 100, "Iron", 100, "SameResource")]
    [InlineData("Iron", 100_000, "Clay", 100, "NotEnoughResources")]
    [InlineData("Iron", 3500, "Clay", 100, "NotEnoughMerchants")]
    public async Task Bad_offers_are_refused(string give, int giveAmount, string want, int wantAmount, string error)
    {
        var (deniz, home, _, _) = await Neighbours();

        await Fails(Offer(deniz, home, give, giveAmount, want, wantAmount), HttpStatusCode.BadRequest, error);

        Assert.Empty(await Listed(deniz, home));
        Assert.Equal(5000, (await VillageOf(deniz)).Resources.Iron, 0);
    }

    [Fact]
    public async Task A_player_cannot_accept_their_own_offer()
    {
        var (deniz, home, _, _) = await Neighbours();
        await Succeeds(Offer(deniz, home));

        await Fails(
            Accept(deniz, home, Assert.Single(await Listed(deniz, home)).Id), HttpStatusCode.BadRequest, "OwnOffer");
    }

    [Fact]
    public async Task Accepting_takes_the_resources_and_the_merchants_to_carry_them()
    {
        var (deniz, home, other, away) = await Neighbours();
        await Succeeds(Offer(deniz, home, wantAmount: 3500));
        var id = Assert.Single(await Listed(other, away)).Id;

        await Fails(Accept(other, away, id), HttpStatusCode.BadRequest, "NotEnoughMerchants");

        await Stock(away, 1000);
        await Fails(Accept(other, away, id), HttpStatusCode.BadRequest, "NotEnoughResources");

        Assert.Single(await Listed(other, away));
        Assert.Empty((await VillageOf(deniz)).Trades);
        Assert.Empty((await VillageOf(other)).Trades);
    }

    [Fact]
    public async Task An_offer_is_accepted_only_once()
    {
        var (deniz, home, other, away) = await Neighbours();
        var (third, far) = await Player("Third");
        await Market(far, 3);
        await Stock(far, 1000);
        await Succeeds(Offer(deniz, home, wantAmount: 500));
        var id = Assert.Single(await Listed(other, away)).Id;

        var answers = await Task.WhenAll(Accept(other, away, id), Accept(third, far, id));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.NoContent);
        await Db(async db => Assert.Equal(2, await db.Trades.CountAsync()));
        await Fails(Accept(other, away, id), HttpStatusCode.NotFound, "NotFound");
    }

    [Fact]
    public async Task A_stranger_cannot_read_or_make_offers_for_a_village()
    {
        var (_, home, other, _) = await Neighbours();

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Offers(home))).StatusCode);
        await Fails(Offer(other, home), HttpStatusCode.NotFound, "NotFound");
    }

    [Fact]
    public async Task An_offer_does_not_survive_its_village_changing_hands()
    {
        var (deniz, home, other, away) = await Neighbours();
        await Succeeds(Offer(deniz, home));
        var id = Assert.Single(await Listed(other, away)).Id;

        await Db(db => db.Villages.Where(v => v.Id == home.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.OwnerId, (Guid?)null)));

        Assert.Empty(await Listed(other, away));
        await Fails(Accept(other, away, id), HttpStatusCode.NotFound, "NotFound");
    }

    [Fact]
    public async Task Deleting_the_account_removes_its_offers()
    {
        var (deniz, home, _, _) = await Neighbours();
        await Succeeds(Offer(deniz, home));

        await Succeeds(Post(deniz, "/api/account/delete", new DeleteAccountRequest(Password)));

        await Db(async db => Assert.Empty(await db.TradeOffers.ToListAsync()));
    }

    [Fact]
    public async Task A_conquest_removes_the_villages_offers()
    {
        var (deniz, home, other, away) = await Neighbours();
        await Succeeds(Offer(other, away));
        var army = Army.Of((UnitIds.Axeman, 50), (UnitIds.Missionary, 1));
        var later = Clock.GetUtcNow().AddDays(30);
        await Db(async db =>
        {
            await db.Villages.Where(v => v.Id == home.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, army));
            await db.Villages.Where(v => v.Id == away.Id).ExecuteUpdateAsync(set => set
                .SetProperty(v => v.Loyalty, 1).SetProperty(v => v.LoyaltyChangedAt, later));
            // A capital cannot be taken: the owner's capital is another village.
            var owner = (await db.Villages.SingleAsync(v => v.Id == away.Id)).OwnerId!.Value;
            db.Villages.Add(Village.Found(World.DefaultId, owner, "İkinci", 49, 49, Clock.GetUtcNow(), capital: true));
            await db.SaveChangesAsync();
            await db.Villages.Where(v => v.Id == away.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(v => v.IsCapital, false));
        });

        await Succeeds(Post(deniz, $"/api/villages/{home.Id}/attacks", new AttackRequest(away.X, away.Y, army)));
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();

        await Db(async db =>
        {
            Assert.True((await db.BattleReports.SingleAsync()).Conquered);
            Assert.Empty(await db.TradeOffers.ToListAsync());
        });
    }

    [Fact]
    public async Task An_upgrade_says_when_it_will_be_affordable()
    {
        var (deniz, home) = await Player("Deniz");
        await Stock(home, 0);

        var next = (await VillageOf(deniz)).Buildings.Single(b => b.Id == BuildingIds.Main).Next!;

        Assert.Null(next.Blocker);
        Assert.True(next.AffordableAt > Clock.GetUtcNow());

        await Stock(home, 100_000);
        next = (await VillageOf(deniz)).Buildings.Single(b => b.Id == BuildingIds.Main).Next!;
        Assert.Equal(Clock.GetUtcNow(), next.AffordableAt!.Value, TimeSpan.FromSeconds(1));
    }
}
