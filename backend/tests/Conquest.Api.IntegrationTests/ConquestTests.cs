using System.Net;
using System.Net.Http.Json;
using Conquest.Domain;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Api.IntegrationTests;

public sealed class ConquestTests : ConstructionTest
{
    private static Task<HttpResponseMessage> Attack(
        HttpClient client, VillageResponse from, VillageResponse to, params (int, int)[] units) =>
        Post(client, $"/api/villages/{from.Id}/attacks", new AttackRequest(to.X, to.Y, Army.Of(units)));

    private static async Task<List<VillageResponse>> Villages(HttpClient client) =>
        (await client.GetFromJsonAsync<List<VillageResponse>>("/api/villages"))!;

    private Task Garrison(VillageResponse village, params (int, int)[] units)
    {
        var army = Army.Of(units);
        return Db(db => db.Villages.Where(v => v.Id == village.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, army)));
    }

    // A loyalty that has no time to recover while the army marches.
    private Task Disloyal(VillageResponse village)
    {
        var later = Clock.GetUtcNow().AddDays(30);
        return Db(db => db.Villages.Where(v => v.Id == village.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Loyalty, 1).SetProperty(v => v.LoyaltyChangedAt, later)));
    }

    private async Task<Guid> OwnerOf(Guid villageId)
    {
        var owner = Guid.Empty;
        await Db(async db => owner = (await db.Villages.SingleAsync(v => v.Id == villageId)).OwnerId ?? Guid.Empty);
        return owner;
    }

    private async Task SecondVillage(VillageResponse first)
    {
        var owner = await OwnerOf(first.Id);
        await Db(async db =>
        {
            var taken = (await db.Villages.Select(v => new { v.X, v.Y }).ToListAsync())
                .Select(v => (v.X, v.Y)).ToHashSet();
            var x = Enumerable.Range(0, 50).First(x => !taken.Contains((x, 49)));
            // The new village is the capital, so that the first one can be taken like any other.
            db.Villages.Add(Village.Found(World.DefaultId, owner, "İkinci", x, 49, Clock.GetUtcNow(), capital: true));
            await db.SaveChangesAsync();
            await db.Villages.Where(v => v.Id == first.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(v => v.IsCapital, false));
        });
    }

    private async Task March()
    {
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();
    }

    [Fact]
    public async Task A_missionary_takes_a_village_and_the_old_owners_orders_are_dropped()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        await SecondVillage(away);
        await Garrison(home, (UnitIds.Axeman, 50), (UnitIds.Missionary, 2));
        await Garrison(away, (UnitIds.Spearman, 1));
        await Disloyal(away);
        var loser = await OwnerOf(away.Id);
        // The old owner has a building under way and an army outside.
        await Succeeds(Build(other, away, BuildingIds.Main));
        await Garrison(away, (UnitIds.Spearman, 1), (UnitIds.Spy, 1));
        await Succeeds(Attack(other, away, home, (UnitIds.Spy, 1)));
        await Db(db => db.Events.Where(e => e.VillageId == away.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.DueAt, Clock.GetUtcNow().AddDays(5))));

        await Succeeds(Attack(deniz, home, away, (UnitIds.Axeman, 40), (UnitIds.Missionary, 1)));
        // The second wave arrives after the village has changed hands.
        Clock.Advance(TimeSpan.FromSeconds(1));
        await Succeeds(Attack(deniz, home, away, (UnitIds.Axeman, 10), (UnitIds.Missionary, 1)));
        await March();

        var mine = await Villages(deniz);
        Assert.Equal(2, mine.Count);
        var taken = mine.Single(v => v.Id == away.Id);
        Assert.InRange(taken.Loyalty, 20, 32);
        Assert.Empty(taken.Queue);
        Assert.All(taken.Units, unit => Assert.Equal(0, unit.Home));
        Assert.Single(await Villages(other));
        Assert.Contains((loser, away.Id), Notifier.Owners);

        var reports = (await deniz.GetFromJsonAsync<List<ReportResponse>>("/api/reports"))!;
        var battle = Assert.Single(reports);
        Assert.Equal((true, 20), (battle.Conquered, battle.LoyaltyAfter));

        // The second wave turned back with everyone, and one missionary was used up.
        await March();
        var back = (await Villages(deniz)).Single(v => v.Id == home.Id);
        Assert.Equal(50, back.Units.Single(u => u.Id == UnitIds.Axeman).Home);
        Assert.Equal(1, back.Units.Single(u => u.Id == UnitIds.Missionary).Home);
        await Db(async db => Assert.Empty(await db.Events.Where(e => e.VillageId == away.Id).ToListAsync()));
    }

    [Fact]
    public async Task A_last_village_cannot_be_taken()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        await Garrison(home, (UnitIds.Axeman, 50), (UnitIds.Missionary, 1));
        await Disloyal(away);

        await Succeeds(Attack(deniz, home, away, (UnitIds.Axeman, 50), (UnitIds.Missionary, 1)));
        await March();

        Assert.Equal(1, (await VillageOf(other)).Loyalty);
        Assert.Single(await Villages(deniz));
    }

    [Fact]
    public async Task A_capital_cannot_be_taken_however_many_villages_the_owner_has()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        await Garrison(home, (UnitIds.Axeman, 50), (UnitIds.Missionary, 1));
        await Disloyal(away);
        await Db(async db =>
        {
            var taken = (await db.Villages.Select(v => new { v.X, v.Y }).ToListAsync())
                .Select(v => (v.X, v.Y)).ToHashSet();
            var x = Enumerable.Range(0, 50).First(x => !taken.Contains((x, 49)));
            var owner = (await db.Villages.SingleAsync(v => v.Id == away.Id)).OwnerId!.Value;
            db.Villages.Add(Village.Found(World.DefaultId, owner, "İkinci", x, 49, Clock.GetUtcNow()));
            await db.SaveChangesAsync();
        });

        await Succeeds(Attack(deniz, home, away, (UnitIds.Axeman, 50), (UnitIds.Missionary, 1)));
        await March();

        var theirs = await Villages(other);
        Assert.Equal(2, theirs.Count);
        Assert.Equal(1, theirs.Single(v => v.Id == away.Id).Loyalty);
        Assert.Single(await Villages(deniz));
    }

    [Fact]
    public async Task A_deleted_account_leaves_bandit_villages_behind()
    {
        var (deniz, home) = await Player("Deniz");
        await Succeeds(Build(deniz, home, BuildingIds.Main));

        await Fails(
            Post(deniz, "/api/account/delete", new DeleteAccountRequest("yanlış parola")),
            HttpStatusCode.BadRequest, "PasswordMismatch");
        await Succeeds(Post(deniz, "/api/account/delete", new DeleteAccountRequest(Password)));

        Assert.Equal(HttpStatusCode.Unauthorized, (await deniz.GetAsync("/api/villages")).StatusCode);
        await Db(async db =>
        {
            var village = await db.Villages.SingleAsync(v => v.Id == home.Id);
            Assert.Equal((null, Village.BanditName), (village.OwnerId, village.Name));
            Assert.Empty(await db.Events.ToListAsync());
            Assert.Empty(await db.Users.ToListAsync());
        });
    }
}
