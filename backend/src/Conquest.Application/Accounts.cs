namespace Conquest.Application;

public interface IAccountService
{
    Task<AccountResult> RegisterAsync(string userName, string email, string password, CancellationToken cancellationToken);
    Task<AccountResult> ConfirmEmailAsync(Guid userId, string token);
    Task ResendConfirmationAsync(string email, CancellationToken cancellationToken);
    Task<SignInOutcome> SignInAsync(string userNameOrEmail, string password, string ipAddress, CancellationToken cancellationToken);
    Task SignOutAsync();
    Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken);
    Task<AccountResult> ResetPasswordAsync(Guid userId, string token, string password);
}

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
    LockedOut,
}
