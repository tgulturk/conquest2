using Microsoft.Extensions.DependencyInjection;

namespace Conquest.Worker;

public static class DependencyInjection
{
    /// <summary>Background processing hosted inside the API process. The event processor arrives in stage 3.</summary>
    public static IServiceCollection AddWorker(this IServiceCollection services)
    {
        services.AddHostedService<OutboxWorker>();
        return services;
    }
}
