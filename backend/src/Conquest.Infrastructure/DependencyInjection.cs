using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Accounts;
using Conquest.Infrastructure.Clans;
using Conquest.Infrastructure.Email;
using Conquest.Infrastructure.Persistence;
using Conquest.Infrastructure.Players;
using Conquest.Infrastructure.Push;
using Conquest.Infrastructure.Villages;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Conquest.Infrastructure;

public static class DependencyInjection
{
    private const string UserNameCharacters =
        "abcçdefgğhıijklmnoöpqrsştuüvwxyzABCÇDEFGĞHIİJKLMNOÖPQRSŞTUÜVWXYZ0123456789-._";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Resolved lazily: nothing may connect at startup, because the build runs startup code
        // to generate the OpenAPI document.
        services.AddSingleton(provider => NpgsqlDataSource.Create(
            provider.GetRequiredService<IConfiguration>().GetConnectionString("Conquest")
            ?? throw new InvalidOperationException("Connection string 'Conquest' is not configured.")));

        services.AddDbContext<ConquestDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>()));

        services.AddIdentityCore<User>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = UserNameCharacters;
                options.SignIn.RequireConfirmedEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddSignInManager()
            .AddEntityFrameworkStores<ConquestDbContext>()
            .AddDefaultTokenProviders();

        services.Configure<EmailOptions>(configuration.GetSection("Email"));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<VillageFounder>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddSingleton<RuntimeSettings>();
        services.AddSingleton<IRuntimeSettings>(provider => provider.GetRequiredService<RuntimeSettings>());
        services.AddSingleton<RequestSampler>();
        services.AddSingleton<IRequestSampler>(provider => provider.GetRequiredService<RequestSampler>());
        services.AddScoped<IBotSignalService, BotSignalService>();
        services.AddScoped<IOutboxDispatcher, OutboxDispatcher>();
        services.AddScoped<IVillageService, VillageService>();
        services.AddScoped<IEventProcessor, EventProcessor>();
        services.AddScoped<IPlayerService, PlayerService>();
        services.AddScoped<IClanService, ClanService>();
        services.AddScoped<PushQueue>();
        services.AddScoped<IPushService, PushService>();
        services.AddScoped<IPushDispatcher, PushDispatcher>();
        services.AddSingleton<IPushTransport, WebPushTransport>();

        return services;
    }

    /// <summary>Keeps cookie and e-mail token keys in the database, so they survive a redeploy.</summary>
    public static IServiceCollection AddPersistedDataProtection(this IServiceCollection services)
    {
        services.AddDataProtection().SetApplicationName("Conquest").PersistKeysToDbContext<ConquestDbContext>();
        return services;
    }

    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ConquestDbContext>();
        await db.Database.MigrateAsync();
        await SeedObelisksAsync(db, scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow());
    }

    /// <summary>Every world gets its obelisk on the middle clearing, once. A village already standing there stays.</summary>
    internal static async Task SeedObelisksAsync(ConquestDbContext db, DateTimeOffset now)
    {
        var (x, y) = MapSlots.Obelisk;
        var worlds = await db.Worlds
            .Where(w => !db.Villages.Any(v => v.WorldId == w.Id && v.IsObelisk))
            .ToListAsync();
        foreach (var world in worlds)
        {
            if (await db.Villages.AnyAsync(v => v.WorldId == world.Id && v.X == x && v.Y == y))
            {
                continue;
            }

            db.Villages.Add(Village.CreateObelisk(world, x, y, now));
        }

        await db.SaveChangesAsync();
    }
}
