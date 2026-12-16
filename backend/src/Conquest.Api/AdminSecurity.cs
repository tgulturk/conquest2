using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Conquest.Api;

/// <summary>
/// Signing in to the admin panel: one user name and password from configuration, and a cookie of its own.
/// A player's session gives no access to the panel, and the panel's session none to the game.
/// </summary>
public static class AdminSecurity
{
    public const string Scheme = "Admin";
    public const string Policy = "Admin";

    /// <summary>Ties a cookie to the credentials it was given for, so that changing them ends it.</summary>
    private const string CredentialsClaim = "conquest:admin-credentials";

    public static IServiceCollection AddAdminSecurity(this IServiceCollection services, IHostEnvironment environment)
    {
        services.AddAuthentication().AddCookie(Scheme, options =>
        {
            options.Cookie.Name = "conquest_admin";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy =
                environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromHours(12);
            options.SlidingExpiration = false;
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
            options.Events.OnValidatePrincipal = context =>
            {
                var configured = Configured(context.HttpContext.RequestServices.GetRequiredService<IConfiguration>());
                if (configured is not { } admin
                    || context.Principal?.FindFirstValue(CredentialsClaim) != Stamp(admin.UserName, admin.Password))
                {
                    context.RejectPrincipal();
                }

                return Task.CompletedTask;
            };
        });

        services.AddAuthorizationBuilder().AddPolicy(Policy, policy => policy
            .AddAuthenticationSchemes(Scheme)
            .RequireClaim(CredentialsClaim));

        return services;
    }

    /// <summary>False when the credentials are wrong, or when none are configured: the panel is then closed.</summary>
    public static async Task<bool> SignInAsync(HttpContext context, string userName, string password)
    {
        if (Configured(context.RequestServices.GetRequiredService<IConfiguration>()) is not { } admin)
        {
            return false;
        }

        // Both are compared whatever the first one says, and as hashes, which are all the same length.
        var nameMatches = Same(userName, admin.UserName);
        var passwordMatches = Same(password, admin.Password);
        if (!(nameMatches & passwordMatches))
        {
            return false;
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, admin.UserName), new Claim(CredentialsClaim, Stamp(admin.UserName, admin.Password))],
            Scheme);
        await context.SignInAsync(Scheme, new ClaimsPrincipal(identity));
        return true;
    }

    private static (string UserName, string Password)? Configured(IConfiguration configuration) =>
        configuration["Admin:UserName"] is { Length: > 0 } userName
        && configuration["Admin:Password"] is { Length: > 0 } password
            ? (userName, password)
            : null;

    private static bool Same(string given, string expected) =>
        CryptographicOperations.FixedTimeEquals(Hash(given), Hash(expected));

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));

    private static string Stamp(string userName, string password) =>
        Convert.ToBase64String(Hash($"{userName.Length}:{userName}:{password}"));
}
