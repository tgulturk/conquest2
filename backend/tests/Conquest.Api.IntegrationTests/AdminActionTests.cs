using System.Net;
using System.Net.Http.Json;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Combat;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Api.IntegrationTests;

public sealed class AdminActionTests : ConstructionTest
{
    private async Task<HttpClient> Admin()
    {
        var client = _factory.CreateClient();
        await Succeeds(Post(client, "/api/catalkopru/login", new AdminLoginRequest(AdminUserName, AdminPassword)));
        return client;
    }

    // The admin's CSRF token is its own; the shared Post asks for a player's.
    private static async Task<HttpResponseMessage> Act(HttpClient admin, string path, object? body = null)
    {
        var csrf = await admin.GetFromJsonAsync<CsrfResponse>("/api/catalkopru/csrf");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/catalkopru/{path}");
        request.Headers.Add("X-XSRF-TOKEN", csrf!.Token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await admin.SendAsync(request);
    }

    private Task SetUnits(VillageResponse village, params (int, int)[] units)
    {
        var army = Army.Of(units);
        return Db(db => db.Villages.Where(v => v.Id == village.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, army)));
    }

    // PostgreSQL keeps microseconds, the clock has more.
    private static void Same(DateTimeOffset expected, DateTimeOffset actual) =>
        Assert.Equal(expected, actual, TimeSpan.FromMilliseconds(1));

    private async Task<Village> Stored(Guid villageId)
    {
        Village? village = null;
        await Db(async db => village = await db.Villages.Include(v => v.Buildings).SingleAsync(v => v.Id == villageId));
        return village!;
    }

    [Theory]
    [InlineData("villages/00000000-0000-0000-0000-000000000001/resources")]
    [InlineData("villages/00000000-0000-0000-0000-000000000001/units")]
    [InlineData("villages/00000000-0000-0000-0000-000000000001/buildings")]
    [InlineData("villages/00000000-0000-0000-0000-000000000001/construction/1/finish")]
    [InlineData("villages/00000000-0000-0000-0000-000000000001/training/1/finish")]
    [InlineData("villages/00000000-0000-0000-0000-000000000001/research/1/finish")]
    [InlineData("movements/1/arrive")]
    [InlineData("world/speed")]
    public async Task The_actions_are_closed_to_players(string path)
    {
        var (deniz, _) = await Player("Deniz");

        var response = await Post(deniz, $"/api/catalkopru/{path}", new { });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Resources_are_set_as_of_now_even_above_the_warehouse()
    {
        var (deniz, home) = await Player("Deniz");
        var admin = await Admin();
        Clock.Advance(TimeSpan.FromHours(3));

        await Succeeds(Act(admin, $"villages/{home.Id}/resources", new SetResourcesRequest(999_999, 12, 0)));

        var village = await Stored(home.Id);
        Assert.Equal((999_999d, 12d, 0d), (village.Wood, village.Clay, village.Iron));
        Same(Clock.GetUtcNow(), village.ResourcesUpdatedAt);
        Assert.Equal(999_999, (await VillageOf(deniz)).Resources.Wood);
    }

    [Fact]
    public async Task Negative_resources_are_refused()
    {
        var (_, home) = await Player("Deniz");
        var admin = await Admin();

        await Fails(Act(admin, $"villages/{home.Id}/resources", new SetResourcesRequest(100, -1, 100)),
            HttpStatusCode.BadRequest, "InvalidAmount");
    }

    [Fact]
    public async Task Only_the_troops_at_home_are_changed()
    {
        var (deniz, home) = await Player("Deniz");
        var (_, away) = await Player("Kaya");
        await SetUnits(home, (UnitIds.Spearman, 100));
        await Succeeds(Post(deniz, $"/api/villages/{home.Id}/supports",
            new SupportRequest(away.X, away.Y, Army.Of((UnitIds.Spearman, 30)))));

        var admin = await Admin();
        var wanted = Army.Of((UnitIds.Spearman, 5_000));
        await Succeeds(Act(admin, $"villages/{home.Id}/units", new SetUnitsRequest(wanted)));

        Assert.Equal(wanted, (await Stored(home.Id)).Units);
        await Db(async db => Assert.Equal(30, (await db.Movements.SingleAsync()).Units[UnitIds.Spearman - 1]));
    }

    [Fact]
    public async Task Building_levels_can_be_set_added_and_razed()
    {
        var (_, home) = await Player("Deniz");
        var admin = await Admin();

        await Succeeds(Act(admin, $"villages/{home.Id}/buildings", new SetBuildingsRequest([
            new AdminBuilding(BuildingIds.Timber, 7),
            new AdminBuilding(BuildingIds.Smithy, 3),
            new AdminBuilding(BuildingIds.Wall, 0),
        ])));

        var stored = await Stored(home.Id);
        Assert.Equal(7, stored.LevelOf(BuildingIds.Timber));
        Assert.Equal(3, stored.LevelOf(BuildingIds.Smithy));
        Assert.Equal(0, stored.LevelOf(BuildingIds.Wall));
    }

    [Fact]
    public async Task Unknown_buildings_and_levels_out_of_range_are_refused()
    {
        var (_, home) = await Player("Deniz");
        var admin = await Admin();

        await Fails(Act(admin, $"villages/{home.Id}/buildings", new SetBuildingsRequest([new AdminBuilding(999, 1)])),
            HttpStatusCode.BadRequest, "InvalidBuilding");
        await Fails(Act(admin, $"villages/{home.Id}/buildings", new SetBuildingsRequest([new AdminBuilding(BuildingIds.Main, 0)])),
            HttpStatusCode.BadRequest, "InvalidLevel");
        await Fails(Act(admin, $"villages/{home.Id}/buildings", new SetBuildingsRequest([new AdminBuilding(BuildingIds.Timber, 1000)])),
            HttpStatusCode.BadRequest, "InvalidLevel");
    }

    [Fact]
    public async Task A_negative_or_incomplete_count_of_troops_is_refused()
    {
        var (_, home) = await Player("Deniz");
        await SetUnits(home, (UnitIds.Spearman, 7));
        var admin = await Admin();

        await Fails(Act(admin, $"villages/{home.Id}/units", new SetUnitsRequest(Army.Of((UnitIds.Spearman, -1)))),
            HttpStatusCode.BadRequest, "InvalidCount");
        await Fails(Act(admin, $"villages/{home.Id}/units", new SetUnitsRequest([1, 2])),
            HttpStatusCode.BadRequest, "InvalidCount");
        Assert.Equal(7, (await Stored(home.Id)).Units[UnitIds.Spearman - 1]);
    }

    [Fact]
    public async Task A_bandit_village_can_be_changed()
    {
        var (_, home) = await Player("Deniz");
        await Db(db => db.Villages.Where(v => v.Id == home.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.OwnerId, (Guid?)null)));

        await Succeeds(Act(await Admin(), $"villages/{home.Id}/resources", new SetResourcesRequest(1, 2, 3)));
    }

