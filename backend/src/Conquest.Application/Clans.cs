using Conquest.Domain;

namespace Conquest.Application;

public sealed record ClanMemberItem(Guid UserId, string Name, ClanRole Role, int Points, int Villages, DateTimeOffset JoinedAt);

/// <summary>
/// One relation as the viewer's clan sees it. <paramref name="Incoming"/>: a proposal the other clan made
/// and this one has not answered yet.
/// </summary>
public sealed record ClanRelationItem(Guid ClanId, string Name, string Tag, Diplomacy Kind, bool Pending, bool Incoming);

public sealed record ClanInviteItem(long Id, Guid ClanId, string ClanName, string ClanTag, string Player, DateTimeOffset ExpiresAt);

/// <summary>The viewer's own clan, with what only its members see.</summary>
public sealed record ClanDetails(
    Guid Id,
    string Name,
    string Tag,
    string Description,
    ClanRole Role,
    int Points,
    int Rank,
    IReadOnlyList<ClanMemberItem> Members,
    IReadOnlyList<ClanRelationItem> Relations,
    IReadOnlyList<ClanInviteItem> Invites,
    int UnreadChat);

public sealed record ClanProfile(
    Guid Id, string Name, string Tag, string Description, int Points, int Rank, IReadOnlyList<ClanMemberItem> Members);

public sealed record ClanRanking(int Rank, Guid Id, string Name, string Tag, int Members, int Points);

public sealed record ChatLine(long Id, string? Author, string Text, DateTimeOffset At, bool Pinned, bool Mine);

/// <summary><paramref name="Lines"/> are oldest first; <paramref name="Pinned"/> is the announcement, if there is one.</summary>
public sealed record ChatState(IReadOnlyList<ChatLine> Lines, ChatLine? Pinned, bool Moderator);

/// <summary>Commands return null on success, otherwise an error code.</summary>
public interface IClanService
{
    /// <summary>Null when the player is in no clan.</summary>
    Task<ClanDetails?> MineAsync(Guid userId, CancellationToken cancellationToken);

    Task<ClanProfile?> ProfileAsync(Guid clanId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ClanRanking>> RankingsAsync(CancellationToken cancellationToken);

    /// <summary>The clan tag of each of these players who is in one.</summary>
    Task<IReadOnlyDictionary<Guid, string>> TagsAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken);

    Task<string?> CreateAsync(Guid userId, string name, string tag, CancellationToken cancellationToken);

    Task<string?> DescribeAsync(Guid userId, string description, CancellationToken cancellationToken);

    Task<string?> DisbandAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ClanInviteItem>> InvitesAsync(Guid userId, CancellationToken cancellationToken);

    Task<string?> InviteAsync(Guid userId, string player, CancellationToken cancellationToken);

    /// <summary>Withdraws an invitation, or, for its recipient, declines it.</summary>
    Task<string?> RemoveInviteAsync(Guid userId, long inviteId, CancellationToken cancellationToken);

    Task<string?> AcceptInviteAsync(Guid userId, long inviteId, CancellationToken cancellationToken);

    Task<string?> LeaveAsync(Guid userId, CancellationToken cancellationToken);

    Task<string?> KickAsync(Guid userId, Guid memberId, CancellationToken cancellationToken);

    Task<string?> SetRoleAsync(Guid userId, Guid memberId, ClanRole role, CancellationToken cancellationToken);

    Task<string?> TransferAsync(Guid userId, Guid memberId, CancellationToken cancellationToken);

    /// <summary>Proposes an alliance, declares enmity, or, with a null kind, goes back to neutral.</summary>
    Task<string?> SetRelationAsync(Guid userId, Guid clanId, Diplomacy? kind, CancellationToken cancellationToken);

    Task<string?> AcceptAllianceAsync(Guid userId, Guid clanId, CancellationToken cancellationToken);

    /// <summary>Null when the player is in no clan.</summary>
    Task<ChatState?> ChatAsync(Guid userId, long after, CancellationToken cancellationToken);

    Task<string?> SayAsync(Guid userId, string text, CancellationToken cancellationToken);

    Task<string?> DeleteChatAsync(Guid userId, long messageId, CancellationToken cancellationToken);

    /// <summary>Pins the message as the announcement; a null id unpins.</summary>
    Task<string?> PinChatAsync(Guid userId, long? messageId, CancellationToken cancellationToken);

    /// <summary>
    /// Takes a player out of the clan for good, as when the account goes: a leader hands over to the longest
    /// serving officer or member, and a clan left empty is closed.
    /// </summary>
    Task RemovePlayerAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Deletes expired invitations and chat older than it is kept. Returns how many rows went.</summary>
    Task<int> CleanupAsync(CancellationToken cancellationToken);

    /// <summary>Whether two players are in the same clan.</summary>
    Task<bool> SameClanAsync(Guid one, Guid other, CancellationToken cancellationToken);
}
