using System.Buffers.Text;
using System.Text;
using Conquest.Application;
using Conquest.Infrastructure.Villages;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Email;
using Conquest.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using Npgsql;

namespace Conquest.Infrastructure.Accounts;

internal sealed class AccountService(
    ConquestDbContext db,
    UserManager<User> users,
    SignInManager<User> signIn,
    VillageFounder founder,
    IEventProcessor events,
    IClanService clans,
    IOptions<EmailOptions> email,
    ILogger<AccountService> logger,
    TimeProvider time) : IAccountService
{
    private const int MinUserNameLength = 3;
    private const int MaxUserNameLength = 20;

    /// <summary>Account e-mails one address can receive in an hour, whoever asks for them.</summary>
    private const int EmailsPerHour = 3;

    private static readonly TimeSpan UnconfirmedLifetime = TimeSpan.FromHours(48);

    /// <summary>Past this age neither a new link nor anything on its way there keeps an unconfirmed account.</summary>
    private static readonly TimeSpan UnconfirmedMaxLifetime = TimeSpan.FromHours(72);

    public async Task<AccountResult> RegisterAsync(
        string userName, string emailAddress, string password, CancellationToken cancellationToken)
    {
        userName = userName.Trim();
        emailAddress = emailAddress.Trim();

        if (userName.Length is < MinUserNameLength or > MaxUserNameLength || userName.Contains('@'))
        {
            return AccountResult.Failed("InvalidUserName");
        }

        if (!IsAddress(emailAddress))
        {
            return AccountResult.Failed("InvalidEmail");
        }

        // Only a courtesy: the village, and with it the place on the map, is given when the address is confirmed.
        if (!await founder.HasRoomAsync(cancellationToken))
        {
            return AccountResult.Failed("MapFull");
        }

        // The account and the confirmation e-mail are stored together or not at all.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            UserName = userName,
            Email = emailAddress,
            CreatedAt = time.GetUtcNow(),
        };

        try
        {
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                // The form must not tell whether an address has an account, so that error is never returned.
                var errors = created.Errors.Select(error => error.Code).Where(code => code != "DuplicateEmail").ToList();
                return errors.Count > 0
                    ? new AccountResult(errors)
                    : await TellOwnerAsync(transaction, emailAddress, cancellationToken);
            }
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } violation)
        {
            return violation.ConstraintName == ConquestDbContext.EmailIndex
                ? await TellOwnerAsync(transaction, emailAddress, cancellationToken)
                : AccountResult.Failed("DuplicateUserName");
        }

        await QueueConfirmationAsync(user, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return AccountResult.Success;
    }

    // Someone registered with an address that already has an account: only its owner learns that, by e-mail.
    private async Task<AccountResult> TellOwnerAsync(
        IDbContextTransaction transaction, string emailAddress, CancellationToken cancellationToken)
    {
        await transaction.RollbackAsync(cancellationToken);
        db.ChangeTracker.Clear();

        if (await users.FindByEmailAsync(emailAddress) is { } owner)
        {
            if (owner.EmailConfirmed)
            {
                var link = $"{email.Value.PublicUrl.TrimEnd('/')}/parolami-unuttum";
                await QueueAsync(owner.Email!, EmailTexts.AlreadyRegistered(owner.UserName!, link), cancellationToken);
            }
            else
            {
                await QueueConfirmationAsync(owner, cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return AccountResult.Success;
    }

    public async Task<int> DeleteUnconfirmedAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var limit = now - UnconfirmedLifetime;
        var hardLimit = now - UnconfirmedMaxLifetime;
        // A link sent in the last day still works, so its account stays until it has expired or is too old.
        var linkSent = now - TimeSpan.FromDays(1);
        var stale = await db.Users
            .Where(u => !u.EmailConfirmed && u.CreatedAt < limit
                && (u.CreatedAt < hardLimit || !db.OutboxEmails.Any(e => e.To == u.Email && e.CreatedAt > linkSent)))
            .Select(u => new { u.Id, u.CreatedAt })
            .ToListAsync(cancellationToken);
        var deleted = 0;

        foreach (var account in stale)
        {
            // One account that cannot be deleted must not keep all the others.
            try
            {
                if (await DeleteUnconfirmedAsync(account.Id, account.CreatedAt < hardLimit, cancellationToken))
                {
                    deleted++;
                }
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Unconfirmed account {UserId} could not be deleted", account.Id);
            }

            db.ChangeTracker.Clear();
        }

        return deleted;
    }

    private async Task<bool> DeleteUnconfirmedAsync(Guid id, bool expired, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Accounts from before villages waited for the confirmation still have one.
        var villages = await db.Villages.Where(v => v.OwnerId == id).Select(v => v.Id).ToListAsync(cancellationToken);
        var movements = await db.Movements
            .Where(m => villages.Contains(m.TargetVillageId))
            .ToListAsync(cancellationToken);
        var trips = await db.Trades
            .Where(t => villages.Contains(t.TargetVillageId))
            .ToListAsync(cancellationToken);

        // An army or merchant on its way there arrives first and a later run takes the account. Not for
        // ever, though: otherwise sending one after another would keep the village.
        if (!expired && (movements.Count > 0 || trips.Count > 0))
        {
            return false;
        }

        // Confirmed in the meantime: nothing is deleted.
        if (await db.Users.Where(u => u.Id == id && !u.EmailConfirmed).ExecuteDeleteAsync(cancellationToken) == 0)
        {
            return false;
        }

        // Everything of other villages that points here goes back to them at once.
        var stationed = await db.Stationed
            .Where(s => villages.Contains(s.HostVillageId))
            .ToListAsync(cancellationToken);
        var homeIds = movements.Select(m => m.VillageId)
            .Concat(trips.Select(t => t.VillageId))
            .Concat(stationed.Select(s => s.HomeVillageId))
            .Distinct()
            .ToList();
        var homes = await db.Villages
            .Include(v => v.Buildings)
            .Where(v => homeIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, cancellationToken);

        foreach (var movement in movements)
        {
            homes[movement.VillageId].Welcome(movement);
        }

        foreach (var trip in trips)
        {
            homes[trip.VillageId].Welcome(trip);
        }

        foreach (var row in stationed)
        {
            var home = homes[row.HomeVillageId];
            home.Units = Army.Add(home.Units, row.Units);
        }

        db.Movements.RemoveRange(movements);
        db.Trades.RemoveRange(trips);
        db.Stationed.RemoveRange(stationed);
        await db.SaveChangesAsync(cancellationToken);

        await db.Villages.Where(v => villages.Contains(v.Id)).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<AccountResult> ConfirmEmailAsync(Guid userId, string token)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || Decode(token) is not { } decoded)
        {
            return AccountResult.Failed("InvalidToken");
        }

        // Confirmed and given a village, or neither: with a full map the link can be tried again later.
        // Two confirmations at once collide on the user's concurrency stamp, so only one founds a village.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var result = await users.ConfirmEmailAsync(user, decoded);
        if (!result.Succeeded)
        {
            return Failed(result);
        }

        if (!await db.Villages.AnyAsync(v => v.OwnerId == userId)
            && !await founder.FoundAsync(userId, user.UserName!, CancellationToken.None))
        {
            return AccountResult.Failed("MapFull");
        }

        await transaction.CommitAsync();
        return AccountResult.Success;
    }

    public async Task ResendConfirmationAsync(string emailAddress, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(emailAddress.Trim());
        if (user is { EmailConfirmed: false })
        {
            await QueueConfirmationAsync(user, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<SignInOutcome> SignInAsync(
        string userNameOrEmail, string password, string ipAddress, CancellationToken cancellationToken)
    {
        var name = userNameOrEmail.Trim();
        var user = name.Contains('@') ? await users.FindByEmailAsync(name) : await users.FindByNameAsync(name);
        var outcome = user is null ? SignInOutcome.InvalidCredentials : await CheckAsync(user, password);

        db.LoginRecords.Add(new LoginRecord
        {
            UserId = user?.Id,
            IpAddress = ipAddress,
            Succeeded = outcome == SignInOutcome.Success,
            At = time.GetUtcNow(),
        });
        await db.SaveChangesAsync(cancellationToken);

        return outcome;
    }

    public async Task SignOutAsync()
    {
        // Deleting the cookie would leave a copy of it working; a new stamp ends every session of the player.
        if (await users.GetUserAsync(signIn.Context.User) is { } user)
        {
            await users.UpdateSecurityStampAsync(user);
        }

        await signIn.SignOutAsync();
    }

    public async Task RequestPasswordResetAsync(string emailAddress, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(emailAddress.Trim());
        if (user is null)
        {
            return;
        }

        // An account that never confirmed gets the confirmation link again instead.
        if (!user.EmailConfirmed)
        {
            await QueueConfirmationAsync(user, cancellationToken);
        }
        else
        {
            var token = Encode(await users.GeneratePasswordResetTokenAsync(user));
            var link = Link("parola-sifirla", user.Id, token);
            await QueueAsync(user.Email!, EmailTexts.ResetPassword(user.UserName!, link), cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<AccountResult> ResetPasswordAsync(Guid userId, string token, string password)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || Decode(token) is not { } decoded)
        {
            return AccountResult.Failed("InvalidToken");
        }

        var result = await users.ResetPasswordAsync(user, decoded, password);
        if (!result.Succeeded)
        {
            return Failed(result);
        }

        return AccountResult.Success;
    }

    public async Task<AccountDetails?> DetailsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return null;
        }

        var logins = await db.LoginRecords
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.At).ThenByDescending(r => r.Id)
            .Take(10)
            .Select(r => new LoginEntry(r.At, r.IpAddress, r.Succeeded))
            .ToListAsync(cancellationToken);

        return new AccountDetails(user.UserName!, user.Email!, logins);
    }

    public async Task<AccountResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword)
    {
        var (user, refused) = await ConfirmAsync(userId, currentPassword);
        if (user is null)
        {
            return refused!;
        }

        var result = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            return Failed(result);
        }

        // The change ends every other session; this one gets a new cookie.
        await signIn.RefreshSignInAsync(user);
        return AccountResult.Success;
    }

    public async Task<AccountResult> RequestEmailChangeAsync(
        Guid userId, string password, string emailAddress, CancellationToken cancellationToken)
    {
        emailAddress = emailAddress.Trim();
        var (user, refused) = await ConfirmAsync(userId, password);
        if (user is null)
        {
            return refused!;
        }

        if (!IsAddress(emailAddress))
        {
            return AccountResult.Failed("InvalidEmail");
        }

        if (await users.FindByEmailAsync(emailAddress) is not null)
        {
            return AccountResult.Failed("DuplicateEmail");
        }

        var token = Encode(await users.GenerateChangeEmailTokenAsync(user, emailAddress));
        var link = $"{Link("e-posta-degistir", user.Id, token)}&email={Uri.EscapeDataString(emailAddress)}";
        await QueueAsync(emailAddress, EmailTexts.ChangeEmail(user.UserName!, link), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return AccountResult.Success;
    }

    public async Task<AccountResult> ConfirmEmailChangeAsync(Guid userId, string emailAddress, string token)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || Decode(token) is not { } decoded)
        {
            return AccountResult.Failed("InvalidToken");
        }

        try
        {
            var result = await users.ChangeEmailAsync(user, emailAddress, decoded);
            if (!result.Succeeded)
            {
                return Failed(result);
            }
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return AccountResult.Failed("DuplicateEmail");
        }

        // The link may be opened in the browser that is signed in; keep that session alive.
        if (users.GetUserId(signIn.Context.User) == userId.ToString())
        {
            await signIn.RefreshSignInAsync(user);
        }

        return AccountResult.Success;
    }

    public async Task<AccountResult> DeleteAsync(Guid userId, string password, CancellationToken cancellationToken)
    {
        var (confirmed, refused) = await ConfirmAsync(userId, password);
        if (confirmed is null)
        {
            return refused!;
        }

        // Battles already due are fought while the villages are still the player's.
        await events.ProcessDueAsync(cancellationToken);
        db.ChangeTracker.Clear();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // A leader hands the clan on, or closes it if no one is left.
        await clans.RemovePlayerAsync(userId, cancellationToken);
        var villages = await db.Villages.Where(v => v.OwnerId == userId).ToListAsync(cancellationToken);
        foreach (var village in villages)
        {
            village.OwnerId = null;
            village.Name = Village.BanditName;
            await db.DropEventsAsync(village.Id, cancellationToken);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return AccountResult.Failed("TryAgain");
        }

        var user = await users.FindByIdAsync(userId.ToString());
        var deleted = await users.DeleteAsync(user!);
        if (!deleted.Succeeded)
        {
            return Failed(deleted);
        }

        await transaction.CommitAsync(cancellationToken);
        await signIn.SignOutAsync();
        return AccountResult.Success;
    }

    // Asks for the password again before a change to the account. No lockout, here or at sign-in: anyone
    // who knows a name could keep a rival locked out. The per-address rate limit slows guessing.
    private async Task<(User? User, AccountResult? Refused)> ConfirmAsync(Guid userId, string password)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return (null, AccountResult.Failed("NotFound"));
        }

        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: false);
        return result.Succeeded ? (user, null) : (null, AccountResult.Failed("PasswordMismatch"));
    }

    private static bool IsAddress(string address) =>
        address.Length <= 256 && address.Contains('@')
        && MailboxAddress.TryParse(address, out var parsed) && parsed.Address == address;

    private async Task<SignInOutcome> CheckAsync(User user, string password)
    {
        var result = await signIn.PasswordSignInAsync(user, password, isPersistent: true, lockoutOnFailure: false);

        if (result.Succeeded)
        {
            return SignInOutcome.Success;
        }

        // Identity refuses a banned account before looking at the password, too.
        if (result.IsLockedOut)
        {
            return await users.CheckPasswordAsync(user, password)
                ? SignInOutcome.Banned
                : SignInOutcome.InvalidCredentials;
        }

        // Identity refuses unconfirmed accounts before looking at the password. Only someone who knows
        // the password is told that the account is waiting for confirmation.
        return result.IsNotAllowed && await users.CheckPasswordAsync(user, password)
            ? SignInOutcome.EmailNotConfirmed
            : SignInOutcome.InvalidCredentials;
    }

    private async Task QueueConfirmationAsync(User user, CancellationToken cancellationToken)
    {
        var token = Encode(await users.GenerateEmailConfirmationTokenAsync(user));
        var link = Link("e-posta-dogrula", user.Id, token);
        await QueueAsync(user.Email!, EmailTexts.ConfirmEmail(user.UserName!, link), cancellationToken);
    }

    // Past the limit the message is dropped without telling the caller, who may not own the address.
    private async Task QueueAsync(
        string to, (string Subject, string Body) message, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var since = now - TimeSpan.FromHours(1);
        var address = to.ToLowerInvariant();
        if (await db.OutboxEmails.CountAsync(
                e => e.To.ToLower() == address && e.CreatedAt > since, cancellationToken) >= EmailsPerHour)
        {
            return;
        }

        db.OutboxEmails.Add(new OutboxEmail
        {
            To = to,
            Subject = message.Subject,
            Body = message.Body,
            CreatedAt = now,
            NextAttemptAt = now,
        });
    }

    // Built from configuration, never from the request's Host header, so a link cannot be redirected.
    private string Link(string page, Guid userId, string token) =>
        $"{email.Value.PublicUrl.TrimEnd('/')}/{page}?userId={userId}&token={token}";

    private static string Encode(string token) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));

    private static string? Decode(string token) =>
        Base64Url.IsValid(token) ? Encoding.UTF8.GetString(Base64Url.DecodeFromChars(token)) : null;

    private static AccountResult Failed(IdentityResult result) =>
        new(result.Errors.Select(error => error.Code).ToList());
}
