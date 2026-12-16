using Microsoft.AspNetCore.Identity;

namespace Conquest.Infrastructure.Persistence;

public sealed class User : IdentityUser<Guid>
{
    public const int MaxBanReasonLength = 500;

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Why the player was shut out, for the admin panel. The ban itself is the lockout.</summary>
    public string? BanReason { get; set; }
}

/// <summary>
/// The public text and picture of a player. Apart from <see cref="User"/>, which is loaded on every
/// check of the sign-in cookie and should not carry a picture.
/// </summary>
public sealed class UserProfile
{
    public const int MaxAboutLength = 500;
    public const int MaxAvatarBytes = 100 * 1024;

    public Guid UserId { get; set; }
    public string About { get; set; } = "";
    public byte[]? Avatar { get; set; }
    public string? AvatarType { get; set; }
    /// <summary>Changes with every upload, so that the picture's address does too.</summary>
    public long? AvatarVersion { get; set; }
}

public enum FeedbackKind
{
    Bug,
    Suggestion,
}

/// <summary>A bug report or a suggestion a player left for the admins.</summary>
public sealed class Feedback
{
    public const int MaxBodyLength = 2000;

    public long Id { get; set; }

    /// <summary>Null once the account is deleted.</summary>
    public Guid? UserId { get; set; }

    public FeedbackKind Kind { get; set; }
    public required string Body { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class LoginRecord
{
    public long Id { get; set; }

    /// <summary>Null when the name or e-mail matched no account.</summary>
    public Guid? UserId { get; set; }

    public required string IpAddress { get; set; }
    public bool Succeeded { get; set; }
    public DateTimeOffset At { get; set; }
}

public sealed class OutboxEmail
{
    public long Id { get; set; }
    public required string To { get; set; }
    public required string Subject { get; set; }

    /// <summary>Cleared once sent, because it carries a confirmation or reset token.</summary>
    public required string Body { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}
