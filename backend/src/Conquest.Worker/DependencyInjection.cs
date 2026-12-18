using Microsoft.Extensions.DependencyInjection;

namespace Conquest.Worker;

public static class DependencyInjection
{
    /// <summary>Background processing hosted inside the API process.</summary>
    public static IServiceCollection AddWorker(this IServiceCollection services)
    {
        services.AddHostedService<EventWorker>();
        services.AddHostedService<OutboxWorker>();
        services.AddHostedService<PushWorker>();
        services.AddHostedService<AccountCleanupWorker>();
        services.AddHostedService<RequestSampleWorker>();
        return services;
    }
}
