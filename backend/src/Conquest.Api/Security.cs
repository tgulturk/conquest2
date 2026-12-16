using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;

namespace Conquest.Api;

public static class RateLimiting
{
    public const string AuthPolicy = "auth";
    public const string MessagePolicy = "messages";
    public const string ChatPolicy = "chat";
    public const string FeedbackPolicy = "feedback";

    /// <summary>
    /// Limits are per client address. Behind a reverse proxy, forwarded headers must be configured
    /// first, or every player shares one limit.
    /// </summary>
    public static IServiceCollection AddRateLimits(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                PerAddress(context, "RateLimiting:RequestsPerMinute", 600));
            options.AddPolicy(AuthPolicy, context =>
                PerAddress(context, "RateLimiting:AuthRequestsPerMinute", 10));
            options.AddPolicy(MessagePolicy, context =>
                PerAddress(context, "RateLimiting:MessagesPerMinute", 20));
            options.AddPolicy(ChatPolicy, context =>
                PerAddress(context, "RateLimiting:ChatPerMinute", 20));
            options.AddPolicy(FeedbackPolicy, context =>
                PerAddress(context, "RateLimiting:FeedbackPerMinute", 5));
        });

        return services;
    }

    /// <summary>
    /// Limits what one player can change in a minute, from however many addresses. Goes after
    /// authentication; the per-address limits run before it and know nothing of players.
    /// </summary>
    public static IApplicationBuilder UsePlayerRateLimit(this WebApplication app)
    {
        var limiter = PartitionedRateLimiter.Create<string, string>(player =>
            RateLimitPartition.GetFixedWindowLimiter(player, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = app.Configuration.GetValue("RateLimiting:PlayerCommandsPerMinute", 120),
                Window = TimeSpan.FromMinutes(1),
            }));
        app.Lifetime.ApplicationStopped.Register(limiter.Dispose);

        return app.Use(async (context, next) =>
        {
            var method = context.Request.Method;
            var safe = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);

            if (!safe
                && !context.Request.Path.StartsWithSegments("/hubs")
                && context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } player)
            {
                using var lease = limiter.AttemptAcquire(player);
                if (!lease.IsAcquired)
                {
                    context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                    return;
                }
            }

            await next(context);
        });
    }

    private static RateLimitPartition<string> PerAddress(HttpContext context, string setting, int fallback) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>().GetValue(setting, fallback),
                Window = TimeSpan.FromMinutes(1),
            });
}

public static class CookieSecurity
{
    public const string CsrfHeader = "X-XSRF-TOKEN";

    public static IServiceCollection AddCookieSecurity(this IServiceCollection services, IHostEnvironment environment)
    {
        // Development runs on plain HTTP; everywhere else the cookies require HTTPS.
        var secure = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.AddAuthorization();

        // Checked on every request, so that signing out or changing the password ends other sessions at once
        // and not up to half an hour later.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "conquest_auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = secure;
            options.ExpireTimeSpan = TimeSpan.FromDays(14);
            options.SlidingExpiration = true;
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        services.AddAntiforgery(options =>
        {
            options.HeaderName = CsrfHeader;
            options.Cookie.Name = "conquest_csrf";
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = secure;
        });

        return services;
    }

    /// <summary>Every request that changes data must carry a valid CSRF token.</summary>
    public static IApplicationBuilder UseCsrfProtection(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var method = context.Request.Method;
            var safe = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);

            if (!safe && !await context.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(context))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new ErrorResponse(["InvalidCsrfToken"]));
                return;
            }

            await next(context);
        });
}
