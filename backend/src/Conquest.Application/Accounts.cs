namespace Conquest.Application;

public interface IAccountService
{
    /// <summary>Removes accounts that were never confirmed, with their villages. Returns how many.</summary>
    Task<int> DeleteUnconfirmedAsync(CancellationToken cancellationToken);

    Task<AccountResult> RegisterAsync(string userName, string email, string password, CancellationToken cancellationToken);
    Task<AccountResult> ConfirmEmailAsync(Guid userId, string token);
    Task ResendConfirmationAsync(string email, CancellationToken cancellationToken);
    Task<SignInOutcome> SignInAsync(string userNameOrEmail, string password, string ipAddress, CancellationToken cancellationToken);
    Task SignOutAsync();
    Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken);
    Task<AccountResult> ResetPasswordAsync(Guid userId, string token, string password);

    /// <summary>Null when the account no longer exists.</summary>
    Task<AccountDetails?> DetailsAsync(Guid userId, CancellationToken cancellationToken);

    Task<AccountResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword);

    /// <summary>Mails a link to the new address; the address changes when it is followed.</summary>
    Task<AccountResult> RequestEmailChangeAsync(
        Guid userId, string password, string email, CancellationToken cancellationToken);

    Task<AccountResult> ConfirmEmailChangeAsync(Guid userId, string email, string token);

    /// <summary>Removes the account. Its villages stay on the map as bandit villages.</summary>
    Task<AccountResult> DeleteAsync(Guid userId, string password, CancellationToken cancellationToken);
}

public sealed record LoginEntry(DateTimeOffset At, string IpAddress, bool Succeeded);

public sealed record AccountDetails(string UserName, string Email, IReadOnlyList<LoginEntry> Logins);

/// <summary>Error codes are translated by the client.</summary>
public sealed record AccountResult(IReadOnlyList<string> Errors)
{
    public static readonly AccountResult Success = new([]);

    public bool Succeeded => Errors.Count == 0;

    public static AccountResult Failed(params string[] errors) => new(errors);
}

public enum SignInOutcome
{
    Success,
    InvalidCredentials,
    EmailNotConfirmed,
    Banned,
}
