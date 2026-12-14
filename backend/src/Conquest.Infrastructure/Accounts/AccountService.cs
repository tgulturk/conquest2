using System.Buffers.Text;
using System.Text;
using Conquest.Application;
using Conquest.Infrastructure.Email;
using Conquest.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;
using Npgsql;

namespace Conquest.Infrastructure.Accounts;

internal sealed class AccountService(
    ConquestDbContext db,
    UserManager<User> users,
    SignInManager<User> signIn,
    VillageFounder founder,
    IOptions<EmailOptions> email,
    TimeProvider time) : IAccountService
{
    private const int MinUserNameLength = 3;
    private const int MaxUserNameLength = 20;

    public async Task<AccountResult> RegisterAsync(
        string userName, string emailAddress, string password, CancellationToken cancellationToken)
    {
        userName = userName.Trim();
        emailAddress = emailAddress.Trim();

        if (userName.Length is < MinUserNameLength or > MaxUserNameLength || userName.Contains('@'))
        {
            return AccountResult.Failed("InvalidUserName");
        }

        if (emailAddress.Length > 256 || !emailAddress.Contains('@')
            || !MailboxAddress.TryParse(emailAddress, out var parsed) || parsed.Address != emailAddress)
        {
            return AccountResult.Failed("InvalidEmail");
        }

        // The account, its village and the confirmation e-mail are stored together or not at all.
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
                return Failed(created);
            }
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } violation)
        {
            return AccountResult.Failed(
                violation.ConstraintName == ConquestDbContext.EmailIndex ? "DuplicateEmail" : "DuplicateUserName");
        }

        if (!await founder.FoundAsync(user.Id, userName, cancellationToken))
        {
            return AccountResult.Failed("MapFull");
        }

        await QueueConfirmationAsync(user);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return AccountResult.Success;
    }

    public async Task<AccountResult> ConfirmEmailAsync(Guid userId, string token)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || Decode(token) is not { } decoded)
        {
            return AccountResult.Failed("InvalidToken");
        }

        var result = await users.ConfirmEmailAsync(user, decoded);
        return result.Succeeded ? AccountResult.Success : Failed(result);
    }

    public async Task ResendConfirmationAsync(string emailAddress, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(emailAddress.Trim());
        if (user is { EmailConfirmed: false })
        {
            await QueueConfirmationAsync(user);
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

    public Task SignOutAsync() => signIn.SignOutAsync();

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
            await QueueConfirmationAsync(user);
        }
        else
        {
            var token = Encode(await users.GeneratePasswordResetTokenAsync(user));
            Queue(user, EmailTexts.ResetPassword(user.UserName!, Link("parola-sifirla", user.Id, token)));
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

        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        return AccountResult.Success;
    }

    private async Task<SignInOutcome> CheckAsync(User user, string password)
    {
        var result = await signIn.PasswordSignInAsync(user, password, isPersistent: true, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            return SignInOutcome.Success;
        }

        if (result.IsLockedOut)
        {
            return SignInOutcome.LockedOut;
        }

        // Identity refuses unconfirmed accounts before looking at the password. Only someone who knows
        // the password is told that the account is waiting for confirmation.
        return result.IsNotAllowed && await users.CheckPasswordAsync(user, password)
            ? SignInOutcome.EmailNotConfirmed
            : SignInOutcome.InvalidCredentials;
    }

    private async Task QueueConfirmationAsync(User user)
    {
        var token = Encode(await users.GenerateEmailConfirmationTokenAsync(user));
        Queue(user, EmailTexts.ConfirmEmail(user.UserName!, Link("e-posta-dogrula", user.Id, token)));
    }

    private void Queue(User user, (string Subject, string Body) message)
    {
        var now = time.GetUtcNow();
        db.OutboxEmails.Add(new OutboxEmail
        {
            To = user.Email!,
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
