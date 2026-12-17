using System.Net;
using System.Net.Http.Json;
using Conquest.Application;
using Conquest.Domain.Combat;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Api.IntegrationTests;

public sealed class AdminViewTests : ConstructionTest
{
    private async Task<HttpClient> Admin()
    {
        var client = _factory.CreateClient();
        await Succeeds(Post(client, "/api/catalkopru/login", new AdminLoginRequest(AdminUserName, AdminPassword)));
        return client;
    }

    private Task SetUnits(VillageResponse village, params (int, int)[] units)
    {
        var army = Army.Of(units);
        return Db(db => db.Villages.Where(v => v.Id == village.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, army)));
    }

    private static async Task<AdminVillage> View(HttpClient admin, VillageResponse village) =>
        (await admin.GetFromJsonAsync<AdminVillage>($"/api/catalkopru/villages/{village.Id}"))!;

    private static async Task<AdminMovementPage> Movements(HttpClient admin, string query = "") =>
        (await admin.GetFromJsonAsync<AdminMovementPage>($"/api/catalkopru/movements{query}"))!;

    [Theory]
    [InlineData("/api/catalkopru/players/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/catalkopru/villages/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/catalkopru/movements")]
    [InlineData("/api/catalkopru/feedback")]
    public async Task The_views_are_closed_to_players(string url)
    {
        var (deniz, _) = await Player("Deniz");

        Assert.Equal(HttpStatusCode.Unauthorized, (await deniz.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData("players")]
    [InlineData("villages")]
    public async Task What_does_not_exist_is_not_found(string what)
    {
        var admin = await Admin();

        var response = await admin.GetAsync($"/api/catalkopru/{what}/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Resources_are_the_ones_the_owner_sees_and_not_the_stored_ones()
    {
        var (deniz, home) = await Player("Deniz");
        var admin = await Admin();
        await Db(db => db.Villages.Where(v => v.Id == home.Id)
            .ExecuteUpdateAsync(set => set
                .SetProperty(v => v.Wood, 100)
                .SetProperty(v => v.Clay, 200)
                .SetProperty(v => v.Iron, 300)
                .SetProperty(v => v.ResourcesUpdatedAt, Clock.GetUtcNow())));
        Clock.Advance(TimeSpan.FromHours(3));

        var seen = (await VillageOf(deniz)).Resources;
        var view = await View(admin, home);

        Assert.True(seen.Wood > 100);
        Assert.Equal(new AdminResources(seen.Wood, seen.Clay, seen.Iron), view.Resources);
        await Db(async db => Assert.Equal(100, (await db.Villages.SingleAsync(v => v.Id == home.Id)).Wood));
    }

    [Fact]
    public async Task Troops_are_told_apart_by_where_they_are()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        await SetUnits(home, (UnitIds.Spearman, 100));
        await SetUnits(away, (UnitIds.Spearman, 40));

        await Succeeds(Post(deniz, $"/api/villages/{home.Id}/supports",
            new SupportRequest(away.X, away.Y, Army.Of((UnitIds.Spearman, 30)))));
        await Succeeds(Post(kaya, $"/api/villages/{away.Id}/supports",
            new SupportRequest(home.X, home.Y, Army.Of((UnitIds.Spearman, 15)))));
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();
        await Succeeds(Post(deniz, $"/api/villages/{home.Id}/supports",
            new SupportRequest(away.X, away.Y, Army.Of((UnitIds.Spearman, 20)))));
        await Db(async db =>
        {
            db.TrainingOrders.Add(new TrainingOrder
            {
                VillageId = home.Id,
                UnitId = UnitIds.Spearman,
                BuildingId = 8,
                Remaining = 7,
                UnitSeconds = 3600,
                DueAt = Clock.GetUtcNow().AddDays(1),
            });
            await db.SaveChangesAsync();
        });

        await Succeeds(Post(kaya, $"/api/villages/{away.Id}/supports",
            new SupportRequest(home.X, home.Y, Army.Of((UnitIds.Spearman, 5)))));

        var admin = await Admin();
        var view = await View(admin, home);

        var incoming = Assert.Single(view.Incoming);
        Assert.Equal(("Support", "Kaya", 5), (incoming.Kind, incoming.Village.Owner, incoming.Units[UnitIds.Spearman - 1]));

        int Spearmen(int[] units) => units[UnitIds.Spearman - 1];
        Assert.Equal(50, Spearmen(view.Home));
        Assert.Equal(7, Spearmen(view.InTraining));
        Assert.Equal(20, Spearmen(view.Marching));
        var abroad = Assert.Single(view.Abroad);
        Assert.Equal((away.Id, "Kaya", 30), (abroad.Village.Id, abroad.Village.Owner, Spearmen(abroad.Units)));
        var hosting = Assert.Single(view.Hosting);
        Assert.Equal((away.Id, "Kaya", 15), (hosting.Village.Id, hosting.Village.Owner, Spearmen(hosting.Units)));
        Assert.Equal(7, Assert.Single(view.Training).Remaining);
    }

    [Fact]
    public async Task A_player_is_shown_with_their_villages_and_all_of_their_own_troops()
    {
        var (deniz, home) = await Player("Deniz");
        var (_, away) = await Player("Kaya");
        await SetUnits(home, (UnitIds.Spearman, 100));
        await Succeeds(Post(deniz, $"/api/villages/{home.Id}/supports",
            new SupportRequest(away.X, away.Y, Army.Of((UnitIds.Spearman, 30)))));
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();
        await Succeeds(Post(deniz, $"/api/villages/{home.Id}/supports",
            new SupportRequest(away.X, away.Y, Army.Of((UnitIds.Spearman, 20)))));
        var admin = await Admin();
        var id = (await View(admin, home)).Village.OwnerId;

        var detail = await admin.GetFromJsonAsync<AdminPlayerDetail>($"/api/catalkopru/players/{id}");

        Assert.Equal("Deniz", detail!.Player.UserName);
        var village = Assert.Single(detail.Villages);
        Assert.Equal((home.Id, 100), (village.Id, village.Units[UnitIds.Spearman - 1]));
    }

    [Fact]
    public async Task A_bandit_village_can_be_looked_at()
    {
        var (_, home) = await Player("Deniz");
        await Db(db => db.Villages.Where(v => v.Id == home.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.OwnerId, (Guid?)null)));

        var view = await View(await Admin(), home);

        Assert.Null(view.Village.Owner);
    }

    [Fact]
    public async Task Movements_tell_who_goes_where_and_can_be_filtered()
    {
        var (_, home) = await Player("Deniz");
        var (_, away) = await Player("Kaya");
        var (_, third) = await Player("Toprak");
        var now = Clock.GetUtcNow();
        ArmyMovement Army_(Guid from, Guid to, int minutes, bool returning = false, bool support = false) => new()
        {
            VillageId = from,
            TargetVillageId = to,
            Units = Army.Of((UnitIds.Spearman, minutes)),
            Returning = returning,
            Support = support,
            SentAt = now,
            TravelSeconds = minutes * 60,
            DueAt = now.AddMinutes(minutes),
        };
        await Db(async db =>
        {
            db.Movements.Add(Army_(home.Id, away.Id, 10));
            db.Movements.Add(Army_(away.Id, third.Id, 20, support: true));
            db.Movements.Add(Army_(third.Id, away.Id, 40, returning: true));
            db.Trades.Add(new MerchantTrip
            {
                VillageId = third.Id,
                TargetVillageId = away.Id,
                Merchants = 1,
                Wood = 500,
                SentAt = now,
                TravelSeconds = 1800,
                DueAt = now.AddMinutes(30),
            });
            await db.SaveChangesAsync();
        });
        var admin = await Admin();

        var all = await Movements(admin);
        Assert.Equal(4, all.Total);
        Assert.Equal(["Attack", "Support", "Trade", "Return"], all.Movements.Select(m => m.Kind));
        var attack = all.Movements[0];
        Assert.Equal(("Deniz", "Kaya", 10), (attack.Home.Owner, attack.Target.Owner, attack.Units![UnitIds.Spearman - 1]));
        Assert.Null(all.Movements[2].Units);
        Assert.Equal(500, all.Movements[2].Resources.Wood);

        foreach (var kind in Enum.GetNames<AdminMovementKind>())
        {
            var filtered = await Movements(admin, $"?kind={kind}");
            Assert.Equal(1, filtered.Total);
            Assert.Equal(kind, Assert.Single(filtered.Movements).Kind);
        }

        Assert.Equal(["Attack"], (await Movements(admin, "?player=den")).Movements.Select(m => m.Kind));
        Assert.Equal(["Support", "Trade", "Return"], (await Movements(admin, "?player=topr")).Movements.Select(m => m.Kind));
        Assert.Empty((await Movements(admin, "?player=topr&kind=Attack")).Movements);
        Assert.Empty((await Movements(admin, "?page=2")).Movements);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("7")]
    public async Task An_unknown_kind_of_movement_is_refused(string kind)
    {
        var admin = await Admin();

        await Fails(admin.GetAsync($"/api/catalkopru/movements?kind={kind}"), HttpStatusCode.BadRequest, "InvalidKind");
    }

    [Fact]
    public async Task Reports_are_listed_by_kind_and_player()
    {
        var (deniz, _) = await Player("Deniz");
        await Player("Ayse");
        var admin = await Admin();
        Guid denizId = default, ayseId = default;
        await Db(async db =>
        {
            denizId = (await db.Users.SingleAsync(u => u.UserName == "Deniz")).Id;
            ayseId = (await db.Users.SingleAsync(u => u.UserName == "Ayse")).Id;
            var at = DateTimeOffset.UtcNow;
            db.BattleReports.Add(new BattleReport
            {
                At = at, AttackerId = denizId, DefenderId = ayseId, AttackerVillage = "A", DefenderVillage = "B",
            });
            db.BattleReports.Add(new BattleReport
            {
                At = at, AttackerId = null, DefenderId = ayseId, AttackerVillage = "A", DefenderVillage = "B",
            });
            db.TradeReports.Add(new TradeReport
            {
                At = at, SenderId = ayseId, ReceiverId = denizId, SenderVillage = "B", ReceiverVillage = "A", Wood = 5,
            });
            await db.SaveChangesAsync();
        });

        async Task<AdminReportPage> Reports(string query) =>
            (await admin.GetFromJsonAsync<AdminReportPage>($"/api/catalkopru/reports{query}"))!;

        Assert.Equal(3, (await Reports("")).Total);
        Assert.Equal(["Attack"], (await Reports("?kind=Attack")).Reports.Select(r => r.Kind));
        Assert.Equal(["Support"], (await Reports("?kind=Support")).Reports.Select(r => r.Kind));
        var trade = Assert.Single((await Reports("?kind=Trade")).Reports);
        Assert.Equal(("Ayse", "Deniz", 5), (trade.FromPlayer, trade.ToPlayer, (int)trade.Resources.Wood));
        Assert.Equal(2, (await Reports("?player=deni")).Total);
        Assert.Equal(0, (await Reports("?player=nobody")).Total);
        Assert.Equal(HttpStatusCode.Unauthorized, (await deniz.GetAsync("/api/catalkopru/reports")).StatusCode);
        await Fails(admin.GetAsync("/api/catalkopru/reports?kind=7"), HttpStatusCode.BadRequest, "InvalidKind");
    }
}
