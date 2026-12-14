using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Conquest.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Resolved lazily: nothing may connect at startup, because the build runs startup code
        // to generate the OpenAPI document.
        services.AddSingleton(provider => NpgsqlDataSource.Create(
            provider.GetRequiredService<IConfiguration>().GetConnectionString("Conquest")
            ?? throw new InvalidOperationException("Connection string 'Conquest' is not configured.")));

        return services;
    }
}