    [Fact]
    public async Task Finishing_a_construction_takes_those_ahead_with_it_and_rechains_those_behind()
    {
        var (_, home) = await Player("Deniz");
        var start = Clock.GetUtcNow();
        var level = (await Stored(home.Id)).LevelOf(BuildingIds.Timber);
        ConstructionOrder Order(int building, int target, int hour) => new()
        {
            VillageId = home.Id,
            BuildingId = building,
            TargetLevel = target,
            DurationSeconds = 3600,
            StartsAt = start.AddHours(hour),
            DueAt = start.AddHours(hour + 1),
        };
        ConstructionOrder[] orders =
        [
            Order(BuildingIds.Timber, level + 1, 0),
            Order(BuildingIds.Timber, level + 2, 1),
            Order(BuildingIds.Clay, 20, 2),
            Order(BuildingIds.Iron, 20, 3),
        ];
        await Db(async db =>
        {
            // One by one, so that the ids follow the queue.
            foreach (var order in orders)
            {
                db.ConstructionOrders.Add(order);
                await db.SaveChangesAsync();
            }
        });
        var admin = await Admin();
        Clock.Advance(TimeSpan.FromMinutes(10));
        var now = Clock.GetUtcNow();

        await Succeeds(Act(admin, $"villages/{home.Id}/construction/{orders[1].Id}/finish"));

        await Db(async db =>
        {
            var queue = await db.ConstructionOrders.OrderBy(o => o.Id).ToListAsync();
            Same(now, queue[0].DueAt);
            Same(now, queue[1].DueAt);
            Same(now, queue[2].StartsAt);
            Same(now.AddHours(1), queue[2].DueAt);
            Same(now.AddHours(1), queue[3].StartsAt);
            Same(now.AddHours(2), queue[3].DueAt);
        });

        await ProcessEvents();

        Assert.Equal(level + 2, (await Stored(home.Id)).LevelOf(BuildingIds.Timber));
        await Db(async db => Assert.Equal(2, await db.ConstructionOrders.CountAsync()));
    }

