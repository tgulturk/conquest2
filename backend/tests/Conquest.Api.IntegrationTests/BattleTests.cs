using System.Net;
using System.Net.Http.Json;
using Conquest.Application;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conquest.Api.IntegrationTests;

public sealed class BattleTests : ConstructionTest
{
    private static Task<HttpResponseMessage> Train(HttpClient client, VillageResponse village, int unit, int count) =>
        Post(client, $"/api/villages/{village.Id}/trainings", new TrainRequest(unit, count));

    private static Task<HttpResponseMessage> Attack(
        HttpClient client, VillageResponse from, VillageResponse to, params (int, int)[] units) =>
        Post(client, $"/api/villages/{from.Id}/attacks", new AttackRequest(to.X, to.Y, Army.Of(units)));

    private static Task<HttpResponseMessage> Siege(
        HttpClient client, VillageResponse from, VillageResponse to, int? aim, params (int, int)[] units) =>
        Post(client, $"/api/villages/{from.Id}/attacks", new AttackRequest(to.X, to.Y, Army.Of(units), aim));

    private Task SetLevel(VillageResponse village, int building, int level) => Db(db => db.Set<VillageBuilding>()
        .Where(b => b.VillageId == village.Id && b.BuildingId == building)
        .ExecuteUpdateAsync(set => set.SetProperty(b => b.Level, level)));

    private static async Task<List<ReportResponse>> Reports(HttpClient client) =>
        (await client.GetFromJsonAsync<List<ReportResponse>>("/api/reports"))!;

