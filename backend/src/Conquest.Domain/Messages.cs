namespace Conquest.Domain;

/// <summary>
/// An announcement on the sign-in page. As in the legacy game there is no screen for writing one:
/// rows are added in the database.
/// </summary>
public sealed class NewsItem
{
    public long Id { get; set; }
    public DateOnly Date { get; set; }
    public required string Text { get; set; }
}

/// <summary>Where the recipient has put a message.</summary>
public enum MessageFolder
{
    Inbox,
    Trash,
    Removed,
}

/// <summary>A message between two players. Each side deletes its own copy.</summary>
public sealed class Message
{
    public const int MaxSubjectLength = 100;
    public const int MaxBodyLength = 2000;

    public long Id { get; set; }

    /// <summary>Null when the account has been deleted, as for the recipient.</summary>
    public Guid? SenderId { get; set; }

    public Guid? RecipientId { get; set; }

    public required string Subject { get; set; }
    public required string Body { get; set; }
    public DateTimeOffset SentAt { get; set; }
    public bool Read { get; set; }
    public bool SenderDeleted { get; set; }
    public MessageFolder RecipientFolder { get; set; }
}
