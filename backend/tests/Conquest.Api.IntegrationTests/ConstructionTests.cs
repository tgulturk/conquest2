using System.Net;
using System.Net.Http.Json;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conquest.Api.IntegrationTests;

public abstract class ConstructionTest : ApiTest
{
    protected async Task<(HttpClient Client, VillageResponse Village)> Player(string name)
    {
        var client = _factory.CreateClient();
        await Succeeds(Register(client, name));
        var link = await LastLink($"{name}@example.test");
        await Succeeds(Post(client, "/api/auth/confirm-email", new ConfirmEmailRequest(link.UserId, link.Token)));
        await Succeeds(Login(client, name));
        return (client, await VillageOf(client));
    }

    protected static async Task<VillageResponse> VillageOf(HttpClient client) =>
        Assert.Single((await client.GetFromJsonAsync<List<VillageResponse>>("/api/villages"))!);

    protected static string Constructions(VillageResponse village) => $"/api/villages/{village.Id}/constructions";

    protected static Task<HttpResponseMessage> Build(HttpClient client, VillageResponse village, int buildingId) =>
        Post(client, Constructions(village), new BuildRequest(buildingId));

    protected static Task<HttpResponseMessage> Cancel(HttpClient client, VillageResponse village, long orderId) =>
        Send(client, HttpMethod.Delete, $"{Constructions(village)}/{orderId}");

    protected async Task ProcessEvents()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IEventProcessor>().ProcessDueAsync(default);
    }
}

public sealed class OfflineConstructionTests : ConstructionTest
{
    protected override bool RunEventWorker => true;

    [Fact]
    public async Task Construction_completes_on_time_while_the_player_is_away()
    {
        var (client, village) = await Player("Deniz");
        await Succeeds(Build(client, village, BuildingIds.Timber));
        Notifier.Villages.Clear();
        var order = (await VillageOf(client)).Queue.Single();

        // Nobody makes a request from here on.
        Clock.Advance(TimeSpan.FromHours(1));
        for (var i = 0; i < 100 && Notifier.Villages.IsEmpty; i++)
        {
            await Task.Delay(100);
        }

        await Db(async db =>
        {
            var stored = await db.Villages.Include(v => v.Buildings).SingleAsync(v => !v.IsObelisk);
            Assert.Equal(2, stored.LevelOf(BuildingIds.Timber));
            Assert.Empty(await db.Events.ToListAsync());

            // Saved as of the completion, not as of when the worker got to it.
            var expected = village.Resources.Wood - GameRules.Price(BuildingIds.Timber, 2).Wood
                + GameRules.HourlyProduction(1) * Math.Round(order.SecondsLeft) / 3600;
            Assert.Equal(expected, stored.Wood, 2);
        });
        Assert.Equal(village.Id, Assert.Single(Notifier.Villages));
    }
}

public sealed class ConstructionTests : ConstructionTest
{
    [Fact]
    public async Task The_same_resources_cannot_be_spent_twice_by_simultaneous_requests()
    {
        var (client, village) = await Player("Deniz");
        var cost = GameRules.Price(BuildingIds.Timber, 2);
        await Db(db => db.Villages.ExecuteUpdateAsync(set => set
            .SetProperty(v => v.Wood, cost.Wood)
            .SetProperty(v => v.Clay, cost.Clay)
            .SetProperty(v => v.Iron, cost.Iron)));
        var token = await CsrfToken(client);

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Send(
            client, HttpMethod.Post, Constructions(village),
            JsonContent.Create(new BuildRequest(BuildingIds.Timber)), token)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NoContent);
        await Fails(
            Task.FromResult(responses.Single(r => r.StatusCode != HttpStatusCode.NoContent)),
            HttpStatusCode.BadRequest, "NotEnoughResources");
        await Db(async db =>
        {
            Assert.Single(await db.Events.ToListAsync());
            Assert.Equal(0, (await db.Villages.SingleAsync(v => !v.IsObelisk)).Wood, 3);
        });
    }

    [Fact]
    public async Task A_stale_copy_of_a_village_cannot_be_saved()
    {
        await Player("Deniz");

        await Db(async first => await Db(async second =>
        {
            var one = await first.Villages.SingleAsync(v => !v.IsObelisk);
            var other = await second.Villages.SingleAsync(v => !v.IsObelisk);
            one.Wood -= 700;
            other.Wood -= 700;

            await first.SaveChangesAsync();
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        }));
    }

    [Fact]
    public async Task The_queue_holds_two_orders_and_cancelling_refunds_and_reschedules()
    {
        var (client, village) = await Player("Deniz");
        await Succeeds(Build(client, village, BuildingIds.Timber));
        await Succeeds(Build(client, village, BuildingIds.Clay));
        await Fails(Build(client, village, BuildingIds.Iron), HttpStatusCode.BadRequest, "QueueFull");
        var before = await VillageOf(client);

        await Succeeds(Cancel(client, village, before.Queue[0].Id));

        var after = await VillageOf(client);
        var refund = GameRules.Price(BuildingIds.Timber, 2);
        Assert.Equal(before.Resources.Wood + refund.Wood * 0.75, after.Resources.Wood, 2);
        var moved = Assert.Single(after.Queue);
        Assert.Equal(before.Queue[1].SecondsLeft - before.Queue[0].SecondsLeft, moved.SecondsLeft, 2);
    }

    [Fact]
    public async Task A_finished_order_cannot_be_cancelled()
    {
        var (client, village) = await Player("Deniz");
        await Succeeds(Build(client, village, BuildingIds.Timber));
        var order = (await VillageOf(client)).Queue.Single();

        Clock.Advance(TimeSpan.FromHours(1));

        await Fails(Cancel(client, village, order.Id), HttpStatusCode.NotFound, "NotFound");
        Assert.Equal(2, (await VillageOf(client)).Buildings.Single(b => b.Id == BuildingIds.Timber).Level);
        await ProcessEvents();
        await Db(async db => Assert.Empty(await db.Events.ToListAsync()));
    }

    [Fact]
    public async Task Nobody_else_can_build_or_cancel_in_a_village()
    {
        var (owner, village) = await Player("Deniz");
        var (stranger, _) = await Player("Other");
        await Succeeds(Build(owner, village, BuildingIds.Timber));
        var order = (await VillageOf(owner)).Queue.Single();

        await Fails(Build(stranger, village, BuildingIds.Clay), HttpStatusCode.NotFound, "NotFound");
        await Fails(Cancel(stranger, village, order.Id), HttpStatusCode.NotFound, "NotFound");

        Assert.Single((await VillageOf(owner)).Queue);
    }

    [Fact]
    public async Task The_hub_refuses_pages_of_other_origins()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("Origin", "http://evil.example");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(GameHub.Path)).StatusCode);
    }
}
