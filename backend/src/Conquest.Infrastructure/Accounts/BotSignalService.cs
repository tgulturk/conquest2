using System.Collections.Concurrent;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Accounts;

/// <summary>The notes wait here between the request and the next flush. Past the cap the newest are dropped.</summary>
internal sealed class RequestSampler : IRequestSampler
{
    internal const int Capacity = 50_000;

    internal ConcurrentQueue<RequestSample> Queue { get; } = new();

    public void Enqueue(RequestSample sample)
    {
        if (Queue.Count < Capacity)
        {
            Queue.Enqueue(sample);
        }
    }
}

internal sealed class BotSignalService(
    ConquestDbContext db, RequestSampler sampler, RuntimeSettings settings, TimeProvider time) : IBotSignalService
{
    private const int PageSize = 50;
    private const int Batch = 2_000;
    private static readonly TimeSpan Window = TimeSpan.FromHours(24);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(3);

    /// <summary>What a flagged player's notes can fill. A day of play is a few thousand.</summary>
    private const int MaxRows = 200_000;

    public async Task FlushAsync(CancellationToken cancellationToken)
    {
        // Rides on the flush, which runs every few seconds: picks up what another server's admin set.
        await settings.RefreshAsync(db, cancellationToken);

        var rows = new List<RequestLog>();
        while (sampler.Queue.TryDequeue(out var sample))
        {
            rows.Add(new RequestLog
            {
                UserId = sample.UserId,
                At = sample.At,
                Kind = sample.Kind,
                Method = sample.Method,
                Path = Cut(sample.Path, RequestLog.MaxPathLength)!,
                Address = sample.Address,
                UserAgent = Cut(sample.UserAgent, RequestLog.MaxUserAgentLength),
                BrowserHeaders = sample.BrowserHeaders,
                ScriptAgent = sample.ScriptAgent,
            });

            if (rows.Count >= Batch)
            {
                await Save(rows, cancellationToken);
                rows.Clear();
            }
        }

        await Save(rows, cancellationToken);

        var oldest = time.GetUtcNow() - Retention;
        await db.RequestLogs.Where(r => r.At < oldest).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<AdminBotPage> BotsAsync(int page, CancellationToken cancellationToken)
    {
        var since = time.GetUtcNow() - Window;
        var rows = await db.RequestLogs.AsNoTracking()
            .Where(r => r.At >= since)
            .OrderBy(r => r.At)
            .Take(MaxRows)
            .Select(r => new { r.UserId, Sample = new Sample(r.At, r.Kind, r.BrowserHeaders, r.ScriptAgent), r.Path })
            .ToListAsync(cancellationToken);

        var attacks = await AttacksAsync(since, null, cancellationToken);
        var grouped = rows.GroupBy(r => r.UserId).ToList();
        var ids = grouped.Select(g => g.Key).ToList();
        var names = await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.UserName })
            .ToDictionaryAsync(u => u.Id, u => u.UserName ?? "", cancellationToken);

        var bots = grouped
            .Select(g => Describe(
                g.Key, names.GetValueOrDefault(g.Key, ""), g.Select(r => r.Sample).ToList(),
                attacks.GetValueOrDefault(g.Key) ?? [],
                Traps(g.Where(r => IsTrap(r.Sample.Kind)).Select(r => (r.Sample.Kind, r.Path, r.Sample.At)))))
            .OrderByDescending(b => b.Score).ThenByDescending(b => b.Commands).ThenBy(b => b.Player)
            .ToList();

        return new AdminBotPage(bots.Count, PageSize, bots.Skip(Math.Max(page - 1, 0) * PageSize).Take(PageSize).ToList());
    }

    public async Task<int> ScoreAsync(Guid userId, CancellationToken cancellationToken)
    {
        var since = time.GetUtcNow() - Window;
        var samples = await db.RequestLogs.AsNoTracking()
            .Where(r => r.UserId == userId && r.At >= since)
            .OrderBy(r => r.At)
            .Take(MaxRows)
            .Select(r => new Sample(r.At, r.Kind, r.BrowserHeaders, r.ScriptAgent))
            .ToListAsync(cancellationToken);
        var attacks = (await AttacksAsync(since, userId, cancellationToken)).GetValueOrDefault(userId) ?? [];

        return settings.TrustedPlayers.Contains(userId) ? 0 : BotScoring.Assess(samples, attacks).Score;
    }

    public async Task<AdminBotDetail?> BotAsync(Guid userId, CancellationToken cancellationToken)
    {
        var name = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => u.UserName).SingleOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return null;
        }

        var since = time.GetUtcNow() - Window;
        var rows = await db.RequestLogs.AsNoTracking()
            .Where(r => r.UserId == userId && r.At >= since)
            .OrderBy(r => r.At)
            .Take(MaxRows)
            .ToListAsync(cancellationToken);

        var attacks = (await AttacksAsync(since, userId, cancellationToken)).GetValueOrDefault(userId) ?? [];
        var samples = rows.Select(r => new Sample(r.At, r.Kind, r.BrowserHeaders, r.ScriptAgent)).ToList();
        var assessment = BotScoring.Assess(samples, attacks);
        var bot = Describe(
            userId, name, samples, attacks,
            Traps(rows.Where(r => IsTrap(r.Kind)).Select(r => (r.Kind, r.Path, r.At))));

        return new AdminBotDetail(
            bot,
            Counted(rows.Select(r => r.Address)),
            Counted(rows.Select(r => r.UserAgent)),
            assessment.Hourly,
            rows.Where(r => r.Kind >= SampleKind.Honeypot)
                .OrderByDescending(r => r.At)
                .Take(50)
                .Select(r => new AdminBotEvent(r.At, r.Kind.ToString(), r.Path))
                .ToList(),
            assessment.Findings
                .OrderByDescending(f => f.At.HasValue).ThenByDescending(f => f.At).ThenByDescending(f => f.Points)
                .Select(f => new AdminBotFinding(f.Reason, f.Points, f.At))
                .ToList());
    }

    /// <summary>The traps a player took, not the bait that was only shown to them, which everybody gets.</summary>
    private static bool IsTrap(SampleKind kind) =>
        kind is SampleKind.Honeypot or SampleKind.DecoyTargeted or SampleKind.DecoyResources;

    private static List<AdminBotTrap> Traps(IEnumerable<(SampleKind Kind, string Path, DateTimeOffset At)> rows) =>
        rows.GroupBy(r => (r.Kind, r.Path))
            .Select(g => new AdminBotTrap(g.Key.Kind.ToString(), g.Key.Path, g.Count(), g.Max(r => r.At)))
            .OrderByDescending(t => t.LastAt)
            .ToList();

    /// <summary>Attacks that reached their target, by the player who sent them, oldest first. Bandit villages count.</summary>
    private async Task<Dictionary<Guid, List<Attack>>> AttacksAsync(
        DateTimeOffset since, Guid? player, CancellationToken cancellationToken)
    {
        var reports = await db.BattleReports.AsNoTracking()
            .Where(r => r.AttackerId != null && r.At >= since && (player == null || r.AttackerId == player))
            .OrderBy(r => r.At)
            .Select(r => new { Player = r.AttackerId!.Value, r.At, r.DefenderX, r.DefenderY })
            .ToListAsync(cancellationToken);

        return reports.GroupBy(r => r.Player)
            .ToDictionary(g => g.Key, g => g.Select(r => new Attack(r.At, r.DefenderX, r.DefenderY)).ToList());
    }

    private AdminBot Describe(
        Guid userId, string name, List<Sample> samples, List<Attack> attacks, IReadOnlyList<AdminBotTrap> traps)
    {
        var assessment = BotScoring.Assess(samples, attacks);
        var trusted = settings.TrustedPlayers.Contains(userId);
        return new AdminBot(
            userId, name, trusted ? 0 : assessment.Score, assessment.Reasons,
            assessment.Commands, assessment.Beats, assessment.ActiveHours, samples[^1].At,
            Math.Round(assessment.Commands / Window.TotalHours, 1), assessment.Hourly.Max(),
            assessment.Attacks, assessment.Targets, trusted, traps);
    }

    public async Task SetTrustedAsync(Guid userId, bool trusted, CancellationToken cancellationToken)
    {
        var ids = settings.TrustedPlayers.ToHashSet();
        if (trusted)
        {
            ids.Add(userId);
        }
        else
        {
            ids.Remove(userId);
        }

        var value = string.Join(',', ids);
        var row = await db.AppSettings.SingleOrDefaultAsync(s => s.Key == RuntimeSettings.Trusted, cancellationToken);
        if (row is null)
        {
            db.AppSettings.Add(new AppSetting { Key = RuntimeSettings.Trusted, Value = value });
        }
        else
        {
            row.Value = value;
        }

        await db.SaveChangesAsync(cancellationToken);
        settings.Apply(new Dictionary<string, string> { [RuntimeSettings.Trusted] = value });
    }

    private static List<AdminBotValue> Counted(IEnumerable<string?> values) =>
        values.GroupBy(v => v ?? "")
            .Select(g => new AdminBotValue(g.Key, g.Count()))
            .OrderByDescending(v => v.Count).ThenBy(v => v.Value)
            .Take(10)
            .ToList();

    private async Task Save(List<RequestLog> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return;
        }

        // A player deleted since the request would fail the whole batch on the foreign key.
        var ids = rows.Select(r => r.UserId).Distinct().ToList();
        var known = (await db.Users.Where(u => ids.Contains(u.Id)).Select(u => u.Id).ToListAsync(cancellationToken)).ToHashSet();

        db.RequestLogs.AddRange(rows.Where(r => known.Contains(r.UserId)));
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    private static string? Cut(string? value, int length) =>
        value is not null && value.Length > length ? value[..length] : value;
}
