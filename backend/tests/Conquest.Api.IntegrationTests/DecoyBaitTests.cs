using System.Net;
using System.Net.Http.Json;
using Conquest.Api;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conquest.Api.IntegrationTests;

public sealed class DecoyBaitTests : ConstructionTest
{
    private async Task<(HttpClient Client, VillageResponse Village, Guid Id)> Bait(string name)
    {
        _factory = _factory.WithWebHostBuilder(builder => builder.UseSetting("Decoys:Enabled", "true"));
        var (client, village) = await Player(name);
        Guid id = default;
        await Db(async db => id = await db.Users.Where(u => u.UserName == name).Select(u => u.Id).SingleAsync());
        return (client, village, id);
    }

    private void Wait(Func<DateTimeOffset, bool> until)
    {
        for (var second = 0; second < Decoys.Slot.TotalSeconds * 2; second++)
        {
            if (until(Clock.GetUtcNow()))
            {
                return;
            }

            Clock.Advance(TimeSpan.FromSeconds(1));
        }

        throw new InvalidOperationException("No window found.");
    }

    private async Task<AdminBotDetail> Detail(Guid id)
    {
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IBotSignalService>().FlushAsync(CancellationToken.None);
        }

        var admin = _factory.CreateClient();
        await Succeeds(Post(admin, "/api/catalkopru/login", new AdminLoginRequest(AdminUserName, AdminPassword)));
        return (await admin.GetFromJsonAsync<AdminBotDetail>($"/api/catalkopru/bots/{id}"))!;
    }

    [Fact]
    public async Task A_made_up_attack_is_told_with_a_negative_id_and_the_same_one_on_every_poll()
    {
        var (client, _, id) = await Bait("Deniz");
        Wait(now => Decoys.ActiveAttack(id, now) is not null);

        var first = (await client.GetFromJsonAsync<List<VillageResponse>>("/api/villages"))![0].Movements.Single();
        Clock.Advance(TimeSpan.FromSeconds(30));
        var later = (await client.GetFromJsonAsync<List<VillageResponse>>("/api/villages"))![0].Movements.Single();

        Assert.True(first.Id < 0);
        Assert.Equal("Incoming", first.Kind);
        Assert.Equal(first.Id, later.Id);
        Assert.True(first.SecondsLeft > later.SecondsLeft);
        Assert.DoesNotContain((first.X, first.Y), MapSlots.Cells);
    }

    [Fact]
    public async Task Nothing_is_added_outside_the_windows()
    {
        var (client, village, id) = await Bait("Deniz");
        var started = Clock.GetUtcNow();
        Wait(now => Decoys.ActiveAttack(id, now) is null && !Decoys.ResourcesInflated(id, now));
        var waited = Clock.GetUtcNow() - started;

        var told = (await client.GetFromJsonAsync<List<VillageResponse>>("/api/villages"))![0];

        Assert.Empty(told.Movements);
        Assert.Null(told.Stock);
        // The wood is only what the village made while the clock ran on, not a made-up amount.
        Assert.Equal(village.Resources.Wood + village.PerHour.Wood * waited.TotalHours, told.Resources.Wood, 0);
    }

    [Fact]
    public async Task Nothing_is_added_while_the_bait_is_off()
    {
        var (client, _) = await Player("Deniz");
        Guid id = default;
        await Db(async db => id = await db.Users.Where(u => u.UserName == "Deniz").Select(u => u.Id).SingleAsync());
        Wait(now => Decoys.ActiveAttack(id, now) is not null);

        var told = (await client.GetFromJsonAsync<List<VillageResponse>>("/api/villages"))![0];

        Assert.Empty(told.Movements);
        Assert.Null(told.Stock);
    }

    [Fact]
    public async Task Aiming_at_the_place_the_made_up_attack_came_from_is_caught()
    {
        var (client, village, id) = await Bait("Deniz");
        Wait(now => Decoys.ActiveAttack(id, now) is not null);
        var attack = (await client.GetFromJsonAsync<List<VillageResponse>>("/api/villages"))![0].Movements.Single();

        // Refused, as there is nobody there; the aim is what is noted.
        var units = new int[GameRules.Units.Count];
        units[0] = 1;
        await Post(client, $"/api/villages/{village.Id}/attacks", new AttackRequest(attack.X, attack.Y, units));

        var detail = await Detail(id);

        Assert.Contains(BotScoring.DecoyTargeted, detail.Bot.Reasons);
        Assert.Contains(detail.Events, e => e.Kind == nameof(SampleKind.DecoyShown));
        Assert.Contains(detail.Events, e => e.Kind == nameof(SampleKind.DecoyTargeted));
    }

    [Fact]
    public async Task The_told_stock_is_full_the_real_one_comes_along_and_a_payment_it_does_not_cover_is_caught()
    {
        var (client, village, id) = await Bait("Deniz");
        Wait(now => Decoys.ResourcesInflated(id, now));

        // Broke, so that nothing is affordable for real.
        await Db(db => db.Villages.Where(v => v.Id == village.Id)
            .ExecuteUpdateAsync(v => v.SetProperty(x => x.Wood, 0.0).SetProperty(x => x.Clay, 0.0).SetProperty(x => x.Iron, 0.0)
                .SetProperty(x => x.ResourcesUpdatedAt, Clock.GetUtcNow())));

        var told = (await client.GetFromJsonAsync<List<VillageResponse>>("/api/villages"))![0];
        Assert.True(told.Resources.Wood >= village.Capacity * 0.9);
        Assert.NotNull(told.Stock);
        Assert.True(told.Stock.Wood < told.Resources.Wood);

        var refused = await Build(client, village, BuildingIds.Timber);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);

        var detail = await Detail(id);
        Assert.Contains(detail.Events, e => e.Kind == nameof(SampleKind.DecoyOffered));
        Assert.Contains(BotScoring.DecoyResources, detail.Bot.Reasons);
    }
}
