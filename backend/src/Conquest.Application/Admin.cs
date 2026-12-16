namespace Conquest.Application;

public interface IAdminService
{
    /// <summary>Players by name, a page at a time. The search matches part of the name or the e-mail address.</summary>
    Task<AdminPlayerPage> PlayersAsync(string? search, int page, CancellationToken cancellationToken);

    /// <summary>Shuts the player out and ends their sessions. Their villages stay as they are.</summary>
    Task<AccountResult> BanAsync(Guid userId, string? reason);

    Task<AccountResult> UnbanAsync(Guid userId);
}

public sealed record AdminPlayerPage(int Total, int PageSize, IReadOnlyList<AdminPlayer> Players);

public sealed record AdminPlayer(
    Guid Id,
    string UserName,
    string Email,
    bool EmailConfirmed,
    DateTimeOffset CreatedAt,
    int Villages,
    bool Banned,
    string? BanReason,
    IReadOnlyList<LoginEntry> Logins);
