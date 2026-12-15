namespace Conquest.Domain;

public enum ClanRole
{
    Member,
    Officer,
    Leader,
}

/// <summary>What one clan thinks of another. Neutral is the absence of a row.</summary>
public enum Diplomacy
{
    Ally,
    Enemy,
}

public sealed class Clan
{
    public const int MinNameLength = 3;
    public const int MaxNameLength = 32;
    public const int MinTagLength = 2;
    public const int MaxTagLength = 5;
    public const int MaxDescriptionLength = 500;
    public const int MaxMembers = 50;
    public const int MaxAllies = 5;

    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Tag { get; set; }

    /// <summary>Upper-cased copies, so that names and tags are unique whatever the case.</summary>
    public required string NormalizedName { get; set; }

    public required string NormalizedTag { get; set; }
    public string Description { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Letters and digits only, so that a tag cannot pose as markup or as someone's name.</summary>
    public static bool ValidTag(string tag) =>
        tag.Length is >= MinTagLength and <= MaxTagLength && tag.All(char.IsLetterOrDigit);

    public static bool ValidName(string name) =>
        name.Length is >= MinNameLength and <= MaxNameLength
        && name == name.Trim()
        && name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.');

    public static string Normalize(string text) => text.ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
}

/// <summary>A player in a clan. A player is in at most one.</summary>
public sealed class ClanMember
{
    public long Id { get; set; }
    public Guid ClanId { get; set; }
    public Guid UserId { get; set; }
    public ClanRole Role { get; set; }
    public DateTimeOffset JoinedAt { get; set; }

    /// <summary>The newest chat message the member has read, for the unread count.</summary>
    public long LastReadChatId { get; set; }
}

public sealed class ClanInvite
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);
    public const int MaxPerPlayer = 10;

    public long Id { get; set; }
    public Guid ClanId { get; set; }
    public Guid UserId { get; set; }
    public Guid? InvitedBy { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

/// <summary>
/// The relation between two clans, stored once with <see cref="ClanA"/> the smaller id. An alliance is
/// pending until the other side accepts; a declaration of enmity is not.
/// </summary>
public sealed class ClanRelation
{
    public long Id { get; set; }
    public Guid ClanA { get; set; }
    public Guid ClanB { get; set; }
    public Diplomacy Kind { get; set; }
    public bool Pending { get; set; }
    public Guid ProposedBy { get; set; }

    public static (Guid A, Guid B) Pair(Guid one, Guid other) => one.CompareTo(other) < 0 ? (one, other) : (other, one);
}

public sealed class ClanMessage
{
    public const int MaxLength = 500;
    public const int KeptCount = 500;
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(30);

    public long Id { get; set; }
    public Guid ClanId { get; set; }

    /// <summary>Null once the author's account is deleted.</summary>
    public Guid? UserId { get; set; }

    public required string Text { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public bool Pinned { get; set; }
}
