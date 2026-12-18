using System.Net;
using System.Net.Http.Json;
using Conquest.Application;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Api.IntegrationTests;

public sealed class SupportTests : ConstructionTest
{
    private static Task<HttpResponseMessage> Support(
        HttpClient client, VillageResponse from, VillageResponse to, params (int, int)[] units) =>
        Post(client, $"/api/villages/{from.Id}/supports", new SupportRequest(to.X, to.Y, Army.Of(units)));

    private static Task<HttpResponseMessage> Attack(
        HttpClient client, VillageResponse from, VillageResponse to, params (int, int)[] units) =>
        Post(client, $"/api/villages/{from.Id}/attacks", new AttackRequest(to.X, to.Y, Army.Of(units)));

    private Task SetUnits(VillageResponse village, params (int, int)[] units)
    {
        var army = Army.Of(units);
        return Db(db => db.Villages.Where(v => v.Id == village.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, army)));
    }

    private static int Home(VillageResponse village, int unit) => village.Units.Single(u => u.Id == unit).Home;

    private static async Task<List<ReportResponse>> Reports(HttpClient client) =>
        (await client.GetFromJsonAsync<List<ReportResponse>>("/api/reports"))!;

    /// <summary>Sends troops and lets them walk there.</summary>
    private async Task Station(
        HttpClient client, VillageResponse from, VillageResponse to, params (int, int)[] units)
    {
        await Succeeds(Support(client, from, to, units));
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();
    }

    [Fact]
    public async Task Support_walks_to_the_village_and_stands_there_and_a_second_group_joins_it()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        await SetUnits(home, (UnitIds.Spearman, 50));

        await Succeeds(Support(deniz, home, away, (UnitIds.Spearman, 30)));

        var sent = await VillageOf(deniz);
        Assert.Equal(20, Home(sent, UnitIds.Spearman));
        var outgoing = Assert.Single(sent.Movements);
        Assert.Equal(("Outgoing", true), (outgoing.Kind, outgoing.Support));
        var incoming = Assert.Single((await VillageOf(kaya)).Movements);
        Assert.Equal(("Incoming", true), (incoming.Kind, incoming.Support));

        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();

        var after = await VillageOf(deniz);
        Assert.Empty(after.Movements);
        var abroad = Assert.Single(after.Abroad);
        Assert.Equal((away.Name, 30), (abroad.VillageName, abroad.Units[UnitIds.Spearman - 1]));
        var hosting = Assert.Single((await VillageOf(kaya)).Hosting);
        Assert.Equal((home.Name, 30), (hosting.VillageName, hosting.Units[UnitIds.Spearman - 1]));

        await Station(deniz, home, away, (UnitIds.Spearman, 10));

        Assert.Equal(40, Assert.Single((await VillageOf(kaya)).Hosting).Units[UnitIds.Spearman - 1]);
        await Db(async db => Assert.Equal(1, await db.Stationed.CountAsync()));
    }

    [Fact]
    public async Task Troops_standing_abroad_still_count_against_the_farm()
    {
        var (deniz, home) = await Player("Deniz");
        var (_, away) = await Player("Kaya");
        await SetUnits(home, (UnitIds.Spearman, 50));
        var before = (await VillageOf(deniz)).Population;

        await Station(deniz, home, away, (UnitIds.Spearman, 50));

        var after = await VillageOf(deniz);
        Assert.Equal(0, Home(after, UnitIds.Spearman));
        Assert.Equal(before, after.Population);
    }

    [Fact]
    public async Task Support_goes_to_any_village_a_bandit_one_included_and_is_checked()
    {
        var (deniz, home) = await Player("Deniz");
        var (_, away) = await Player("Kaya");
        await SetUnits(home, (UnitIds.Spearman, 20), (UnitIds.Missionary, 1));
        await Db(db => db.Villages.Where(v => v.Id == away.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.OwnerId, (Guid?)null)));

        await Fails(Support(deniz, home, home, (UnitIds.Spearman, 1)), HttpStatusCode.BadRequest, "SameVillage");
        await Fails(Support(deniz, home, away, (UnitIds.Missionary, 1)), HttpStatusCode.BadRequest, "MissionarySent");
        await Fails(Support(deniz, home, away, (UnitIds.Spearman, 21)), HttpStatusCode.BadRequest, "NotEnoughUnits");
        await Fails(Support(deniz, home, away, (UnitIds.Spearman, 0)), HttpStatusCode.BadRequest, "NoUnits");
        await Fails(Support(deniz, home, away, (UnitIds.Spearman, -1)), HttpStatusCode.BadRequest, "InvalidCount");
        await Fails(
            Post(deniz, $"/api/villages/{home.Id}/supports", new SupportRequest(49, 49, Army.Of((UnitIds.Spearman, 1)))),
            HttpStatusCode.BadRequest, "NoVillageThere");

        await Station(deniz, home, away, (UnitIds.Spearman, 20));

        await Db(async db =>
        {
            var row = await db.Stationed.SingleAsync();
            Assert.Equal((home.Id, away.Id), (row.HomeVillageId, row.HostVillageId));
        });
    }

    [Fact]
    public async Task Supporting_troops_defend_and_each_side_reads_its_own_part_of_the_battle()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        var (boss, camp) = await Player("Boss");
        await SetUnits(home, (UnitIds.Spearman, 40));
        await SetUnits(away, (UnitIds.Spearman, 20));
        await SetUnits(camp, (UnitIds.Axeman, 2000));
        await Station(deniz, home, away, (UnitIds.Spearman, 40));

        await Succeeds(Attack(boss, camp, away, (UnitIds.Axeman, 2000)));
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();

        // The attacker met sixty spearmen, not twenty.
        var raid = Assert.Single(await Reports(boss));
        Assert.True(raid.Attacking);
        Assert.Equal(60, raid.DefenderUnits![UnitIds.Spearman - 1]);
        Assert.Equal(60, raid.DefenderLosses![UnitIds.Spearman - 1]);

        // The owner reads the whole defence, the supporter only his own troops.
        var owner = Assert.Single(await Reports(kaya));
        Assert.False(owner.Attacking);
        Assert.Equal(60, owner.DefenderUnits![UnitIds.Spearman - 1]);
        var supporter = Assert.Single(await Reports(deniz));
        Assert.False(supporter.Attacking);
        Assert.Equal(40, supporter.DefenderUnits![UnitIds.Spearman - 1]);
        Assert.Equal(40, supporter.DefenderLosses![UnitIds.Spearman - 1]);

        // Nothing left of them to stand there.
        Assert.Empty((await VillageOf(deniz)).Abroad);
        await Db(async db =>
        {
            Assert.Empty(await db.Stationed.ToListAsync());
            // The battle itself, and the copy the supporter reads.
            Assert.Equal(2, await db.BattleReports.CountAsync());
        });
    }

    [Fact]
    public async Task The_losses_of_a_battle_are_shared_between_the_defenders_in_proportion()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        var (boss, camp) = await Player("Boss");
        await SetUnits(home, (UnitIds.Spearman, 300));
        await SetUnits(away, (UnitIds.Spearman, 100));
        await SetUnits(camp, (UnitIds.Axeman, 100));
        await Station(deniz, home, away, (UnitIds.Spearman, 300));

        await Succeeds(Attack(boss, camp, away, (UnitIds.Axeman, 100)));
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();

        // Kaya reads the whole defence, Deniz his own part.
        var owner = Assert.Single(await Reports(kaya));
        var supporter = Assert.Single(await Reports(deniz));
        var spear = UnitIds.Spearman - 1;
        Assert.Equal(400, owner.DefenderUnits![spear]);
        Assert.Equal(300, supporter.DefenderUnits![spear]);
        var all = owner.DefenderLosses![spear];
        var abroad = supporter.DefenderLosses![spear];

        Assert.InRange(all, 1, 399);
        // Three times as many fought for Deniz, and about three times as many of his fell.
        Assert.InRange(abroad, all * 3 / 4 - 2, all * 3 / 4 + 2);
        var rest = Assert.Single((await VillageOf(deniz)).Abroad).Units[spear];
        Assert.Equal(300 - abroad, rest);
        Assert.Equal(100 - (all - abroad), Home(await VillageOf(kaya), UnitIds.Spearman));
    }

    [Fact]
    public async Task The_home_village_calls_its_troops_back_and_they_walk_home()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        await SetUnits(home, (UnitIds.Spearman, 30));
        await Station(deniz, home, away, (UnitIds.Spearman, 30));
        var standing = Assert.Single((await VillageOf(deniz)).Abroad);

        // Only the home village may call them back.
        await Fails(
            Send(kaya, HttpMethod.Delete, $"/api/villages/{away.Id}/stationed/{standing.Id}"),
            HttpStatusCode.NotFound, "NotFound");
        await Succeeds(Send(deniz, HttpMethod.Delete, $"/api/villages/{home.Id}/stationed/{standing.Id}"));

        var walking = await VillageOf(deniz);
        Assert.Empty(walking.Abroad);
        Assert.Equal("Returning", Assert.Single(walking.Movements).Kind);
        Assert.Empty((await VillageOf(kaya)).Hosting);
        Assert.Equal(0, Home(walking, UnitIds.Spearman));

        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();

        var back = await VillageOf(deniz);
        Assert.Empty(back.Movements);
        Assert.Equal(30, Home(back, UnitIds.Spearman));
    }

    [Fact]
    public async Task The_host_sends_the_troops_of_another_village_away()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        await SetUnits(home, (UnitIds.Spearman, 30));
        await Station(deniz, home, away, (UnitIds.Spearman, 30));
        var guest = Assert.Single((await VillageOf(kaya)).Hosting);

        await Fails(
            Send(deniz, HttpMethod.Post, $"/api/villages/{home.Id}/guests/{guest.Id}/dismissals"),
            HttpStatusCode.NotFound, "NotFound");
        await Succeeds(Send(kaya, HttpMethod.Post, $"/api/villages/{away.Id}/guests/{guest.Id}/dismissals"));

        Assert.Empty((await VillageOf(kaya)).Hosting);
        Assert.Empty((await VillageOf(deniz)).Abroad);

        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();

        Assert.Equal(30, Home(await VillageOf(deniz), UnitIds.Spearman));
    }

    [Fact]
    public async Task Support_on_the_way_can_be_turned_back_like_an_attack()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        await SetUnits(home, (UnitIds.Spearman, 30));
        await Succeeds(Support(deniz, home, away, (UnitIds.Spearman, 30)));
        var walking = Assert.Single((await VillageOf(deniz)).Movements);

        await Succeeds(Send(deniz, HttpMethod.Delete, $"/api/villages/{home.Id}/attacks/{walking.Id}"));
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();

        Assert.Equal(30, Home(await VillageOf(deniz), UnitIds.Spearman));
        Assert.Empty((await VillageOf(kaya)).Hosting);
    }

    [Fact]
    public async Task A_player_cannot_attack_a_village_where_his_own_troops_stand()
    {
        var (deniz, home) = await Player("Deniz");
        var (_, away) = await Player("Kaya");
        await SetUnits(home, (UnitIds.Spearman, 30), (UnitIds.Axeman, 30));
        await Station(deniz, home, away, (UnitIds.Spearman, 30));

        await Fails(Attack(deniz, home, away, (UnitIds.Axeman, 30)), HttpStatusCode.BadRequest, "OwnSupport");
    }

    [Fact]
    public async Task Troops_a_conquered_village_had_abroad_are_gone_with_it()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        var (_, camp) = await Player("Boss");
        // Kaya's capital is another village, or this one could not be taken.
        var kayaId = Guid.Empty;
        await Db(async db =>
        {
            kayaId = (await db.Villages.SingleAsync(v => v.Id == away.Id)).OwnerId!.Value;
            var taken = (await db.Villages.Select(v => new { v.X, v.Y }).ToListAsync()).Select(v => (v.X, v.Y)).ToHashSet();
            var x = Enumerable.Range(0, 50).First(x => !taken.Contains((x, 49)));
            db.Villages.Add(Village.Found(
                Conquest.Domain.World.DefaultId, kayaId, "İkinci", x, 49, Clock.GetUtcNow(), capital: true));
            await db.SaveChangesAsync();
            await db.Villages.Where(v => v.Id == away.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(v => v.IsCapital, false));
        });
        await SetUnits(away, (UnitIds.Spearman, 6));
        await Station(kaya, away, camp, (UnitIds.Spearman, 5));
        await SetUnits(home, (UnitIds.Axeman, 50), (UnitIds.Missionary, 1));
        var later = Clock.GetUtcNow().AddDays(30);
        await Db(db => db.Villages.Where(v => v.Id == away.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Loyalty, 1).SetProperty(v => v.LoyaltyChangedAt, later)));
        await Db(async db => Assert.Equal(1, await db.Stationed.CountAsync()));

        await Succeeds(Attack(deniz, home, away, (UnitIds.Axeman, 40), (UnitIds.Missionary, 1)));
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();

        Assert.Equal(2, (await deniz.GetFromJsonAsync<List<VillageResponse>>("/api/villages"))!.Count);
        await Db(async db => Assert.Equal(0, await db.Stationed.CountAsync()));
    }
}
