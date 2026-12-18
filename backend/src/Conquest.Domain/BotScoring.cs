namespace Conquest.Domain;

/// <summary>What one request of a signed-in player was, for spotting programs that play in place of people.</summary>
public enum SampleKind : byte
{
    /// <summary>A GET of the game's API.</summary>
    Read,

    /// <summary>A request that changes something.</summary>
    Command,

    /// <summary>The page telling that someone touched the mouse, keyboard or screen.</summary>
    Beat,

    /// <summary>A request to an address no page of the game ever calls.</summary>
    Honeypot,

    /// <summary>The server put a made-up incoming attack in this player's village list.</summary>
    DecoyShown,

    /// <summary>The server put made-up, far too high stock in this player's village list.</summary>
    DecoyOffered,

    /// <summary>The player aimed an army or goods at a place only the made-up attack came from.</summary>
    DecoyTargeted,

    /// <summary>The player tried to pay for something the made-up stock seemed to cover but the real one did not.</summary>
    DecoyResources,
}

/// <summary>One attack the player's armies made.</summary>
public readonly record struct Attack(DateTimeOffset At, int X, int Y);

/// <param name="BrowserHeaders">Carries the headers every browser sends and most HTTP libraries do not.</param>
/// <param name="ScriptAgent">The User-Agent is empty or names an HTTP library or a command line tool.</param>
public readonly record struct Sample(DateTimeOffset At, SampleKind Kind, bool BrowserHeaders, bool ScriptAgent);

/// <summary>Reasons are codes the admin panel turns into text.</summary>
/// <summary>One reason a score holds, with its points and when it happened. The time is empty for what is only seen over the whole day, like a rhythm.</summary>
public readonly record struct Finding(string Reason, int Points, DateTimeOffset? At);

/// <param name="Hourly">Commands by hour of the day, UTC, from 0.</param>
/// <param name="Findings">The reasons in the order they were found, each with its points, and its time when it has one.</param>
public sealed record BotAssessment(
    int Score,
    IReadOnlyList<string> Reasons,
    int Commands,
    int Beats,
    int ActiveHours,
    int[] Hourly,
    int Attacks,
    int Targets,
    IReadOnlyList<Finding> Findings);

/// <summary>
/// Scores a day of a player's requests from 0 (plays like a person) to 100 (a program). No single signal
/// proves anything: a score is a reason to look, and the panel shows why it is what it is.
/// </summary>
public static class BotScoring
{
    /// <summary>Below this many commands there is too little to judge the rhythm or the missing beats.</summary>
    public const int MinCommands = 20;

    public const int MinBursts = 8;

    /// <summary>Requests closer than this belong to one visit; a program makes its round in one go.</summary>
    public static readonly TimeSpan BurstGap = TimeSpan.FromSeconds(20);

    public const double RegularCoefficient = 0.6;
    public const int AroundTheClockHours = 21;

    /// <summary>Below this many attacks there is no telling a habit from a few raids.</summary>
    public const int MinAttacks = 8;

    public const int AttackAroundTheClockHours = 18;

    /// <summary>A reaction to the made-up attack: a command this soon after it showed, with no sign of a person.</summary>
    public static readonly TimeSpan ReactionTime = TimeSpan.FromSeconds(90);

    public static readonly TimeSpan BeatMemory = TimeSpan.FromMinutes(3);

    /// <summary>
    /// A person can answer one made-up attack by chance: from a hidden tab, another device or a window the page
    /// gets no mouse from. Twice, in two windows hours apart, is the program.
    /// </summary>
    public const int MinReactions = 2;

    public const string Honeypot = "Honeypot";
    public const string DecoyTargeted = "DecoyTargeted";
    public const string DecoyResources = "DecoyResources";
    public const string ReactedToDecoy = "ReactedToDecoy";
    public const string RepeatedTargets = "RepeatedTargets";
    public const string RegularAttacks = "RegularAttacks";
    public const string AttackAroundTheClock = "AttackAroundTheClock";
    public const string NoHumanActivity = "NoHumanActivity";
    public const string RegularRhythm = "RegularRhythm";
    public const string AroundTheClock = "AroundTheClock";
    public const string ScriptAgent = "ScriptAgent";
    public const string NoBrowserHeaders = "NoBrowserHeaders";

