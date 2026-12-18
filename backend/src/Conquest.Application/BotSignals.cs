using Conquest.Domain;
using Conquest.Domain.Villages;

namespace Conquest.Application;

/// <summary>The bot defences that the admin can turn on and off while the game runs.</summary>
public interface IRuntimeSettings
{
    /// <summary>Asking for proof before an attack. Needs Turnstile to be set up too.</summary>
    bool ChallengeEnabled { get; }

    /// <summary>Bait in the village list.</summary>
    bool DecoysEnabled { get; }

    /// <summary>The trade ministry, where resources are swapped at a fixed rate.</summary>
    ExchangeSettings Exchange { get; }
}

public sealed record AdminBotSettings(bool Challenge, bool Decoys);

public sealed record RequestSample(
    Guid UserId,
    DateTimeOffset At,
    SampleKind Kind,
    string Method,
    string Path,
    string? Address,
    string? UserAgent,
    bool BrowserHeaders,
    bool ScriptAgent);

/// <summary>Takes a note of a request without waiting for the database: the notes are saved a batch at a time.</summary>
public interface IRequestSampler
{
    void Enqueue(RequestSample sample);
}

public interface IBotSignalService
{
    /// <summary>Saves what the sampler has gathered and drops what is too old to count.</summary>
    Task FlushAsync(CancellationToken cancellationToken);

    /// <summary>Players with something on record in the last day, the likeliest bot first.</summary>
    Task<AdminBotPage> BotsAsync(int page, CancellationToken cancellationToken);

    /// <summary>The score of one player over the last day; 0 with nothing on record.</summary>
    Task<int> ScoreAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// A trusted player, such as the admin's own account, scores 0 whatever the notes say.
    /// Takes hold at once on this server and within seconds on any other.
    /// </summary>
    Task SetTrustedAsync(Guid userId, bool trusted, CancellationToken cancellationToken);

    /// <summary>Null when there is no such player.</summary>
    Task<AdminBotDetail?> BotAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed record AdminBotPage(int Total, int PageSize, IReadOnlyList<AdminBot> Items);

public sealed record AdminBot(
    Guid PlayerId,
    string Player,
    int Score,
    IReadOnlyList<string> Reasons,
    int Commands,
    int Beats,
    int ActiveHours,
    DateTimeOffset LastSeen,
    double CommandsPerHour,
    int PeakPerHour,
    int Attacks,
    int Targets,
    bool Trusted = false,
    IReadOnlyList<AdminBotTrap>? Traps = null);

/// <summary>A trap the player fell into: a honeypot address, or a place or stock only the bait told. Counted over the last day.</summary>
/// <param name="Kind">Honeypot, DecoyTargeted or DecoyResources.</param>
public sealed record AdminBotTrap(string Kind, string Path, int Count, DateTimeOffset LastAt);

/// <summary>One reason of a score, with its points. It has a time when it happened at a moment, and none when it shows over the whole day.</summary>
public sealed record AdminBotFinding(string Reason, int Points, DateTimeOffset? At);

/// <summary>The addresses and user agents a player was seen with in the last day, the most used first.</summary>
/// <param name="Hourly">Commands by hour of the day, UTC, from 0.</param>
/// <param name="Events">The bait that was shown or taken, the newest first.</param>
public sealed record AdminBotDetail(
    AdminBot Bot,
    IReadOnlyList<AdminBotValue> Addresses,
    IReadOnlyList<AdminBotValue> UserAgents,
    int[] Hourly,
    IReadOnlyList<AdminBotEvent> Events,
    IReadOnlyList<AdminBotFinding> Findings);

/// <param name="Kind">A name of <c>SampleKind</c>: Honeypot, DecoyShown, DecoyOffered, DecoyTargeted or DecoyResources.</param>
public sealed record AdminBotEvent(DateTimeOffset At, string Kind, string Path);

public sealed record AdminBotValue(string Value, int Count);