    private Task Garrison(VillageResponse village, params (int, int)[] units)
    {
        var army = Army.Of(units);
        return Db(db => db.Villages.Where(v => v.Id == village.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, army)));
    }

    private Task Barracks(VillageResponse village) => Db(db => db.Set<VillageBuilding>()
        .Where(b => b.VillageId == village.Id && b.BuildingId == BuildingIds.Barracks)
        .ExecuteUpdateAsync(set => set.SetProperty(b => b.Level, 1)));

    [Fact]
    public async Task Two_players_attack_each_other_and_both_get_reports()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        await Garrison(home, (UnitIds.Axeman, 100));
        await Garrison(away, (UnitIds.Axeman, 30));

        await Succeeds(Attack(deniz, home, away, (UnitIds.Axeman, 100)));
        var incoming = Assert.Single((await VillageOf(other)).Movements);
        Assert.Equal(("Incoming", (int[]?)null), (incoming.Kind, incoming.Units));
        await Succeeds(Attack(other, away, home, (UnitIds.Axeman, 30)));

        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();

        foreach (var client in new[] { deniz, other })
        {
            var reports = await Reports(client);
            Assert.Equal(2, reports.Count);
            Assert.Single(reports, r => r.Attacking);
        }

        await Db(async db =>
        {
            Assert.Empty(await db.Events.ToListAsync());
            Assert.Equal(2, await db.BattleReports.CountAsync());
        });

        // The hundred met thirty defenders and came home with loot.
        var raid = (await Reports(deniz)).Single(r => r.Attacking);
        Assert.True(raid.AttackerWon);
        Assert.True(raid.Loot.Wood > 0);
        var after = await VillageOf(deniz);
        Assert.Equal(
            raid.AttackerUnits[2] - raid.AttackerLosses[2],
            after.Units.Single(u => u.Id == UnitIds.Axeman).Home);
    }

    [Fact]
    public async Task An_unconfirmed_account_is_not_deleted_while_an_army_is_on_its_way_there()
    {
        var (deniz, home) = await Player("Deniz");
        await Garrison(home, (UnitIds.Axeman, 10));
        var away = await UnconfirmedWithVillage("Kaya");
        var target = (away.X, away.Y);
        await Succeeds(Post(
            deniz, $"/api/villages/{home.Id}/attacks",
            new AttackRequest(target.X, target.Y, Army.Of((UnitIds.Axeman, 10)))));

        async Task<int> Cleanup()
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IAccountService>()
                .DeleteUnconfirmedAsync(CancellationToken.None);
        }

        Clock.Advance(TimeSpan.FromHours(49));
        Assert.Equal(0, await Cleanup());

        // Once the army has arrived and come home, a later run removes the account.
        await ProcessEvents();
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();
        Assert.Equal(1, await Cleanup());
        await Db(async db => Assert.Equal(1, await db.Villages.CountAsync(v => !v.IsObelisk)));
    }

    [Fact]
    public async Task Troops_standing_in_an_unconfirmed_village_go_home_when_the_account_is_deleted()
    {
        var (deniz, home) = await Player("Deniz");
        var away = await UnconfirmedWithVillage("Kaya");
        await Garrison(home, (UnitIds.Spy, 1));
        await Succeeds(Post(
            deniz, $"/api/villages/{home.Id}/supports", new SupportRequest(away.X, away.Y, Army.Of((UnitIds.Spy, 1)))));
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();
        await Db(async db => Assert.Equal(1, await db.Stationed.CountAsync()));

        Clock.Advance(TimeSpan.FromHours(37));
        await using var scope = _factory.Services.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<IAccountService>()
            .DeleteUnconfirmedAsync(CancellationToken.None));

        await Db(async db =>
        {
            Assert.Empty(await db.Stationed.ToListAsync());
            Assert.Equal(1, (await db.Villages.SingleAsync(v => !v.IsObelisk)).Units[UnitIds.Spy - 1]);
        });
    }

    [Fact]
    public async Task Armies_on_their_way_do_not_keep_an_unconfirmed_account_past_three_days()
    {
        var (deniz, home) = await Player("Deniz");
        var away = await UnconfirmedWithVillage("Kaya");
        await Garrison(home, (UnitIds.Axeman, 10));
        Clock.Advance(TimeSpan.FromHours(73));
        await Succeeds(Attack(deniz, home, away, (UnitIds.Axeman, 10)));

        await using var scope = _factory.Services.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<IAccountService>()
            .DeleteUnconfirmedAsync(CancellationToken.None));

        await Db(async db =>
        {
            Assert.Empty(await db.Events.ToListAsync());
            Assert.Equal(10, (await db.Villages.SingleAsync(v => !v.IsObelisk)).Units[UnitIds.Axeman - 1]);
        });
    }

    /// <summary>An account from before villages waited for the confirmation: unconfirmed, with a village.</summary>
    private async Task<VillageResponse> UnconfirmedWithVillage(string name)
    {
        var (_, village) = await Player(name);
        await Db(db => db.Users.Where(u => u.UserName == name)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.EmailConfirmed, false)));
        return village;
    }

    [Fact]
    public async Task Units_are_trained_one_by_one_and_use_the_farm()
    {
        var (client, village) = await Player("Deniz");
        await Barracks(village);

        await Succeeds(Train(client, village, UnitIds.Spearman, 3));
        var ordered = await VillageOf(client);
        Assert.Equal(3, ordered.Population);
        Clock.Advance(TimeSpan.FromSeconds(ordered.Training.Single().NextSecondsLeft + 1));

        var later = await VillageOf(client);
        Assert.Equal(1, later.Units.Single(u => u.Id == UnitIds.Spearman).Home);
        Assert.Equal(2, later.Training.Single().Remaining);

        await Succeeds(Send(
            client, HttpMethod.Delete, $"/api/villages/{village.Id}/trainings/{later.Training.Single().Id}"));
        var cancelled = await VillageOf(client);
        Assert.Empty(cancelled.Training);
        Assert.Equal(later.Resources.Wood + 2 * 50 * 0.75, cancelled.Resources.Wood, 2);
    }

    [Fact]
    public async Task Research_finishes_on_its_own_and_opens_training()
    {
        var (client, village) = await Player("Deniz");
        await Barracks(village);
        await Db(db => db.Set<VillageBuilding>()
            .Where(b => b.VillageId == village.Id && b.BuildingId == BuildingIds.Smithy)
            .ExecuteUpdateAsync(set => set.SetProperty(b => b.Level, 2)));
        await Db(db => db.Villages.ExecuteUpdateAsync(set => set
            .SetProperty(v => v.Wood, 1000).SetProperty(v => v.Clay, 1000).SetProperty(v => v.Iron, 1000)));

        await Fails(Train(client, village, UnitIds.Axeman, 1), HttpStatusCode.BadRequest, "NotResearched");
        await Succeeds(Post(client, $"/api/villages/{village.Id}/researches", new ResearchRequest(UnitIds.Axeman)));
        var waiting = await VillageOf(client);
        Clock.Advance(TimeSpan.FromSeconds(waiting.Research!.SecondsLeft + 1));
        await ProcessEvents();

        var done = await VillageOf(client);
        Assert.Null(done.Research);
        Assert.Null(done.Units.Single(u => u.Id == UnitIds.Axeman).Research);
        await Succeeds(Train(client, village, UnitIds.Axeman, 1));
    }

    [Fact]
    public async Task Bad_orders_are_refused()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        await Barracks(home);
        await Garrison(home, (UnitIds.Axeman, 10));

        await Fails(Train(deniz, home, UnitIds.Spearman, -1), HttpStatusCode.BadRequest, "InvalidCount");
        await Fails(
            Attack(deniz, home, away, (UnitIds.Axeman, -5), (UnitIds.Spearman, 1)),
            HttpStatusCode.BadRequest, "InvalidCount");
        await Fails(Attack(deniz, home, home, (UnitIds.Axeman, 1)), HttpStatusCode.BadRequest, "OwnVillage");
        await Fails(Attack(other, home, away, (UnitIds.Axeman, 1)), HttpStatusCode.NotFound, "NotFound");
    }

    [Fact]
    public async Task Rams_and_catapults_that_survive_bring_down_the_wall_and_the_building_aimed_at()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        var army = new[] { (UnitIds.Axeman, 40000), (UnitIds.Ram, 30), (UnitIds.Catapult, 20) };
        await Garrison(home, army);
        await Garrison(away, (UnitIds.Spearman, 10));
        await SetLevel(away, BuildingIds.Wall, 10);
        await SetLevel(away, BuildingIds.Smithy, 10);

        await Fails(Siege(deniz, home, away, null, army), HttpStatusCode.BadRequest, "InvalidTarget");
        await Fails(Siege(deniz, home, away, BuildingIds.Main, army), HttpStatusCode.BadRequest, "InvalidTarget");
        await Succeeds(Siege(deniz, home, away, BuildingIds.Smithy, army));

        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();

        // The game's own simulator gives wall 10 -> 4 for thirty rams and smithy 10 -> 7 for twenty catapults.
        foreach (var client in new[] { deniz, other })
        {
            var report = Assert.Single(await Reports(client));
            Assert.Equal((10, 4), (report.WallBefore, report.WallAfter));
            Assert.Equal((BuildingIds.Smithy, 10, 7), (report.TargetBuildingId, report.TargetBefore, report.TargetAfter));
        }

        await Db(async db =>
        {
            var levels = await db.Set<VillageBuilding>().Where(b => b.VillageId == away.Id)
                .ToDictionaryAsync(b => b.BuildingId, b => b.Level);
            Assert.Equal((4, 7), (levels[BuildingIds.Wall], levels[BuildingIds.Smithy]));
        });
    }

    [Fact]
    public async Task The_same_units_cannot_be_sent_twice_by_simultaneous_requests()
    {
        var (deniz, home) = await Player("Deniz");
        var (_, away) = await Player("Other");
        await Garrison(home, (UnitIds.Axeman, 10));

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => Attack(deniz, home, away, (UnitIds.Axeman, 10))));

        Assert.Single(responses, r => r.IsSuccessStatusCode);
        await Db(async db => Assert.Single(await db.Movements.ToListAsync()));
    }

    [Fact]
    public async Task An_attack_can_be_recalled_by_its_owner_within_ten_minutes()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        await Garrison(home, (UnitIds.Missionary, 2));
        await Db(db => db.Villages.Where(v => v.Id == home.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.X, 0).SetProperty(v => v.Y, 0)));
        await Db(db => db.Villages.Where(v => v.Id == away.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.X, 40).SetProperty(v => v.Y, 0)));
        away = await VillageOf(other);
        await Succeeds(Attack(deniz, home, away, (UnitIds.Missionary, 1)));
        var old = (await VillageOf(deniz)).Movements.Single();
        Clock.Advance(TimeSpan.FromMinutes(6));
        await Succeeds(Attack(deniz, home, away, (UnitIds.Missionary, 1)));
        var fresh = (await VillageOf(deniz)).Movements.Single(m => m.Id != old.Id);
        Clock.Advance(TimeSpan.FromMinutes(5));
        string Url(long id) => $"/api/villages/{home.Id}/attacks/{id}";

        await Fails(
            Send(other, HttpMethod.Delete, $"/api/villages/{away.Id}/attacks/{fresh.Id}"),
            HttpStatusCode.NotFound, "NotFound");
        await Fails(Send(deniz, HttpMethod.Delete, Url(old.Id)), HttpStatusCode.BadRequest, "TooLate");
        await Succeeds(Send(deniz, HttpMethod.Delete, Url(fresh.Id)));

        var returning = (await VillageOf(deniz)).Movements.Single(m => m.Id == fresh.Id);
        Assert.Equal("Returning", returning.Kind);
        Assert.Equal(300, returning.SecondsLeft, 0);
        Assert.Single((await VillageOf(other)).Movements);
    }
}