    [Fact]
    public async Task Finishing_a_batch_trains_all_of_it_and_moves_the_next_batch_up()
    {
        var (_, home) = await Player("Deniz");
        var start = Clock.GetUtcNow();
        TrainingOrder Batch(int remaining, TimeSpan due) => new()
        {
            VillageId = home.Id,
            UnitId = UnitIds.Spearman,
            BuildingId = 7,
            Remaining = remaining,
            UnitSeconds = 600,
            DueAt = start + due,
        };
        var first = Batch(12, TimeSpan.FromMinutes(10));
        var second = Batch(3, TimeSpan.FromMinutes(130));
        await Db(async db =>
        {
            db.TrainingOrders.Add(first);
            await db.SaveChangesAsync();
            db.TrainingOrders.Add(second);
            await db.SaveChangesAsync();
        });
        var admin = await Admin();
        Clock.Advance(TimeSpan.FromMinutes(1));

        await Succeeds(Act(admin, $"villages/{home.Id}/training/{first.Id}/finish"));

        Assert.Equal(12, (await Stored(home.Id)).Units[UnitIds.Spearman - 1]);
        await Db(async db =>
        {
            var left = await db.TrainingOrders.SingleAsync();
            Assert.Equal((second.Id, 3), (left.Id, left.Remaining));
            Same(Clock.GetUtcNow().AddSeconds(600), left.DueAt);
        });
    }

    [Fact]
    public async Task A_research_can_be_finished()
    {
        var (_, home) = await Player("Deniz");
        var order = new ResearchOrder
        {
            VillageId = home.Id,
            UnitId = UnitIds.Spearman,
            DueAt = Clock.GetUtcNow().AddDays(1),
        };
        await Db(async db =>
        {
            db.ResearchOrders.Add(order);
            await db.SaveChangesAsync();
        });

        await Succeeds(Act(await Admin(), $"villages/{home.Id}/research/{order.Id}/finish"));
        await ProcessEvents();

        Assert.Contains(UnitIds.Spearman, (await Stored(home.Id)).Researched);
        await Db(async db => Assert.False(await db.ResearchOrders.AnyAsync()));
    }

    [Theory]
    [InlineData("construction")]
    [InlineData("training")]
    [InlineData("research")]
    public async Task An_order_that_is_not_there_cannot_be_finished(string what)
    {
        var (_, home) = await Player("Deniz");

        var response = await Act(await Admin(), $"villages/{home.Id}/{what}/987654/finish");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_hurried_attack_is_fought_as_any_other_and_its_return_is_hurried_separately()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        await SetUnits(home, (UnitIds.Spearman, 500));
        var now = Clock.GetUtcNow();
        var attack = new ArmyMovement
        {
            VillageId = home.Id,
            TargetVillageId = away.Id,
            Units = Army.Of((UnitIds.Spearman, 500)),
            SentAt = now,
            TravelSeconds = 36_000,
            DueAt = now.AddHours(10),
        };
        await Db(async db =>
        {
            db.Movements.Add(attack);
            await db.SaveChangesAsync();
        });
        var admin = await Admin();

        await ProcessEvents();
        await Db(async db => Assert.False(await db.BattleReports.AnyAsync()));

        await Succeeds(Act(admin, $"movements/{attack.Id}/arrive"));
        await ProcessEvents();

        long returning = 0;
        await Db(async db =>
        {
            var report = await db.BattleReports.SingleAsync();
            var owners = await db.Villages.ToDictionaryAsync(v => v.Id, v => v.OwnerId);
            Assert.Equal((owners[home.Id], owners[away.Id]), (report.AttackerId, report.DefenderId));
            var back = await db.Movements.SingleAsync();
            Assert.True(back.Returning);
            Assert.True(back.DueAt > now.AddHours(9));
            returning = back.Id;
        });

        await Succeeds(Act(admin, $"movements/{returning}/arrive"));
        await ProcessEvents();

        await Db(async db => Assert.False(await db.Movements.AnyAsync()));
    }

    [Fact]
    public async Task Merchants_can_be_hurried()
    {
        var (_, home) = await Player("Deniz");
        var (_, away) = await Player("Kaya");
        var now = Clock.GetUtcNow();
        var trip = new MerchantTrip
        {
            VillageId = home.Id,
            TargetVillageId = away.Id,
            Merchants = 1,
            Wood = 100,
            SentAt = now,
            TravelSeconds = 36_000,
            DueAt = now.AddHours(10),
        };
        await Db(async db =>
        {
            db.Trades.Add(trip);
            await db.SaveChangesAsync();
        });

        await Succeeds(Act(await Admin(), $"movements/{trip.Id}/arrive"));

        await Db(async db => Same(now, (await db.Trades.SingleAsync()).DueAt));
    }

