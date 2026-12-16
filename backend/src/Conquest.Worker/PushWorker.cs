using Conquest.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Conquest.Worker;

internal sealed class PushWorker(IServiceScopeFactory scopes, ILogger<PushWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    /// <summary>Full warehouses are looked for once a minute.</summary>
    private const int TicksPerWarehouseCheck = 30;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        var tick = 0;

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<IPushDispatcher>();
                if (tick++ % TicksPerWarehouseCheck == 0)
                {
                    await dispatcher.QueueFullWarehousesAsync(stoppingToken);
                }

                await dispatcher.DispatchPendingAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Push dispatch failed");
            }
        }
    }
}