    /// <param name="samples">Oldest first.</param>
    /// <param name="attacks">Oldest first.</param>
    public static BotAssessment Assess(IReadOnlyList<Sample> samples, IReadOnlyList<Attack>? attacks = null)
    {
        attacks ??= [];
        var requests = samples.Where(s => s.Kind is SampleKind.Read or SampleKind.Command).ToList();
        var commands = samples.Count(s => s.Kind == SampleKind.Command);
        var beats = samples.Count(s => s.Kind == SampleKind.Beat);
        var hours = requests.Select(s => s.At.UtcDateTime.Hour).Distinct().Count();
        var hourly = new int[24];
        foreach (var command in samples.Where(s => s.Kind == SampleKind.Command))
        {
            hourly[command.At.UtcDateTime.Hour]++;
        }

        var score = 0;
        var reasons = new List<string>();

        var findings = new List<Finding>();

        void Add(int points, string reason, DateTimeOffset? at = null)
        {
            score += points;
            reasons.Add(reason);
            findings.Add(new Finding(reason, points, at));
        }

        DateTimeOffset? Last(SampleKind kind) =>
            samples.Where(s => s.Kind == kind).Select(s => (DateTimeOffset?)s.At).LastOrDefault();

        if (Last(SampleKind.Honeypot) is { } honeypot)
        {
            Add(100, Honeypot, honeypot);
        }

        if (Last(SampleKind.DecoyTargeted) is { } targeted)
        {
            Add(80, DecoyTargeted, targeted);
        }

        if (Last(SampleKind.DecoyResources) is { } paid)
        {
            Add(40, DecoyResources, paid);
        }

        if (LastAnswer(samples) is { } answered)
        {
            Add(20, ReactedToDecoy, answered);
        }

        var enough = commands >= MinCommands;

        // The page reports every minute that somebody used it. A day of commands with none of that is a
        // program talking to the API directly.
        if (enough && beats == 0)
        {
            Add(30, NoHumanActivity);
        }

        if (enough && IsRegular(requests.Select(r => r.At)))
        {
            Add(25, RegularRhythm);
        }

        if (enough && hours >= AroundTheClockHours)
        {
            Add(20, AroundTheClock);
        }

        if (enough && requests.Count(s => s.ScriptAgent) * 2 >= requests.Count)
        {
            Add(25, ScriptAgent);
        }

        if (enough && requests.Count(s => !s.BrowserHeaders) * 10 >= requests.Count * 9)
        {
            Add(15, NoBrowserHeaders);
        }

        var targets = attacks.Select(a => (a.X, a.Y)).Distinct().Count();
        if (attacks.Count >= MinAttacks)
        {
            // Raiding the same few villages again and again is what farming looks like, by hand or by program.
            if ((attacks.Count - targets) * 10 >= attacks.Count * 6)
            {
                Add(15, RepeatedTargets);
            }

            if (IsRegular(attacks.Select(a => a.At)))
            {
                Add(20, RegularAttacks);
            }

            if (attacks.Select(a => a.At.UtcDateTime.Hour).Distinct().Count() >= AttackAroundTheClockHours)
            {
                Add(15, AttackAroundTheClock);
            }
        }

        return new BotAssessment(Math.Min(score, 100), reasons, commands, beats, hours, hourly, attacks.Count, targets, findings);
    }

    /// <summary>
    /// The made-up attack shows to anyone who reads the API and to nobody on the page. A command within
    /// moments of it, while no mouse or key has been touched for minutes, is the program answering it.
    /// </summary>
    private static DateTimeOffset? LastAnswer(IReadOnlyList<Sample> samples)
    {
        var answers = samples
            .Where(s => s.Kind == SampleKind.DecoyShown)
            .Select(shown => samples.FirstOrDefault(command =>
                command.Kind == SampleKind.Command
                && command.At > shown.At
                && command.At - shown.At <= ReactionTime
                && !samples.Any(b => b.Kind == SampleKind.Beat && b.At <= command.At && command.At - b.At <= BeatMemory)))
            .Where(command => command.At != default)
            .Select(command => command.At)
            .ToList();

        return answers.Count >= MinReactions ? answers[^1] : null;
    }

    /// <summary>
    /// A program that wakes every minute or two keeps near the same time between rounds. People's visits come
    /// at all sorts of gaps, so their spread is wide next to the average.
    /// </summary>
    private static bool IsRegular(IEnumerable<DateTimeOffset> times)
    {
        var starts = new List<DateTimeOffset>();
        DateTimeOffset? previous = null;
        foreach (var at in times)
        {
            if (previous is null || at - previous.Value > BurstGap)
            {
                starts.Add(at);
            }

            previous = at;
        }

        if (starts.Count < MinBursts + 1)
        {
            return false;
        }

        var gaps = starts.Zip(starts.Skip(1), (a, b) => (b - a).TotalSeconds).ToList();
        var mean = gaps.Average();
        var deviation = Math.Sqrt(gaps.Sum(g => (g - mean) * (g - mean)) / gaps.Count);

        return mean > 0 && deviation / mean < RegularCoefficient;
    }
}
