using Conquest.Application;
using Conquest.Domain;
using Conquest.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Clans;

internal sealed class ClanService(
    ConquestDbContext db, TimeProvider time, ILookupNormalizer names, IVillageNotifier notifier) : IClanService
{
    private const int ChatPage = 100;
    private const string NotFound = "NotFound";
    private const string NotAllowed = "NotAllowed";

    // ---- Reading

    public async Task<ClanDetails?> MineAsync(Guid userId, CancellationToken cancellationToken)
    {
        var member = await db.ClanMembers.AsNoTracking().SingleOrDefaultAsync(m => m.UserId == userId, cancellationToken);
        if (member is null)
        {
            return null;
        }

        var standings = await StandingsAsync(cancellationToken);
        var standing = standings.Single(s => s.Clan.Id == member.ClanId);
        var now = time.GetUtcNow();

        var invites = member.Role >= ClanRole.Officer
            ? await db.ClanInvites.AsNoTracking()
                .Where(i => i.ClanId == member.ClanId && i.ExpiresAt > now)
                .OrderBy(i => i.Id)
                .Select(i => new ClanInviteItem(
                    i.Id, standing.Clan.Id, standing.Clan.Name, standing.Clan.Tag,
                    db.Users.Where(u => u.Id == i.UserId).Select(u => u.UserName!).First(), i.ExpiresAt))
                .ToListAsync(cancellationToken)
            : [];
        var unread = await db.ClanMessages.CountAsync(
            m => m.ClanId == member.ClanId && m.Id > member.LastReadChatId && m.UserId != userId, cancellationToken);

        return new ClanDetails(
            standing.Clan.Id, standing.Clan.Name, standing.Clan.Tag, standing.Clan.Description, member.Role,
            standing.Points, standing.Rank,
            await MembersAsync(standing.Clan.Id, cancellationToken),
            await RelationsAsync(standing.Clan.Id, cancellationToken),
            invites, unread);
    }

    public async Task<ClanProfile?> ProfileAsync(Guid clanId, CancellationToken cancellationToken)
    {
        var standing = (await StandingsAsync(cancellationToken)).SingleOrDefault(s => s.Clan.Id == clanId);
        return standing is null
            ? null
            : new ClanProfile(
                standing.Clan.Id, standing.Clan.Name, standing.Clan.Tag, standing.Clan.Description,
                standing.Points, standing.Rank, await MembersAsync(clanId, cancellationToken));
    }

    public async Task<IReadOnlyList<ClanRanking>> RankingsAsync(CancellationToken cancellationToken) =>
        (await StandingsAsync(cancellationToken))
            .Select(s => new ClanRanking(s.Rank, s.Clan.Id, s.Clan.Name, s.Clan.Tag, s.Members, s.Points))
            .ToList();

    public async Task<IReadOnlyDictionary<Guid, string>> TagsAsync(
        IEnumerable<Guid> userIds, CancellationToken cancellationToken)
    {
        var ids = userIds.Distinct().ToList();
        return await db.ClanMembers.AsNoTracking()
            .Where(m => ids.Contains(m.UserId))
            .Join(db.Clans, m => m.ClanId, c => c.Id, (m, c) => new { m.UserId, c.Tag })
            .ToDictionaryAsync(x => x.UserId, x => x.Tag, cancellationToken);
    }

    public async Task<bool> SameClanAsync(Guid one, Guid other, CancellationToken cancellationToken) =>
        one != other
        && await db.ClanMembers.Where(m => m.UserId == one)
            .AnyAsync(m => db.ClanMembers.Any(o => o.UserId == other && o.ClanId == m.ClanId), cancellationToken);

    public async Task<IReadOnlyList<ClanInviteItem>> InvitesAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return await db.ClanInvites.AsNoTracking()
            .Where(i => i.UserId == userId && i.ExpiresAt > now)
            .OrderBy(i => i.Id)
            .Join(db.Clans, i => i.ClanId, c => c.Id, (i, c) => new ClanInviteItem(
                i.Id, c.Id, c.Name, c.Tag, db.Users.Where(u => u.Id == userId).Select(u => u.UserName!).First(),
                i.ExpiresAt))
            .ToListAsync(cancellationToken);
    }

    private sealed record Standing(Clan Clan, int Members, int Points, int Rank);

    /// <summary>
    /// Every clan with its points, a few hundred rows at most: like the player ranking, computed from all
    /// the members' villages each time.
    /// </summary>
    private async Task<List<Standing>> StandingsAsync(CancellationToken cancellationToken)
    {
        var clans = await db.Clans.AsNoTracking().ToListAsync(cancellationToken);
        var members = await db.ClanMembers.AsNoTracking().ToListAsync(cancellationToken);
        var points = await PointsAsync(members.Select(m => m.UserId).ToList(), cancellationToken);

        return clans
            .Select(clan =>
            {
                var own = members.Where(m => m.ClanId == clan.Id).ToList();
                return (Clan: clan, Members: own.Count, Points: own.Sum(m => points.GetValueOrDefault(m.UserId)));
            })
            .OrderByDescending(c => c.Points).ThenBy(c => c.Clan.Name, StringComparer.OrdinalIgnoreCase)
            .Select((c, index) => new Standing(c.Clan, c.Members, c.Points, index + 1))
            .ToList();
    }

    private async Task<Dictionary<Guid, int>> PointsAsync(List<Guid> owners, CancellationToken cancellationToken)
    {
        var villages = await db.Villages.AsNoTracking()
            .Include(v => v.Buildings)
            .Where(v => v.OwnerId != null && owners.Contains(v.OwnerId.Value))
            .ToListAsync(cancellationToken);
        return villages.GroupBy(v => v.OwnerId!.Value).ToDictionary(g => g.Key, g => g.Sum(v => v.Points));
    }

    private async Task<List<ClanMemberItem>> MembersAsync(Guid clanId, CancellationToken cancellationToken)
    {
        var members = await db.ClanMembers.AsNoTracking().Where(m => m.ClanId == clanId).ToListAsync(cancellationToken);
        var ids = members.Select(m => m.UserId).ToList();
        var points = await PointsAsync(ids, cancellationToken);
        var counts = await db.Villages.AsNoTracking()
            .Where(v => v.OwnerId != null && ids.Contains(v.OwnerId.Value))
            .GroupBy(v => v.OwnerId!.Value)
            .Select(g => new { Owner = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Owner, g => g.Count, cancellationToken);
        var users = await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName!, cancellationToken);

        return members
            .OrderByDescending(m => m.Role).ThenBy(m => m.JoinedAt).ThenBy(m => m.Id)
            .Select(m => new ClanMemberItem(
                m.UserId, users.GetValueOrDefault(m.UserId, "?"), m.Role, points.GetValueOrDefault(m.UserId), counts.GetValueOrDefault(m.UserId), m.JoinedAt))
            .ToList();
    }

    private async Task<List<ClanRelationItem>> RelationsAsync(Guid clanId, CancellationToken cancellationToken)
    {
        var rows = await db.ClanRelations.AsNoTracking()
            .Where(r => r.ClanA == clanId || r.ClanB == clanId)
            .ToListAsync(cancellationToken);
        var others = rows.Select(r => r.ClanA == clanId ? r.ClanB : r.ClanA).ToList();
        var clans = await db.Clans.AsNoTracking().Where(c => others.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);

        return rows
            .Select(r =>
            {
                var other = clans[r.ClanA == clanId ? r.ClanB : r.ClanA];
                return new ClanRelationItem(other.Id, other.Name, other.Tag, r.Kind, r.Pending, r.ProposedBy != clanId);
            })
            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // ---- Founding, joining, leaving

    public async Task<string?> CreateAsync(Guid userId, string name, string tag, CancellationToken cancellationToken)
    {
        name = name.Trim();
        tag = tag.Trim();
        if (!Clan.ValidName(name))
        {
            return "InvalidName";
        }

        if (!Clan.ValidTag(tag))
        {
            return "InvalidTag";
        }

        if (await db.ClanMembers.AnyAsync(m => m.UserId == userId, cancellationToken))
        {
            return "AlreadyInClan";
        }

        var (normalName, normalTag) = (Clan.Normalize(name), Clan.Normalize(tag));
        if (await db.Clans.AnyAsync(c => c.NormalizedName == normalName, cancellationToken))
        {
            return "NameTaken";
        }

        if (await db.Clans.AnyAsync(c => c.NormalizedTag == normalTag, cancellationToken))
        {
            return "TagTaken";
        }

        var now = time.GetUtcNow();
        var clan = new Clan
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Tag = tag,
            NormalizedName = normalName,
            NormalizedTag = normalTag,
            CreatedAt = now,
        };
        db.Clans.Add(clan);
        db.ClanMembers.Add(new ClanMember { ClanId = clan.Id, UserId = userId, Role = ClanRole.Leader, JoinedAt = now });
        await db.ClanInvites.Where(i => i.UserId == userId).ExecuteDeleteAsync(cancellationToken);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Someone took the name, or this player joined a clan, between the checks and the save.
            db.ChangeTracker.Clear();
            return await db.ClanMembers.AnyAsync(m => m.UserId == userId, cancellationToken) ? "AlreadyInClan" : "NameTaken";
        }

        return null;
    }

    public async Task<string?> DescribeAsync(Guid userId, string description, CancellationToken cancellationToken)
    {
        description = description.Trim();
        if (description.Length > Clan.MaxDescriptionLength)
        {
            return "DescriptionTooLong";
        }

        if (await MembershipAsync(userId, cancellationToken) is not { } member)
        {
            return NotFound;
        }

        if (member.Role < ClanRole.Officer)
        {
            return NotAllowed;
        }

        await db.Clans.Where(c => c.Id == member.ClanId)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.Description, description), cancellationToken);
        await TellAsync(member.ClanId, cancellationToken);
        return null;
    }

    public async Task<string?> DisbandAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } member)
        {
            return NotFound;
        }

        if (member.Role != ClanRole.Leader)
        {
            return NotAllowed;
        }

        var others = await MemberIdsAsync(member.ClanId, cancellationToken);
        await db.Clans.Where(c => c.Id == member.ClanId).ExecuteDeleteAsync(cancellationToken);
        await notifier.ClanChangedAsync(others, cancellationToken);
        return null;
    }

    public async Task<string?> InviteAsync(Guid userId, string player, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } member)
        {
            return NotFound;
        }

        if (member.Role < ClanRole.Officer)
        {
            return NotAllowed;
        }

        var normalized = names.NormalizeName(player.Trim());
        var target = await db.Users.Where(u => u.NormalizedUserName == normalized)
            .Select(u => (Guid?)u.Id).SingleOrDefaultAsync(cancellationToken);
        if (target is not { } invited)
        {
            return "UnknownPlayer";
        }

        if (await db.ClanMembers.AnyAsync(m => m.UserId == invited, cancellationToken))
        {
            return "AlreadyInClan";
        }

        if (await db.ClanMembers.CountAsync(m => m.ClanId == member.ClanId, cancellationToken) >= Clan.MaxMembers)
        {
            return "ClanFull";
        }

        var now = time.GetUtcNow();
        await db.ClanInvites.Where(i => i.ClanId == member.ClanId && i.UserId == invited && i.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);
        if (await db.ClanInvites.AnyAsync(i => i.ClanId == member.ClanId && i.UserId == invited, cancellationToken))
        {
            return "AlreadyInvited";
        }

        if (await db.ClanInvites.CountAsync(i => i.UserId == invited && i.ExpiresAt > now, cancellationToken)
            >= ClanInvite.MaxPerPlayer)
        {
            return "TooManyInvites";
        }

        db.ClanInvites.Add(new ClanInvite
        {
            ClanId = member.ClanId,
            UserId = invited,
            InvitedBy = userId,
            ExpiresAt = now + ClanInvite.Lifetime,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return "AlreadyInvited";
        }

        await notifier.ClanChangedAsync([invited, .. await MemberIdsAsync(member.ClanId, cancellationToken)], cancellationToken);
        return null;
    }

    public async Task<string?> RemoveInviteAsync(Guid userId, long inviteId, CancellationToken cancellationToken)
    {
        var invite = await db.ClanInvites.AsNoTracking().SingleOrDefaultAsync(i => i.Id == inviteId, cancellationToken);
        if (invite is null)
        {
            return NotFound;
        }

        if (invite.UserId != userId)
        {
            var member = await MembershipAsync(userId, cancellationToken);
            if (member is null || member.ClanId != invite.ClanId || member.Role < ClanRole.Officer)
            {
                return NotFound;
            }
        }

        await db.ClanInvites.Where(i => i.Id == inviteId).ExecuteDeleteAsync(cancellationToken);
        await notifier.ClanChangedAsync([invite.UserId, .. await MemberIdsAsync(invite.ClanId, cancellationToken)], cancellationToken);
        return null;
    }

    public Task<string?> AcceptInviteAsync(Guid userId, long inviteId, CancellationToken cancellationToken) =>
        SerializedAsync(() => AcceptInviteCoreAsync(userId, inviteId, cancellationToken), cancellationToken);

    /// <summary>
    /// The caps on members and allies are counted and then written. One lock for all of them, so that
    /// requests sent at once cannot all pass the count; these commands are rare.
    /// </summary>
    private async Task<string?> SerializedAsync(Func<Task<string?>> command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(4815162342)", cancellationToken);
        var error = await command();
        await transaction.CommitAsync(cancellationToken);
        return error;
    }

    private async Task<string?> AcceptInviteCoreAsync(Guid userId, long inviteId, CancellationToken cancellationToken)
    {
        var invite = await db.ClanInvites.AsNoTracking()
            .SingleOrDefaultAsync(i => i.Id == inviteId && i.UserId == userId, cancellationToken);
        if (invite is null)
        {
            return NotFound;
        }

        if (invite.ExpiresAt <= time.GetUtcNow())
        {
            return "InviteExpired";
        }

        if (await db.ClanMembers.AnyAsync(m => m.UserId == userId, cancellationToken))
        {
            return "AlreadyInClan";
        }

        if (await db.ClanMembers.CountAsync(m => m.ClanId == invite.ClanId, cancellationToken) >= Clan.MaxMembers)
        {
            return "ClanFull";
        }

        db.ClanMembers.Add(new ClanMember
        {
            ClanId = invite.ClanId,
            UserId = userId,
            Role = ClanRole.Member,
            JoinedAt = time.GetUtcNow(),
            // What was said before the player came is not an unread message.
            LastReadChatId = await db.ClanMessages.Where(m => m.ClanId == invite.ClanId)
                .Select(m => (long?)m.Id).MaxAsync(cancellationToken) ?? 0,
        });
        db.ClanInvites.RemoveRange(await db.ClanInvites.Where(i => i.UserId == userId).ToListAsync(cancellationToken));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return "AlreadyInClan";
        }

        await TellAsync(invite.ClanId, cancellationToken);
        return null;
    }

    public async Task<string?> LeaveAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } member)
        {
            return NotFound;
        }

        // The leader hands over or disbands; a clan is never left without one.
        if (member.Role == ClanRole.Leader)
        {
            return "LeaderMustHandOver";
        }

        db.ClanMembers.Remove(member);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.ClanChangedAsync([userId, .. await MemberIdsAsync(member.ClanId, cancellationToken)], cancellationToken);
        return null;
    }

    public async Task<string?> KickAsync(Guid userId, Guid memberId, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } actor)
        {
            return NotFound;
        }

        var target = await db.ClanMembers.SingleOrDefaultAsync(
            m => m.UserId == memberId && m.ClanId == actor.ClanId, cancellationToken);
        if (target is null)
        {
            return NotFound;
        }

        // An officer removes members; only the leader removes officers; nobody removes themselves or the leader.
        if (target.UserId == userId || target.Role == ClanRole.Leader || actor.Role <= target.Role)
        {
            return NotAllowed;
        }

        db.ClanMembers.Remove(target);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.ClanChangedAsync([memberId, .. await MemberIdsAsync(actor.ClanId, cancellationToken)], cancellationToken);
        return null;
    }

    public async Task<string?> SetRoleAsync(Guid userId, Guid memberId, ClanRole role, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } actor)
        {
            return NotFound;
        }

        if (actor.Role != ClanRole.Leader)
        {
            return NotAllowed;
        }

        if (role == ClanRole.Leader)
        {
            return "InvalidRole";
        }

        var target = await db.ClanMembers.SingleOrDefaultAsync(
            m => m.UserId == memberId && m.ClanId == actor.ClanId, cancellationToken);
        if (target is null)
        {
            return NotFound;
        }

        if (target.Role == ClanRole.Leader)
        {
            return NotAllowed;
        }

        target.Role = role;
        await db.SaveChangesAsync(cancellationToken);
        await TellAsync(actor.ClanId, cancellationToken);
        return null;
    }

    public async Task<string?> TransferAsync(Guid userId, Guid memberId, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } actor)
        {
            return NotFound;
        }

        if (actor.Role != ClanRole.Leader)
        {
            return NotAllowed;
        }

        var target = await db.ClanMembers.SingleOrDefaultAsync(
            m => m.UserId == memberId && m.ClanId == actor.ClanId, cancellationToken);
        if (target is null || target.UserId == userId)
        {
            return NotFound;
        }

        target.Role = ClanRole.Leader;
        actor.Role = ClanRole.Officer;
        await db.SaveChangesAsync(cancellationToken);
        await TellAsync(actor.ClanId, cancellationToken);
        return null;
    }

    public async Task RemovePlayerAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } member)
        {
            return;
        }

        var others = await db.ClanMembers
            .Where(m => m.ClanId == member.ClanId && m.UserId != userId)
            .OrderByDescending(m => m.Role).ThenBy(m => m.JoinedAt).ThenBy(m => m.Id)
            .ToListAsync(cancellationToken);

        if (others.Count == 0)
        {
            await db.Clans.Where(c => c.Id == member.ClanId).ExecuteDeleteAsync(cancellationToken);
            // The row went with the clan: forget it, or deleting the user would try to delete it again.
            db.Entry(member).State = EntityState.Detached;
            return;
        }

        if (member.Role == ClanRole.Leader)
        {
            others[0].Role = ClanRole.Leader;
        }

        db.ClanMembers.Remove(member);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.ClanChangedAsync(others.Select(m => m.UserId).ToList(), cancellationToken);
    }

    // ---- Diplomacy

    public Task<string?> SetRelationAsync(
        Guid userId, Guid clanId, Diplomacy? kind, CancellationToken cancellationToken) =>
        SerializedAsync(() => SetRelationCoreAsync(userId, clanId, kind, cancellationToken), cancellationToken);

    private async Task<string?> SetRelationCoreAsync(
        Guid userId, Guid clanId, Diplomacy? kind, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } member)
        {
            return NotFound;
        }

        if (member.Role < ClanRole.Officer)
        {
            return NotAllowed;
        }

        var own = member.ClanId;
        if (own == clanId)
        {
            return "SameClan";
        }

        if (!await db.Clans.AnyAsync(c => c.Id == clanId, cancellationToken))
        {
            return NotFound;
        }

        var (a, b) = ClanRelation.Pair(own, clanId);
        var row = await db.ClanRelations.SingleOrDefaultAsync(r => r.ClanA == a && r.ClanB == b, cancellationToken);

        switch (kind)
        {
            case null:
                if (row is null)
                {
                    return null;
                }

                // Either side drops an alliance or a proposal; only who declared enmity ends it.
                if (row.Kind == Diplomacy.Enemy && row.ProposedBy != own)
                {
                    return "EnemyDeclared";
                }

                db.ClanRelations.Remove(row);
                break;

            case Diplomacy.Enemy:
                if (row is null)
                {
                    db.ClanRelations.Add(new ClanRelation { ClanA = a, ClanB = b, Kind = Diplomacy.Enemy, ProposedBy = own });
                }
                else
                {
                    row.Kind = Diplomacy.Enemy;
                    row.Pending = false;
                    row.ProposedBy = own;
                }

                break;

            default:
                if (row is { Kind: Diplomacy.Ally } && (!row.Pending || row.ProposedBy == own))
                {
                    return null;
                }

                if (row is { Kind: Diplomacy.Ally, Pending: true })
                {
                    // The other side had already proposed it: proposing back is accepting.
                    return await AcceptAllianceCoreAsync(userId, clanId, cancellationToken);
                }

                if (row is { Kind: Diplomacy.Enemy } && row.ProposedBy != own)
                {
                    return "EnemyDeclared";
                }

                if (await AlliesAsync(own, includeProposed: true, cancellationToken) >= Clan.MaxAllies)
                {
                    return "TooManyAllies";
                }

                if (row is null)
                {
                    db.ClanRelations.Add(new ClanRelation
                    {
                        ClanA = a, ClanB = b, Kind = Diplomacy.Ally, Pending = true, ProposedBy = own,
                    });
                }
                else
                {
                    row.Kind = Diplomacy.Ally;
                    row.Pending = true;
                    row.ProposedBy = own;
                }

                break;
        }

        return await SaveRelationAsync(own, clanId, cancellationToken);
    }

    public Task<string?> AcceptAllianceAsync(Guid userId, Guid clanId, CancellationToken cancellationToken) =>
        SerializedAsync(() => AcceptAllianceCoreAsync(userId, clanId, cancellationToken), cancellationToken);

    private async Task<string?> AcceptAllianceCoreAsync(Guid userId, Guid clanId, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } member)
        {
            return NotFound;
        }

        if (member.Role < ClanRole.Officer)
        {
            return NotAllowed;
        }

        var (a, b) = ClanRelation.Pair(member.ClanId, clanId);
        var row = await db.ClanRelations.SingleOrDefaultAsync(r => r.ClanA == a && r.ClanB == b, cancellationToken);
        if (row is not { Kind: Diplomacy.Ally, Pending: true } || row.ProposedBy == member.ClanId)
        {
            return NotFound;
        }

        if (await AlliesAsync(member.ClanId, includeProposed: false, cancellationToken) >= Clan.MaxAllies
            || await AlliesAsync(clanId, includeProposed: false, cancellationToken) >= Clan.MaxAllies)
        {
            return "TooManyAllies";
        }

        row.Pending = false;
        return await SaveRelationAsync(member.ClanId, clanId, cancellationToken);
    }

    private Task<int> AlliesAsync(Guid clanId, bool includeProposed, CancellationToken cancellationToken) =>
        db.ClanRelations.CountAsync(
            r => (r.ClanA == clanId || r.ClanB == clanId) && r.Kind == Diplomacy.Ally
                && (!r.Pending || (includeProposed && r.ProposedBy == clanId)),
            cancellationToken);

    private async Task<string?> SaveRelationAsync(Guid one, Guid other, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return "TryAgain";
        }

        await TellAsync(one, cancellationToken);
        await TellAsync(other, cancellationToken);
        return null;
    }

    // ---- Chat

    public async Task<ChatState?> ChatAsync(Guid userId, long after, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } member)
        {
            return null;
        }

        var rows = db.ClanMessages.AsNoTracking().Where(m => m.ClanId == member.ClanId);
        var lines = after > 0
            ? await rows.Where(m => m.Id > after).OrderBy(m => m.Id).Take(ChatPage).ToListAsync(cancellationToken)
            : (await rows.OrderByDescending(m => m.Id).Take(ChatPage).ToListAsync(cancellationToken)).AsEnumerable().Reverse().ToList();
        var pinned = await rows.Where(m => m.Pinned).OrderByDescending(m => m.Id).FirstOrDefaultAsync(cancellationToken);

        var authors = lines.Concat(pinned is null ? [] : [pinned]).Select(m => m.UserId).OfType<Guid>().Distinct().ToList();
        var users = await db.Users.Where(u => authors.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName!, cancellationToken);
        ChatLine Line(ClanMessage m) => new(
            m.Id, m.UserId is { } author ? users.GetValueOrDefault(author) : null, m.Text, m.CreatedAt, m.Pinned,
            m.UserId == userId);

        // Reading it is what marks it read.
        if (lines.Count > 0 && lines[^1].Id > member.LastReadChatId)
        {
            var newest = lines[^1].Id;
            await db.ClanMembers.Where(m => m.Id == member.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(m => m.LastReadChatId, newest), cancellationToken);
        }

        return new ChatState(lines.Select(Line).ToList(), pinned is null ? null : Line(pinned), member.Role >= ClanRole.Officer);
    }

    public async Task<string?> SayAsync(Guid userId, string text, CancellationToken cancellationToken)
    {
        text = text.Trim();
        if (text.Length == 0)
        {
            return "EmptyMessage";
        }

        if (text.Length > ClanMessage.MaxLength)
        {
            return "MessageTooLong";
        }

        if (await MembershipAsync(userId, cancellationToken) is not { } member)
        {
            return NotFound;
        }

        var line = new ClanMessage { ClanId = member.ClanId, UserId = userId, Text = text, CreatedAt = time.GetUtcNow() };
        db.ClanMessages.Add(line);
        await db.SaveChangesAsync(cancellationToken);
        await TellAsync(member.ClanId, cancellationToken);
        return null;
    }

    public async Task<string?> DeleteChatAsync(Guid userId, long messageId, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } member)
        {
            return NotFound;
        }

        var line = await db.ClanMessages.AsNoTracking()
            .SingleOrDefaultAsync(m => m.Id == messageId && m.ClanId == member.ClanId, cancellationToken);
        if (line is null)
        {
            return NotFound;
        }

        if (line.UserId != userId && member.Role < ClanRole.Officer)
        {
            return NotAllowed;
        }

        await db.ClanMessages.Where(m => m.Id == messageId).ExecuteDeleteAsync(cancellationToken);
        await TellAsync(member.ClanId, cancellationToken);
        return null;
    }

    public async Task<string?> PinChatAsync(Guid userId, long? messageId, CancellationToken cancellationToken)
    {
        if (await MembershipAsync(userId, cancellationToken) is not { } member)
        {
            return NotFound;
        }

        if (member.Role < ClanRole.Officer)
        {
            return NotAllowed;
        }

        if (messageId is { } id
            && !await db.ClanMessages.AnyAsync(m => m.Id == id && m.ClanId == member.ClanId, cancellationToken))
        {
            return NotFound;
        }

        await db.ClanMessages.Where(m => m.ClanId == member.ClanId && m.Pinned)
            .ExecuteUpdateAsync(set => set.SetProperty(m => m.Pinned, false), cancellationToken);
        if (messageId is { } pin)
        {
            await db.ClanMessages.Where(m => m.Id == pin)
                .ExecuteUpdateAsync(set => set.SetProperty(m => m.Pinned, true), cancellationToken);
        }

        await TellAsync(member.ClanId, cancellationToken);
        return null;
    }

    public async Task<int> CleanupAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var gone = await db.ClanInvites.Where(i => i.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken);
        var old = now - ClanMessage.KeptFor;
        gone += await db.ClanMessages.Where(m => m.CreatedAt < old && !m.Pinned).ExecuteDeleteAsync(cancellationToken);

        var crowded = await db.ClanMessages.GroupBy(m => m.ClanId)
            .Where(g => g.Count() > ClanMessage.KeptCount)
            .Select(g => g.Key)
            .ToListAsync(cancellationToken);
        foreach (var clanId in crowded)
        {
            var oldest = await db.ClanMessages.Where(m => m.ClanId == clanId)
                .OrderByDescending(m => m.Id).Skip(ClanMessage.KeptCount).Select(m => m.Id)
                .FirstAsync(cancellationToken);
            gone += await db.ClanMessages.Where(m => m.ClanId == clanId && m.Id <= oldest && !m.Pinned)
                .ExecuteDeleteAsync(cancellationToken);
        }

        return gone;
    }

    // ---- Helpers

    private Task<ClanMember?> MembershipAsync(Guid userId, CancellationToken cancellationToken) =>
        db.ClanMembers.SingleOrDefaultAsync(m => m.UserId == userId, cancellationToken);

    private async Task<List<Guid>> MemberIdsAsync(Guid clanId, CancellationToken cancellationToken) =>
        await db.ClanMembers.Where(m => m.ClanId == clanId).Select(m => m.UserId).ToListAsync(cancellationToken);

    private async Task TellAsync(Guid clanId, CancellationToken cancellationToken) =>
        await notifier.ClanChangedAsync(await MemberIdsAsync(clanId, cancellationToken), cancellationToken);
}