    [Fact]
    public async Task Only_armies_and_merchants_can_be_hurried()
    {
        var (_, home) = await Player("Deniz");
        var order = new ResearchOrder
        {
            VillageId = home.Id,
            UnitId = UnitIds.Spearman,
            DueAt = Clock.GetUtcNow().AddDays(1),
        };
        await Db(async db =>
        {
            db.ResearchOrders.Add(order);
            await db.SaveChangesAsync();
        });

        var response = await Act(await Admin(), $"movements/{order.Id}/arrive");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_new_speed_does_not_change_what_was_produced_before_it()
    {
        var (deniz, home) = await Player("Deniz");
        var admin = await Admin();
        await Db(db => db.Villages.Where(v => v.Id == home.Id)
            .ExecuteUpdateAsync(set => set
                .SetProperty(v => v.Wood, 0)
                .SetProperty(v => v.ResourcesUpdatedAt, Clock.GetUtcNow())));
        var hourly = GameRules.HourlyProduction((await Stored(home.Id)).LevelOf(BuildingIds.Timber));
        Clock.Advance(TimeSpan.FromHours(3));

        await Succeeds(Act(admin, "world/speed", new SetSpeedRequest(2)));

        Assert.Equal(2, (await admin.GetFromJsonAsync<AdminWorld>("/api/catalkopru/world"))!.Speed);
        Assert.Equal(3 * hourly, (await Stored(home.Id)).Wood, 3);
        Assert.Equal(3 * hourly, (await VillageOf(deniz)).Resources.Wood, 0.5);

        Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(5 * hourly, (await VillageOf(deniz)).Resources.Wood, 0.5);
    }

    [Fact]
    public async Task A_new_speed_does_not_change_the_loyalty_recovered_before_it()
    {
        var (_, home) = await Player("Deniz");
        var admin = await Admin();
        var start = Clock.GetUtcNow();
        await Db(db => db.Villages.Where(v => v.Id == home.Id)
            .ExecuteUpdateAsync(set => set
                .SetProperty(v => v.Loyalty, 40)
                .SetProperty(v => v.LoyaltyChangedAt, start)));
        Clock.Advance(TimeSpan.FromHours(3.5));
        var now = Clock.GetUtcNow();

        await Succeeds(Act(admin, "world/speed", new SetSpeedRequest(2)));

        var village = await Stored(home.Id);
        Assert.Equal(43, village.LoyaltyAt(now, 2));
        // Half a point was on its way, and takes a quarter of an hour at the new speed.
        Assert.Equal(43, village.LoyaltyAt(now.AddMinutes(14), 2));
        Assert.Equal(44, village.LoyaltyAt(now.AddMinutes(16), 2));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    [InlineData(100_000)]
    public async Task A_speed_that_makes_no_sense_is_refused(double speed)
    {
        await Fails(Act(await Admin(), "world/speed", new SetSpeedRequest(speed)),
            HttpStatusCode.BadRequest, "InvalidSpeed");
    }

    [Fact]
    public async Task The_trade_ministry_starts_from_the_defaults_and_follows_what_the_admin_sets()
    {
        var admin = await Admin();
        Assert.Equal(
            ExchangeSettings.Default,
            (await admin.GetFromJsonAsync<AdminWorld>("/api/catalkopru/world"))!.Exchange);

        await Succeeds(Act(admin, "world/exchange", new ExchangeRequest(false, 8, 2, 250)));

        Assert.Equal(
            new ExchangeSettings(false, 8, 2, 250),
            (await admin.GetFromJsonAsync<AdminWorld>("/api/catalkopru/world"))!.Exchange);
    }

    [Theory]
    [InlineData(0, 1.5, 100)]
    [InlineData(101, 1.5, 100)]
    [InlineData(5, 0.5, 100)]
    [InlineData(5, 11, 100)]
    [InlineData(5, 1.5, 0)]
    [InlineData(5, 1.5, 10_001)]
    public async Task A_trade_ministry_setting_that_makes_no_sense_is_refused(int distance, double rate, int minimum)
    {
        await Fails(Act(await Admin(), "world/exchange", new ExchangeRequest(true, distance, rate, minimum)),
            HttpStatusCode.BadRequest, "InvalidExchange");
    }
}
