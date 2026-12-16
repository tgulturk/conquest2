using Conquest.Application;
using Conquest.Domain;
using Conquest.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Players;

internal sealed class PlayerService(
    ConquestDbContext db, TimeProvider time, ILookupNormalizer names, IVillageNotifier notifier, Push.PushQueue push) : IPlayerService
{
    private const int MailCount = 100;

    public async Task<IReadOnlyList<NewsItem>> NewsAsync(CancellationToken cancellationToken) =>
        await db.News.AsNoTracking()
            .OrderByDescending(n => n.Date).ThenByDescending(n => n.Id)
            .Take(10)
            .ToListAsync(cancellationToken);

    // Every ranking is computed from all villages, a few thousand rows at the planned size. Cache it
    // (HybridCache) if the query shows up in the traces.
    public async Task<IReadOnlyList<Ranking>> RankingsAsync(CancellationToken cancellationToken)
    {
        var villages = await db.Villages
            .AsNoTracking()
            .Include(v => v.Buildings)
            .Where(v => v.OwnerId != null)
            .ToListAsync(cancellationToken);
        var users = await db.Users
            .Where(u => db.Villages.Any(v => v.OwnerId == u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.UserName!, cancellationToken);
        var tags = await db.ClanMembers.AsNoTracking()
            .Join(db.Clans, m => m.ClanId, c => c.Id, (m, c) => new { m.UserId, c.Tag })
            .ToDictionaryAsync(x => x.UserId, x => x.Tag, cancellationToken);
        var avatars = await db.UserProfiles
            .Where(p => p.AvatarVersion != null)
            .Select(p => new { p.UserId, p.AvatarVersion })
            .ToDictionaryAsync(p => p.UserId, p => p.AvatarVersion, cancellationToken);

        return villages
            .GroupBy(v => v.OwnerId!.Value)
            .Where(owner => users.ContainsKey(owner.Key))
            .Select(owner => (Id: owner.Key, Name: users[owner.Key], Villages: owner.Count(), Points: owner.Sum(v => v.Points)))
            .OrderByDescending(player => player.Points).ThenBy(player => player.Name, StringComparer.OrdinalIgnoreCase)
            .Select((player, index) => new Ranking(
                index + 1, player.Name, player.Villages, player.Points, player.Points / player.Villages,
                tags.GetValueOrDefault(player.Id), avatars.GetValueOrDefault(player.Id)))
            .ToList();
    }

    public async Task<PlayerProfile?> ProfileAsync(string name, CancellationToken cancellationToken)
    {
        var userId = await FindAsync(name, cancellationToken);
        if (userId is null)
        {
            return null;
        }

        var villages = await db.Villages
            .AsNoTracking()
            .Include(v => v.Buildings)
            .Where(v => v.OwnerId == userId)
            .OrderBy(v => v.CreatedAt)
            .ToListAsync(cancellationToken);
        var normalized = names.NormalizeName(name.Trim());
        var ranking = (await RankingsAsync(cancellationToken))
            .SingleOrDefault(r => names.NormalizeName(r.Name) == normalized);

        var clan = await db.ClanMembers.AsNoTracking()
            .Where(m => m.UserId == userId)
            .Join(db.Clans, m => m.ClanId, c => c.Id, (m, c) => c)
            .SingleOrDefaultAsync(cancellationToken);

        var own = await OwnProfileAsync(userId.Value, cancellationToken);

        return ranking is null
            ? null
            : new PlayerProfile(
                ranking.Name,
                ranking.Rank,
                ranking.Points,
                villages.Select(v => new PlayerVillage(v.Name, v.X, v.Y, v.Points)).ToList(),
                clan?.Id, clan?.Name, clan?.Tag, own.About, own.AvatarVersion);
    }

    public async Task<OwnProfile> OwnProfileAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.UserProfiles
            .Where(p => p.UserId == userId)
            .Select(p => new OwnProfile(p.About, p.AvatarVersion))
            .SingleOrDefaultAsync(cancellationToken)
        ?? new OwnProfile("", null);

    public async Task<string?> SetAboutAsync(Guid userId, string about, CancellationToken cancellationToken)
    {
        about = about.ReplaceLineEndings("\n").Trim();
        if (about.Length > UserProfile.MaxAboutLength || about.Contains('\0'))
        {
            return "AboutTooLong";
        }

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "UserProfiles" ("UserId", "About") VALUES ({userId}, {about})
            ON CONFLICT ("UserId") DO UPDATE SET "About" = EXCLUDED."About"
            """,
            cancellationToken);
        return null;
    }

    public async Task<string?> SetAvatarAsync(Guid userId, byte[]? image, CancellationToken cancellationToken)
    {
        if (image is null)
        {
            await db.UserProfiles.Where(p => p.UserId == userId).ExecuteUpdateAsync(
                set => set
                    .SetProperty(p => p.Avatar, (byte[]?)null)
                    .SetProperty(p => p.AvatarType, (string?)null)
                    .SetProperty(p => p.AvatarVersion, (long?)null),
                cancellationToken);
            return null;
        }

        if (image.Length > UserProfile.MaxAvatarBytes || ImageType(image) is not { } type)
        {
            return "InvalidAvatar";
        }

        var version = time.GetUtcNow().ToUnixTimeMilliseconds();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "UserProfiles" ("UserId", "About", "Avatar", "AvatarType", "AvatarVersion")
            VALUES ({userId}, '', {image}, {type}, {version})
            ON CONFLICT ("UserId") DO UPDATE SET
                "Avatar" = EXCLUDED."Avatar", "AvatarType" = EXCLUDED."AvatarType", "AvatarVersion" = EXCLUDED."AvatarVersion"
            """,
            cancellationToken);
        return null;
    }

    public async Task<AvatarImage?> AvatarAsync(string name, CancellationToken cancellationToken)
    {
        if (await FindAsync(name, cancellationToken) is not { } userId)
        {
            return null;
        }

        return await db.UserProfiles
            .Where(p => p.UserId == userId && p.Avatar != null)
            .Select(p => new AvatarImage(p.Avatar!, p.AvatarType!))
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>By the file's first bytes, whatever the client called it. Null for anything else, SVG included.</summary>
    private static string? ImageType(ReadOnlySpan<byte> image) =>
        image.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? "image/jpeg"
        : image.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? "image/png"
        : image.Length > 12 && image.StartsWith("RIFF"u8) && image[8..].StartsWith("WEBP"u8) ? "image/webp"
        : null;

    public async Task<Notices> NoticesAsync(Guid userId, CancellationToken cancellationToken)
    {
        var messages = await db.Messages.CountAsync(
            m => m.RecipientId == userId && m.RecipientFolder == MessageFolder.Inbox && !m.Read, cancellationToken);
        var battles = await db.BattleReports.CountAsync(
            r => (r.AttackerId == userId && !r.AttackerRead && !r.AttackerDeleted)
                || (r.DefenderId == userId && r.DefenderInformed && !r.DefenderRead && !r.DefenderDeleted),
            cancellationToken);
        var trades = await db.TradeReports.CountAsync(
            r => (r.SenderId == userId && !r.SenderRead && !r.SenderDeleted)
                || (r.ReceiverId == userId && !r.ReceiverRead && !r.ReceiverDeleted),
            cancellationToken);

        var chat = await db.ClanMembers
            .Where(m => m.UserId == userId)
            .Select(m => db.ClanMessages.Count(c => c.ClanId == m.ClanId && c.Id > m.LastReadChatId && c.UserId != userId))
            .SingleOrDefaultAsync(cancellationToken);

        return new Notices(messages, battles + trades, chat);
    }

    public async Task<IReadOnlyList<MailItem>> MessagesAsync(
        Guid userId, Mailbox box, CancellationToken cancellationToken)
    {
        var outbox = box == Mailbox.Outbox;
        var folder = box == Mailbox.Trash ? MessageFolder.Trash : MessageFolder.Inbox;
        var messages = outbox
            ? db.Messages.Where(m => m.SenderId == userId && !m.SenderDeleted)
            : db.Messages.Where(m => m.RecipientId == userId && m.RecipientFolder == folder);

        return await messages
            .AsNoTracking()
            .OrderByDescending(m => m.SentAt).ThenByDescending(m => m.Id)
            .Take(MailCount)
            .Select(m => new MailItem(
                m.Id,
                db.Users.Where(u => u.Id == (outbox ? m.RecipientId : m.SenderId)).Select(u => u.UserName)
                    .FirstOrDefault(),
                m.Subject,
                m.Body,
                m.SentAt,
                m.Read))
            .ToListAsync(cancellationToken);
    }

    public async Task<string?> SendMessageAsync(
        Guid userId, string to, string subject, string body, CancellationToken cancellationToken)
    {
        subject = subject.Trim();
        if (subject.Length == 0 || string.IsNullOrWhiteSpace(body))
        {
            return "EmptyMessage";
        }

        if (subject.Length > Message.MaxSubjectLength || body.Length > Message.MaxBodyLength)
        {
            return "MessageTooLong";
        }

        if (await FindAsync(to, cancellationToken) is not { } recipient)
        {
            return "UnknownPlayer";
        }

        db.Messages.Add(new Message
        {
            SenderId = userId,
            RecipientId = recipient,
            Subject = subject,
            Body = body,
            SentAt = time.GetUtcNow(),
        });
        if (recipient != userId)
        {
            push.MessageReceived(recipient, subject);
        }

        await db.SaveChangesAsync(cancellationToken);
        await notifier.MessageReceivedAsync(recipient, cancellationToken);

        return null;
    }

    public async Task<string?> SendFeedbackAsync(
        Guid userId, string kind, string body, CancellationToken cancellationToken)
    {
        // By name only: TryParse would also take any number.
        if (!Enum.GetNames<FeedbackKind>().Contains(kind))
        {
            return "InvalidFeedbackKind";
        }

        body = body.Trim();
        if (body.Length == 0)
        {
            return "EmptyFeedback";
        }

        if (body.Length > Feedback.MaxBodyLength)
        {
            return "FeedbackTooLong";
        }

        db.Feedback.Add(new Feedback
        {
            UserId = userId,
            Kind = Enum.Parse<FeedbackKind>(kind),
            Body = body,
            CreatedAt = time.GetUtcNow(),
        });
        await db.SaveChangesAsync(cancellationToken);
        return null;
    }

    public Task MarkMessagesReadAsync(Guid userId, long[] ids, CancellationToken cancellationToken) =>
        db.Messages
            .Where(m => ids.Contains(m.Id) && m.RecipientId == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(m => m.Read, true), cancellationToken);

    public Task DeleteMessagesAsync(Guid userId, Mailbox box, long[] ids, CancellationToken cancellationToken)
    {
        var chosen = db.Messages.Where(m => ids.Contains(m.Id));

        if (box == Mailbox.Outbox)
        {
            return chosen.Where(m => m.SenderId == userId)
                .ExecuteUpdateAsync(set => set.SetProperty(m => m.SenderDeleted, true), cancellationToken);
        }

        var (from, to) = box == Mailbox.Trash
            ? (MessageFolder.Trash, MessageFolder.Removed)
            : (MessageFolder.Inbox, MessageFolder.Trash);

        return chosen.Where(m => m.RecipientId == userId && m.RecipientFolder == from)
            .ExecuteUpdateAsync(set => set.SetProperty(m => m.RecipientFolder, to), cancellationToken);
    }

    public Task RestoreMessagesAsync(Guid userId, long[] ids, CancellationToken cancellationToken) =>
        db.Messages
            .Where(m => ids.Contains(m.Id) && m.RecipientId == userId && m.RecipientFolder == MessageFolder.Trash)
            .ExecuteUpdateAsync(
                set => set.SetProperty(m => m.RecipientFolder, MessageFolder.Inbox), cancellationToken);

    private async Task<Guid?> FindAsync(string name, CancellationToken cancellationToken)
    {
        var normalized = names.NormalizeName(name.Trim());
        return await db.Users
            .Where(u => u.NormalizedUserName == normalized)
            .Select(u => (Guid?)u.Id)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
