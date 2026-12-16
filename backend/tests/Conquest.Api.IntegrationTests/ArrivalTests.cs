using System.Net;
using Conquest.Application;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conquest.Api.IntegrationTests;

/// <summary>A command and the events due before it must be judged by one and the same time.</summary>
public sealed class ArrivalTests : ConstructionTest
{
    // How much time "passes" while the due events are being applied, the next time they are.
    private TimeSpan _delay;

    protected override void ConfigureServices(IServiceCollection services)
    {
        var real = services.Single(s => s.ServiceType == typeof(IEventProcessor));
        services.Remove(real);
        services.AddScoped(real.ImplementationType!);
        services.AddScoped<IEventProcessor>(provider => new SlowProcessor(
            (IEventProcessor)provider.GetRequiredService(real.ImplementationType!), Elapse));
    }

    private void Elapse()
    {
        var delay = _delay;
        _delay = TimeSpan.Zero;
        Clock.Advance(delay);
    }

    [Fact]
    public async Task Troops_cannot_leave_on_a_clock_that_has_passed_an_unresolved_attack()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        var (_, safe) = await Player("Other");
        await Garrison(home, Army.Of((UnitIds.Axeman, 5000)));
        await Garrison(away, Army.Of((UnitIds.Spearman, 1000)));
        await Succeeds(Post(
            deniz, $"/api/villages/{home.Id}/attacks", new AttackRequest(away.X, away.Y, Army.Of((UnitIds.Axeman, 5000)))));

        var impact = default(DateTimeOffset);
        await Db(async db => impact = (await db.Events.SingleAsync()).DueAt);
        Clock.Advance(impact - Clock.GetUtcNow() - TimeSpan.FromMilliseconds(10));

        // The request comes in 10 ms before the impact, and applying the due events takes 30 ms.
        _delay = TimeSpan.FromMilliseconds(30);
        var response = await Post(
            kaya, $"/api/villages/{away.Id}/supports", new SupportRequest(safe.X, safe.Y, Army.Of((UnitIds.Spearman, 1000))));

        // It may be taken as given before the impact or refused, but never as given after it.
        await Db(async db =>
        {
            var support = await db.Events.OfType<ArmyMovement>().SingleOrDefaultAsync(m => m.Support);
            Assert.Equal(response.StatusCode == HttpStatusCode.NoContent, support is not null);
            if (support is not null)
            {
                Assert.True(support.SentAt < impact, $"sent at {support.SentAt:O}, impact was at {impact:O}");
            }
        });
    }

    private Task Garrison(VillageResponse village, int[] units) => Db(db => db.Villages
        .Where(v => v.Id == village.Id)
        .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, units)));

    private sealed class SlowProcessor(IEventProcessor inner, Action elapse) : IEventProcessor
    {
        public async Task ProcessDueAsync(CancellationToken cancellationToken)
        {
            await inner.ProcessDueAsync(cancellationToken);
            elapse();
        }

        public async Task ProcessDueAsync(DateTimeOffset until, CancellationToken cancellationToken)
        {
            await inner.ProcessDueAsync(until, cancellationToken);
            elapse();
        }
    }
}
