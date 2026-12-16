using Conquest.Domain;

namespace Conquest.Application;

/// <summary>Points are those of the buildings of all the player's villages.</summary>
public sealed record Ranking(
    int Rank, string Name, int Villages, int Points, int Average, string? Clan = null, long? AvatarVersion = null);

public sealed record PlayerVillage(string Name, int X, int Y, int Points);

public sealed record PlayerProfile(
    string Name, int Rank, int Points, IReadOnlyList<PlayerVillage> Villages, Guid? ClanId = null, string? ClanName = null, string? ClanTag = null,
    string About = "", long? AvatarVersion = null);

/// <summary>What the player wrote and uploaded about themselves. <c>AvatarVersion</c> is null without a picture.</summary>
public sealed record OwnProfile(string About, long? AvatarVersion);

public sealed record AvatarImage(byte[] Data, string ContentType);

/// <summary>Unread items, for the badges in the menu. <c>Clan</c> counts unread chat lines.</summary>
public sealed record Notices(int Messages, int Reports, int Clan = 0);

public enum Mailbox
{
    Inbox,
    Outbox,
    Trash,
}

/// <summary><paramref name="Other"/> is the other side, null once that account is deleted.</summary>
public sealed record MailItem(long Id, string? Other, string Subject, string Body, DateTimeOffset SentAt, bool Read);

public interface IPlayerService
{
    /// <summary>The newest announcements, for anyone.</summary>
    Task<IReadOnlyList<NewsItem>> NewsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Ranking>> RankingsAsync(CancellationToken cancellationToken);

    Task<PlayerProfile?> ProfileAsync(string name, CancellationToken cancellationToken);

    Task<OwnProfile> OwnProfileAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Returns null on success, otherwise an error code.</summary>
    Task<string?> SetAboutAsync(Guid userId, string about, CancellationToken cancellationToken);

    /// <summary>Returns null on success, otherwise an error code. Null bytes remove the picture.</summary>
    Task<string?> SetAvatarAsync(Guid userId, byte[]? image, CancellationToken cancellationToken);

    Task<AvatarImage?> AvatarAsync(string name, CancellationToken cancellationToken);

    Task<Notices> NoticesAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MailItem>> MessagesAsync(Guid userId, Mailbox box, CancellationToken cancellationToken);

    /// <summary>Returns null on success, otherwise an error code.</summary>
    Task<string?> SendMessageAsync(
        Guid userId, string to, string subject, string body, CancellationToken cancellationToken);

    /// <summary>
    /// Keeps a bug report or a suggestion for the admins. Returns null on success, otherwise an error code.
    /// </summary>
    Task<string?> SendFeedbackAsync(Guid userId, string kind, string body, CancellationToken cancellationToken);

    Task MarkMessagesReadAsync(Guid userId, long[] ids, CancellationToken cancellationToken);

    /// <summary>
    /// From the inbox to the trash, from the trash for good; in the outbox it hides the sender's copy.
    /// </summary>
    Task DeleteMessagesAsync(Guid userId, Mailbox box, long[] ids, CancellationToken cancellationToken);

    Task RestoreMessagesAsync(Guid userId, long[] ids, CancellationToken cancellationToken);
}
