using System.Net;
using System.Net.Http.Json;
using Conquest.Domain;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Api.IntegrationTests;

public sealed class SettlerTests : ConstructionTest
{
    private static Task<HttpResponseMessage> Found(HttpClient client, VillageResponse from, (int X, int Y) at) =>
        Post(client, $"/api/villages/{from.Id}/foundings", new FoundRequest(at.X, at.Y));

    private static async Task<List<VillageResponse>> Villages(HttpClient client) =>
        (await client.GetFromJsonAsync<List<VillageResponse>>("/api/villages"))!;

    private Task GiveSettler(VillageResponse village)
    {
        var army = Army.Of((UnitIds.Settler, 1));
        return Db(db => db.Villages.Where(v => v.Id == village.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, army)));
    }

    /// <summary>A clearing of the map that nobody has a village on.</summary>
    private async Task<(int X, int Y)> FreeClearing(int skip = 0)
    {
        (int X, int Y) found = default;
        await Db(async db =>
        {
            var size = (await db.Worlds.SingleAsync(w => w.Id == World.DefaultId)).MapSize;
            var taken = (await db.Villages.Select(v => new { v.X, v.Y }).ToListAsync()).Select(v => (v.X, v.Y)).ToHashSet();
            found = MapSlots.Cells.Where(c => c.X < size && c.Y < size && !taken.Contains(c)).Skip(skip).First();
        });
        return found;
    }

    private async Task March()
    {
        Clock.Advance(TimeSpan.FromHours(24));
        await ProcessEvents();
    }

    [Fact]
    public async Task A_settler_founds_a_village_on_an_empty_clearing_and_the_right_is_spent()
    {
        var (deniz, home) = await Player("Deniz");
        await GiveSettler(home);
        var clearing = await FreeClearing();

        await Succeeds(Found(deniz, home, clearing));

        var sent = await VillageOf(deniz);
        Assert.Equal(0, sent.Units.Single(u => u.Id == UnitIds.Settler).Home);
        var walking = Assert.Single(sent.Movements);
        Assert.Equal((true, "Outgoing", clearing.X, clearing.Y), (walking.Founding, walking.Kind, walking.X, walking.Y));
        Assert.True(walking.RecallSecondsLeft > 0);
        Assert.False(sent.Founded);
        Assert.True(sent.Capital);

        await March();

        var villages = await Villages(deniz);
        Assert.Equal(2, villages.Count);
        var founded = villages.Single(v => v.Id != home.Id);
        Assert.Equal((clearing.X, clearing.Y, false, false), (founded.X, founded.Y, founded.Capital, founded.Founded));
        Assert.All(founded.Units, unit => Assert.Equal(0, unit.Home));
        Assert.Empty(founded.Movements);
        var origin = villages.Single(v => v.Id == home.Id);
        Assert.True(origin.Founded);
        Assert.Empty(origin.Movements);
        Assert.Contains((await OwnerOf(home.Id), founded.Id), Notifier.Owners);

        // The right is spent for good: another settler has nowhere to go from this village.
        await GiveSettler(home);
        await Fails(Found(deniz, home, await FreeClearing()), HttpStatusCode.BadRequest, "AlreadyFounded");
    }

    [Fact]
    public async Task A_clearing_is_taken_by_a_village_and_by_a_settler_already_heading_there()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        await GiveSettler(home);
        await GiveSettler(away);
        var clearing = await FreeClearing();

        await Fails(Found(deniz, home, (away.X, away.Y)), HttpStatusCode.BadRequest, "ClearingTaken");
        await Fails(Found(deniz, home, (clearing.X + 1, clearing.Y)), HttpStatusCode.BadRequest, "NotAClearing");
        await Succeeds(Found(deniz, home, clearing));
        await Fails(Found(kaya, away, clearing), HttpStatusCode.BadRequest, "ClearingTaken");

        // Kaya's settler never left.
        Assert.Equal(1, (await VillageOf(kaya)).Units.Single(u => u.Id == UnitIds.Settler).Home);
    }

    [Fact]
    public async Task A_settler_that_finds_the_clearing_taken_turns_back_and_the_right_stays_unspent()
    {
        var (deniz, home) = await Player("Deniz");
        await GiveSettler(home);
        var clearing = await FreeClearing();
        await Succeeds(Found(deniz, home, clearing));

        // Somebody settles there while the settler walks.
        await Db(async db =>
        {
            var bandit = Village.Found(World.DefaultId, Guid.NewGuid(), Village.BanditName, clearing.X, clearing.Y, Clock.GetUtcNow());
            bandit.OwnerId = null;
            db.Villages.Add(bandit);
            await db.SaveChangesAsync();
        });
        var walking = Assert.Single((await VillageOf(deniz)).Movements);
        Clock.Advance(TimeSpan.FromSeconds(walking.SecondsLeft + 1));
        await ProcessEvents();

        var back = await VillageOf(deniz);
        var returning = Assert.Single(back.Movements);
        Assert.Equal(("Returning", true), (returning.Kind, returning.Founding));
        Assert.False(back.Founded);

        await March();

        var home2 = await VillageOf(deniz);
        Assert.Empty(home2.Movements);
        Assert.Equal(1, home2.Units.Single(u => u.Id == UnitIds.Settler).Home);
        Assert.False(home2.Founded);
        Assert.Single(await Villages(deniz));
    }

    [Fact]
    public async Task A_settler_can_be_called_back_and_comes_home_whole()
    {
        var (deniz, home) = await Player("Deniz");
        await GiveSettler(home);
        await Succeeds(Found(deniz, home, await FreeClearing()));
        var walking = Assert.Single((await VillageOf(deniz)).Movements);

        await Succeeds(Send(deniz, HttpMethod.Delete, $"/api/villages/{home.Id}/attacks/{walking.Id}"));
        await March();

        var after = await VillageOf(deniz);
        Assert.Empty(after.Movements);
        Assert.Equal(1, after.Units.Single(u => u.Id == UnitIds.Settler).Home);
        Assert.False(after.Founded);
        Assert.Single(await Villages(deniz));
    }

    [Fact]
    public async Task The_settler_cannot_join_an_attack_or_support()
    {
        var (deniz, home) = await Player("Deniz");
        var (_, away) = await Player("Kaya");
        await GiveSettler(home);
        var army = Army.Of((UnitIds.Settler, 1));

        await Fails(
            Post(deniz, $"/api/villages/{home.Id}/attacks", new AttackRequest(away.X, away.Y, army)),
            HttpStatusCode.BadRequest, "SettlerSent");
        await Fails(
            Post(deniz, $"/api/villages/{home.Id}/supports", new SupportRequest(away.X, away.Y, army)),
            HttpStatusCode.BadRequest, "SettlerSent");
    }

    [Fact]
    public async Task A_player_who_holds_only_the_founded_village_still_has_a_capital_nobody_can_take()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        await GiveSettler(home);
        await Succeeds(Found(deniz, home, await FreeClearing()));
        await March();

        // Deniz's founded village is not a capital and can be taken; the first one cannot.
        var founded = (await Villages(deniz)).Single(v => v.Id != home.Id);
        var later = Clock.GetUtcNow().AddDays(30);
        await Db(async db =>
        {
            await db.Villages.Where(v => v.Id == home.Id || v.Id == founded.Id).ExecuteUpdateAsync(set => set
                .SetProperty(v => v.Loyalty, 1).SetProperty(v => v.LoyaltyChangedAt, later));
            await db.Villages.Where(v => v.Id == away.Id).ExecuteUpdateAsync(set => set
                .SetProperty(v => v.Units, Army.Of((UnitIds.Axeman, 80), (UnitIds.Missionary, 2))));
        });

        await Succeeds(Post(kaya, $"/api/villages/{away.Id}/attacks",
            new AttackRequest(home.X, home.Y, Army.Of((UnitIds.Axeman, 40), (UnitIds.Missionary, 1)))));
        await Succeeds(Post(kaya, $"/api/villages/{away.Id}/attacks",
            new AttackRequest(founded.X, founded.Y, Army.Of((UnitIds.Axeman, 40), (UnitIds.Missionary, 1)))));
        await March();

        var mine = await Villages(deniz);
        Assert.Equal([home.Id], mine.Select(v => v.Id).ToList());
        Assert.Equal(2, (await Villages(kaya)).Count);
        // What the village founded stays spent, now that somebody else holds the new village.
        Assert.True(mine.Single().Founded);
        Assert.True((await Villages(kaya)).Single(v => v.Id == founded.Id).Founded is false);
    }

    private async Task<Guid> OwnerOf(Guid villageId)
    {
        var owner = Guid.Empty;
        await Db(async db => owner = (await db.Villages.SingleAsync(v => v.Id == villageId)).OwnerId ?? Guid.Empty);
        return owner;
    }
}
