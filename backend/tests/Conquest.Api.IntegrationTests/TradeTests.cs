using System.Net;
using System.Net.Http.Json;
using Conquest.Application;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Api.IntegrationTests;

public sealed class TradeTests : ConstructionTest
{
    private static Task<HttpResponseMessage> Goods(
        HttpClient client, VillageResponse from, VillageResponse to, int wood, int clay = 0, int iron = 0) =>
        Post(client, $"/api/villages/{from.Id}/trades", new TradeRequest(to.X, to.Y, wood, clay, iron));

    private static async Task<List<TradeReportResponse>> TradeReports(HttpClient client) =>
        (await client.GetFromJsonAsync<List<TradeReportResponse>>("/api/trade-reports"))!;

    private Task Market(VillageResponse village, int level) => Db(db => db.Set<VillageBuilding>()
        .Where(b => b.VillageId == village.Id && b.BuildingId == BuildingIds.Market)
        .ExecuteUpdateAsync(set => set.SetProperty(b => b.Level, level)));

    private Task Place(VillageResponse village, int x, int y) => Db(db => db.Villages.Where(v => v.Id == village.Id)
        .ExecuteUpdateAsync(set => set.SetProperty(v => v.X, x).SetProperty(v => v.Y, y)));

    private Task Stock(VillageResponse village, double amount) => Db(db => db.Villages.Where(v => v.Id == village.Id)
        .ExecuteUpdateAsync(set => set
            .SetProperty(v => v.Wood, amount).SetProperty(v => v.Clay, amount).SetProperty(v => v.Iron, amount)));

