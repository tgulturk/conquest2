using Conquest.Application;
using Conquest.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Accounts;

internal sealed class AdminService(ConquestDbContext db, UserManager<User> users, TimeProvider time) : IAdminService
{
    private const int PageSize = 50;

    public async Task<AdminPlayerPage> PlayersAsync(string? search, int page, CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();
        if (search?.Trim() is { Length: > 0 } text)
        {
            // Identity keeps both in upper case for lookups.
            var normalized = users.NormalizeName(text);
            query = query.Where(u =>
                u.NormalizedUserName!.Contains(normalized) || u.NormalizedEmail!.Contains(normalized));
        }

        var now = time.GetUtcNow();
        var total = await query.CountAsync(cancellationToken);
        var players = await query
            .OrderBy(u => u.NormalizedUserName)
            .Skip((Math.Clamp(page, 1, 1_000_000) - 1) * PageSize)
            .Take(PageSize)
            .Select(u => new AdminPlayer(
                u.Id,
                u.UserName!,
                u.Email!,
                u.EmailConfirmed,
                u.CreatedAt,
                db.Villages.Count(v => v.OwnerId == u.Id),
                u.LockoutEnabled && u.LockoutEnd > now,
                u.BanReason,
                db.LoginRecords
                    .Where(r => r.UserId == u.Id)
                    .OrderByDescending(r => r.At).ThenByDescending(r => r.Id)
                    .Take(5)
                    .Select(r => new LoginEntry(r.At, r.IpAddress, r.Succeeded))
                    .ToList()))
            .ToListAsync(cancellationToken);

        return new AdminPlayerPage(total, PageSize, players);
    }

    public async Task<AccountResult> BanAsync(Guid userId, string? reason)
    {
        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (reason?.Length > User.MaxBanReasonLength)
        {
            return AccountResult.Failed("ReasonTooLong");
        }

        if (await users.FindByIdAsync(userId.ToString()) is not { } user)
        {
            return AccountResult.Failed("NotFound");
        }

        user.LockoutEnabled = true;
        user.LockoutEnd = DateTimeOffset.MaxValue;
        user.BanReason = reason;

        // Saves all of the above with the new stamp, which is what ends the sessions already open:
        // the check of the cookie looks at the stamp and not at the lockout.
        return Result(await users.UpdateSecurityStampAsync(user));
    }

    public async Task<AccountResult> UnbanAsync(Guid userId)
    {
        if (await users.FindByIdAsync(userId.ToString()) is not { } user)
        {
            return AccountResult.Failed("NotFound");
        }

        user.LockoutEnd = null;
        user.BanReason = null;
        return Result(await users.UpdateAsync(user));
    }

    private static AccountResult Result(IdentityResult result) =>
        result.Succeeded ? AccountResult.Success : AccountResult.Failed([.. result.Errors.Select(e => e.Code)]);
}
