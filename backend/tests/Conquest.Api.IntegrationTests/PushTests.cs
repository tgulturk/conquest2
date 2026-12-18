using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using Conquest.Api;
using Conquest.Application;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conquest.Api.IntegrationTests;

public sealed class PushTests : ConstructionTest
{
    private readonly FakeTransport _transport = new();

    protected override void ConfigureServices(IServiceCollection services) =>
        services.AddSingleton<IPushTransport>(_transport);

    private sealed class FakeTransport : IPushTransport
    {
        public List<(string Endpoint, string Payload)> Sent { get; } = [];
        public bool Gone { get; set; }

        public Task<bool> SendAsync(PushTarget target, string payload, PushKeyPair keys, CancellationToken cancellationToken)
        {
            Sent.Add((target.Endpoint, payload));
            return Task.FromResult(!Gone);
        }
    }

    private static PushSubscribeRequest Browser(string endpoint = "https://fcm.googleapis.com/fcm/send/abc") =>
        new(endpoint, Base64Url.EncodeToString(new byte[65]), Base64Url.EncodeToString(new byte[16]));

    private static Task<HttpResponseMessage> Subscribe(HttpClient client, PushSubscribeRequest request) =>
        Send(client, HttpMethod.Put, "/api/push/subscription", JsonContent.Create(request));

