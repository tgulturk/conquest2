using Microsoft.AspNetCore.Identity;

namespace Conquest.Infrastructure.Persistence;

public sealed class User : IdentityUser<Guid>
{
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