    /// <summary>Two villages ten fields apart, the first with a market of level 3.</summary>
    private async Task<(HttpClient, VillageResponse, HttpClient, VillageResponse)> Neighbours()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        await Place(home, 0, 0);
        await Place(away, 10, 0);
        await Market(home, 3);
        return (deniz, await VillageOf(deniz), other, await VillageOf(other));
    }

    [Fact]
    public async Task Goods_arrive_and_the_merchants_come_back()
    {
        var (deniz, home, other, away) = await Neighbours();
        Assert.Equal((3, 3), (home.Merchants.Free, home.Merchants.Total));

        await Stock(away, 0);
        away = await VillageOf(other);

        await Succeeds(Goods(deniz, home, away, 500, 400, 200));

        var sent = await VillageOf(deniz);
        Assert.Equal(1, sent.Merchants.Free);
        Assert.Equal(("Outgoing", 2), (sent.Trades.Single().Kind, sent.Trades.Single().Merchants));
        Assert.Equal(300, sent.Trades.Single().SecondsLeft, 0);
        var incoming = Assert.Single((await VillageOf(other)).Trades);
        Assert.Equal(("Incoming", 500d), (incoming.Kind, incoming.Cargo.Wood));

        Clock.Advance(TimeSpan.FromSeconds(301));
        await ProcessEvents();

        // Five minutes of production on top of the delivery.
        var received = await VillageOf(other);
        Assert.True(received.Resources.Wood >= away.Resources.Wood + 500);
        Assert.Empty(received.Trades);
        var onTheWayBack = await VillageOf(deniz);
        Assert.Equal(("Returning", 0d), (onTheWayBack.Trades.Single().Kind, onTheWayBack.Trades.Single().Cargo.Wood));
        Assert.Equal(1, onTheWayBack.Merchants.Free);
        Assert.True(Assert.Single(await TradeReports(deniz)).Sent);
        var report = Assert.Single(await TradeReports(other));
        Assert.Equal((false, 500d, 400d, 200d), (report.Sent, report.Goods.Wood, report.Goods.Clay, report.Goods.Iron));

        Clock.Advance(TimeSpan.FromSeconds(300));
        var home2 = await VillageOf(deniz);
        Assert.Empty(home2.Trades);
        Assert.Equal(3, home2.Merchants.Free);
        await Db(async db => Assert.Empty(await db.Events.ToListAsync()));
    }

    [Fact]
    public async Task A_delivery_stops_at_the_warehouse_capacity()
    {
        var (deniz, home, other, away) = await Neighbours();
        await Stock(away, away.Capacity - 100);

        await Succeeds(Goods(deniz, home, away, 700));
        Clock.Advance(TimeSpan.FromSeconds(301));
        await ProcessEvents();

        Assert.Equal(away.Capacity, (await VillageOf(other)).Resources.Wood);
    }

    [Fact]
    public async Task A_trip_can_be_recalled_by_its_owner_within_the_first_half_of_the_way()
    {
        var (deniz, home, other, away) = await Neighbours();
        await Succeeds(Goods(deniz, home, away, 700));
        var trip = (await VillageOf(deniz)).Trades.Single();
        var url = $"/api/villages/{home.Id}/trades/{trip.Id}";

        await Fails(Send(other, HttpMethod.Delete, url), HttpStatusCode.NotFound, "NotFound");

        Clock.Advance(TimeSpan.FromSeconds(100));
        var before = (await VillageOf(deniz)).Resources.Wood;
        await Succeeds(Send(deniz, HttpMethod.Delete, url));
        var turned = (await VillageOf(deniz)).Trades.Single();
        Assert.Equal(("Returning", 700d), (turned.Kind, turned.Cargo.Wood));
        Assert.Equal(100, turned.SecondsLeft, 0);
        Assert.Empty((await VillageOf(other)).Trades);
        await Fails(Send(deniz, HttpMethod.Delete, url), HttpStatusCode.NotFound, "NotFound");

        Clock.Advance(TimeSpan.FromSeconds(101));
        var back = await VillageOf(deniz);
        Assert.Empty(back.Trades);
        Assert.True(back.Resources.Wood >= before + 700);
        Assert.Empty(await TradeReports(deniz));
    }

    [Fact]
    public async Task A_delivered_or_old_trip_cannot_be_recalled()
    {
        var (deniz, home, _, away) = await Neighbours();
        await Succeeds(Goods(deniz, home, away, 100));
        var url = $"/api/villages/{home.Id}/trades/{(await VillageOf(deniz)).Trades.Single().Id}";

        Clock.Advance(TimeSpan.FromSeconds(200));
        await Fails(Send(deniz, HttpMethod.Delete, url), HttpStatusCode.BadRequest, "TooLate");

        Clock.Advance(TimeSpan.FromSeconds(200));
        await Fails(Send(deniz, HttpMethod.Delete, url), HttpStatusCode.NotFound, "NotFound");
    }

    [Fact]
    public async Task Bad_sends_are_refused()
    {
        var (deniz, home, other, away) = await Neighbours();

        await Fails(Goods(deniz, home, away, -5, 10), HttpStatusCode.BadRequest, "InvalidAmount");
        await Fails(Goods(deniz, home, away, 0), HttpStatusCode.BadRequest, "NothingToSend");
        await Fails(Goods(deniz, home, home, 1), HttpStatusCode.BadRequest, "SameVillage");
        await Fails(Goods(deniz, home, away, 100_000), HttpStatusCode.BadRequest, "NotEnoughResources");
        await Fails(
            Post(deniz, $"/api/villages/{home.Id}/trades", new TradeRequest(-1, 0, 1, 0, 0)),
            HttpStatusCode.BadRequest, "NoVillageThere");
        await Fails(Goods(other, away, home, 1), HttpStatusCode.BadRequest, "NotEnoughMerchants");
        await Fails(Goods(other, home, away, 1), HttpStatusCode.NotFound, "NotFound");
    }

    [Fact]
    public async Task The_same_merchants_cannot_be_sent_twice_by_simultaneous_requests()
    {
        var (deniz, home, _, away) = await Neighbours();
        await Market(home, 1);
        await Stock(home, 750);

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Goods(deniz, home, away, 300)));

        Assert.Single(responses, r => r.IsSuccessStatusCode);
        await Db(async db => Assert.Single(await db.Trades.ToListAsync()));
    }

    [Fact]
    public async Task The_map_shows_every_village_and_marks_the_own_ones()
    {
        var (deniz, home, _, away) = await Neighbours();

        var map = (await deniz.GetFromJsonAsync<MapState>("/api/map"))!;

        Assert.Equal(100, map.Size);
        // The obelisk stands on the map too.
        Assert.Equal(3, map.Villages.Count);
        var own = map.Villages.Single(v => v.Own);
        Assert.Equal((home.Id, "Deniz", home.Points), (own.Id, own.Owner, own.Points));
        Assert.Equal((away.Id, "Other"), (map.Villages.Single(v => v.Id == away.Id).Id, map.Villages.Single(v => v.Id == away.Id).Owner));
    }

    private static Task<HttpResponseMessage> Swap(
        HttpClient client, VillageResponse from, string give, string want, int amount) =>
        Post(client, $"/api/villages/{from.Id}/exchange", new SwapRequest(give, want, amount));

    [Fact]
    public async Task The_ministry_swaps_at_its_rate_and_keeps_the_merchants_for_the_round_trip()
    {
        var (deniz, home, _, _) = await Neighbours();
        await Stock(home, 200);
        Assert.True(home.Merchants.Exchange!.Enabled);
        Assert.Equal((1.5, 100, 150), (home.Merchants.Exchange.Rate, home.Merchants.Exchange.Minimum, home.Merchants.Exchange.Seconds));

        // 100 iron costs 150 wood.
        await Succeeds(Swap(deniz, home, "Wood", "Iron", 100));

        var sent = await VillageOf(deniz);
        Assert.Equal(50, sent.Resources.Wood, 0.5);
        Assert.Equal(2, sent.Merchants.Free);
        var trip = Assert.Single(sent.Trades);
        Assert.Equal(("Outgoing", true, 150d, 150d), (trip.Kind, trip.Exchange, trip.Cargo.Wood, Math.Round(trip.SecondsLeft)));
        Assert.Equal(0, trip.RecallSecondsLeft);
        await Fails(Send(deniz, HttpMethod.Delete, $"/api/villages/{home.Id}/trades/{trip.Id}"),
            HttpStatusCode.NotFound, "NotFound");

        Clock.Advance(TimeSpan.FromSeconds(151));
        await ProcessEvents();
        var back = Assert.Single((await VillageOf(deniz)).Trades);
        Assert.Equal(("Returning", 100d, 0d), (back.Kind, back.Cargo.Iron, back.Cargo.Wood));
        Assert.Equal(2, (await VillageOf(deniz)).Merchants.Free);
        Assert.Empty(await TradeReports(deniz));

        Clock.Advance(TimeSpan.FromSeconds(150));
        var home2 = await VillageOf(deniz);
        Assert.Empty(home2.Trades);
        Assert.Equal(3, home2.Merchants.Free);
        Assert.True(home2.Resources.Iron >= 300);
        await Db(async db => Assert.Empty(await db.Events.ToListAsync()));
    }

    [Fact]
    public async Task The_ministry_refuses_what_makes_no_sense()
    {
        var (deniz, home, _, _) = await Neighbours();
        await Stock(home, 200);

        await Fails(Swap(deniz, home, "Wood", "Iron", 99), HttpStatusCode.BadRequest, "InvalidAmount");
        await Fails(Swap(deniz, home, "Wood", "Wood", 100), HttpStatusCode.BadRequest, "SameResource");
        await Fails(Swap(deniz, home, "Wood", "Stone", 100), HttpStatusCode.BadRequest, "InvalidAmount");
        // 150 iron costs 225 wood.
        await Fails(Swap(deniz, home, "Wood", "Iron", 150), HttpStatusCode.BadRequest, "NotEnoughResources");
        Assert.Empty((await VillageOf(deniz)).Trades);
    }

    [Fact]
    public async Task The_ministry_needs_merchants_to_carry_what_is_paid()
    {
        var (deniz, home, _, _) = await Neighbours();
        await Stock(home, 900);
        await Market(home, 1);
        home = await VillageOf(deniz);

        await Succeeds(Swap(deniz, home, "Wood", "Clay", 200));
        await Fails(Swap(deniz, home, "Iron", "Clay", 200), HttpStatusCode.BadRequest, "NotEnoughMerchants");
    }
}