    private async Task<T> With<T>(Func<ConquestDbContext, Task<T>> read)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<ConquestDbContext>());
    }

    private Task<List<string>> Queued() =>
        With(db => db.OutboxPushes.OrderBy(p => p.Id).Select(p => p.Title).ToListAsync());

    private async Task Dispatch()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPushDispatcher>().DispatchPendingAsync(default);
    }

    private async Task ProcessAt(DateTimeOffset until)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IEventProcessor>().ProcessDueAsync(until, default);
    }

    private static Task<HttpResponseMessage> Message(HttpClient from, string to) =>
        Post(from, "/api/messages", new { to, subject = "Selam", body = "merhaba" });

    [Fact]
    public async Task The_key_is_made_once()
    {
        var (deniz, _) = await Player("Deniz");
        var first = (await deniz.GetFromJsonAsync<PushKeyResponse>("/api/push/key"))!.PublicKey;
        Assert.Equal(65, Base64Url.DecodeFromChars(first).Length);
        Assert.Equal(first, (await deniz.GetFromJsonAsync<PushKeyResponse>("/api/push/key"))!.PublicKey);
    }

    [Theory]
    [InlineData("http://fcm.googleapis.com/x")]
    [InlineData("https://127.0.0.1/x")]
    [InlineData("https://fcm.googleapis.com.evil.test/x")]
    [InlineData("https://fcm.googleapis.com:8443/x")]
    public async Task Only_the_push_services_of_browsers_are_accepted(string endpoint)
    {
        var (deniz, _) = await Player("Deniz");
        await Fails(Subscribe(deniz, Browser(endpoint)), HttpStatusCode.BadRequest, "InvalidSubscription");
    }

    [Fact]
    public async Task A_browser_belongs_to_whoever_subscribed_it_last_and_only_they_can_remove_it()
    {
        var (deniz, _) = await Player("Deniz");
        var (other, _) = await Player("Other");
        await Succeeds(Subscribe(deniz, Browser()));
        await Succeeds(Subscribe(other, Browser()));

        await Succeeds(Message(other, "Deniz"));
        Assert.Empty(await Queued());

        var remove = new PushUnsubscribeRequest(Browser().Endpoint);
        await Succeeds(Send(deniz, HttpMethod.Delete, "/api/push/subscription", JsonContent.Create(remove)));
        Assert.Equal(1, await With(db => db.PushSubscriptions.CountAsync()));
        await Succeeds(Send(other, HttpMethod.Delete, "/api/push/subscription", JsonContent.Create(remove)));
        Assert.Equal(0, await With(db => db.PushSubscriptions.CountAsync()));
    }

    [Fact]
    public async Task A_message_is_queued_sent_once_and_a_dead_subscription_is_dropped()
    {
        var (deniz, _) = await Player("Deniz");
        var (other, _) = await Player("Other");
        await Succeeds(Subscribe(deniz, Browser()));

        await Succeeds(Message(other, "Deniz"));
        Assert.Equal(["Yeni mesaj"], await Queued());
        await Dispatch();
        await Dispatch();
        Assert.Contains("Selam", Assert.Single(_transport.Sent).Payload);

        _transport.Gone = true;
        await Succeeds(Message(other, "Deniz"));
        await Dispatch();
        Assert.Equal(0, await With(db => db.PushSubscriptions.CountAsync()));
    }

    [Fact]
    public async Task A_kind_switched_off_is_neither_queued_nor_sent_to_that_browser()
    {
        var (deniz, _) = await Player("Deniz");
        var (other, _) = await Player("Other");
        await Succeeds(Subscribe(deniz, Browser() with { Muted = ["Message"] }));
        await Succeeds(Message(other, "Deniz"));
        Assert.Empty(await Queued());

        // A second browser still wants them.
        await Succeeds(Subscribe(deniz, Browser("https://fcm.googleapis.com/fcm/send/second")));
        await Succeeds(Message(other, "Deniz"));
        await Dispatch();
        Assert.EndsWith("/second", Assert.Single(_transport.Sent).Endpoint);
    }

    [Fact]
    public async Task The_choice_stays_with_the_browser_until_another_player_takes_it()
    {
        var (deniz, _) = await Player("Deniz");
        var (other, _) = await Player("Other");
        async Task<string[]> Put(HttpClient client, PushSubscribeRequest request)
        {
            var response = await Subscribe(client, request);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<PushSubscriptionResponse>())!.Muted;
        }

        Assert.Equal(["Attack", "Trade"], await Put(deniz, Browser() with { Muted = ["Trade", "Attack"] }));
        Assert.Equal(["Attack", "Trade"], await Put(deniz, Browser()));
        Assert.Empty(await Put(other, Browser()));
        await Fails(Subscribe(other, Browser() with { Muted = ["Nope"] }), HttpStatusCode.BadRequest, "InvalidSubscription");
    }

    [Fact]
    public async Task A_full_warehouse_is_told_once_and_again_after_it_has_been_emptied()
    {
        var (deniz, home) = await Player("Deniz");
        await Succeeds(Subscribe(deniz, Browser()));

        async Task Look(double wood)
        {
            await With(db => db.Villages.Where(v => v.Id == home.Id).ExecuteUpdateAsync(set => set
                .SetProperty(v => v.Wood, wood).SetProperty(v => v.Clay, 0).SetProperty(v => v.Iron, 0)
                .SetProperty(v => v.ResourcesUpdatedAt, Clock.GetUtcNow())));
            await using var scope = _factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IPushDispatcher>().QueueFullWarehousesAsync(default);
        }

        await Look(10);
        Assert.Empty(await Queued());
        await Look(10_000_000);
        await Look(10_000_000);
        Assert.Equal(["Depo doldu"], await Queued());
        await Look(10);
        await Look(10_000_000);
        Assert.Equal(["Depo doldu", "Depo doldu"], await Queued());
    }

    [Fact]
    public async Task A_warehouse_that_fills_by_production_is_told()
    {
        var (deniz, home) = await Player("Deniz");
        await Succeeds(Subscribe(deniz, Browser()));
        var capacity = await With(async db =>
            (await db.Villages.Include(v => v.Buildings).SingleAsync(v => v.Id == home.Id)).Capacity);
        await With(db => db.Villages.Where(v => v.Id == home.Id).ExecuteUpdateAsync(set => set
            .SetProperty(v => v.Wood, capacity - 1d).SetProperty(v => v.Clay, 0).SetProperty(v => v.Iron, 0)
            .SetProperty(v => v.ResourcesUpdatedAt, Clock.GetUtcNow())));

        Clock.Advance(TimeSpan.FromHours(1));
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPushDispatcher>().QueueFullWarehousesAsync(default);
        Assert.Equal(["Depo doldu"], await Queued());
    }

    [Fact]
    public async Task An_attack_on_a_player_is_queued()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        await Succeeds(Subscribe(deniz, Browser()));
        await With(db => db.Villages.Where(v => v.Id == away.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, new[] { 10, 0, 0, 0, 0, 0, 0, 0, 0, 0 })));

        await Succeeds(Post(other, $"/api/villages/{away.Id}/attacks",
            new { x = home.X, y = home.Y, units = new[] { 10, 0, 0, 0, 0, 0, 0, 0, 0, 0 } }));
        Assert.Equal(["Saldırı geliyor!"], await Queued());
    }

    [Fact]
    public async Task Support_from_another_player_is_queued_when_it_arrives()
    {
        var (deniz, home) = await Player("Deniz");
        var (_, away) = await Player("Other");
        await Succeeds(Subscribe(deniz, Browser()));
        var due = Clock.GetUtcNow();
        await With(async db =>
        {
            db.Movements.Add(new ArmyMovement
            {
                VillageId = away.Id, TargetVillageId = home.Id, Support = true,
                Units = [5, 0, 0, 0, 0, 0, 0, 0, 0, 0], SentAt = due.AddMinutes(-5), DueAt = due, TravelSeconds = 300,
            });
            return await db.SaveChangesAsync();
        });

        Assert.Empty(await Queued());
        await ProcessAt(due);
        Assert.Equal(["Destek geldi"], await Queued());
    }

    [Fact]
    public async Task A_finished_construction_is_queued()
    {
        var (deniz, home) = await Player("Deniz");
        await Succeeds(Subscribe(deniz, Browser()));
        var due = Clock.GetUtcNow().AddMinutes(1);
        await With(async db =>
        {
            var building = await db.Set<VillageBuilding>().FirstAsync(b => b.VillageId == home.Id);
            db.ConstructionOrders.Add(new ConstructionOrder
            {
                VillageId = home.Id, BuildingId = building.BuildingId, TargetLevel = building.Level + 1, DueAt = due,
            });
            return await db.SaveChangesAsync();
        });

        await ProcessAt(due);
        Assert.Equal(["İnşaat bitti"], await Queued());
    }

    [Fact]
    public async Task An_accepted_offer_is_queued_for_the_one_who_made_it()
    {
        var (deniz, home) = await Player("Deniz");
        var (other, away) = await Player("Other");
        await Succeeds(Subscribe(deniz, Browser()));
        await With(async db =>
        {
            await db.Set<VillageBuilding>()
                .Where(b => (b.VillageId == home.Id || b.VillageId == away.Id) && b.BuildingId == BuildingIds.Market)
                .ExecuteUpdateAsync(set => set.SetProperty(b => b.Level, 3));
            return await db.Villages.Where(v => v.Id == home.Id || v.Id == away.Id)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(v => v.Wood, 700).SetProperty(v => v.Clay, 700).SetProperty(v => v.Iron, 700));
        });

        await Succeeds(Post(deniz, $"/api/villages/{home.Id}/trade-offers",
            new { give = "Iron", giveAmount = 100, want = "Clay", wantAmount = 100 }));
        var id = await With(db => db.TradeOffers.Select(o => o.Id).SingleAsync());
        Assert.Empty(await Queued());
        await Succeeds(Post(other, $"/api/villages/{away.Id}/trade-offers/{id}/acceptances", new { }));
        Assert.Equal(["Takas teklifin kabul edildi"], await Queued());
    }
}
