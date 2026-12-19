using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Villages;

/// <summary>
/// What holding the obelisk is worth. Whoever holds it, and everyone in the holder's clan, gets the world's bonus
/// on production, attack and defence; a holder without a clan keeps it alone.
/// </summary>
internal static class ObeliskBonuses
{
    /// <summary>The players that share the bonus of the world's obelisk, and its size in percent.</summary>
    public static async Task<(HashSet<Guid> Members, int Percent)> GroupAsync(
        ConquestDbContext db, int worldId, CancellationToken cancellationToken)
    {
        var holder = await db.Villages.AsNoTracking()
            .Where(v => v.WorldId == worldId && v.IsObelisk)
            .Select(v => v.ObeliskHolderId)
            .SingleOrDefaultAsync(cancellationToken);
        if (holder is not { } user)
        {
            return ([], 0);
        }

        var percent = await db.Worlds.Where(w => w.Id == worldId).Select(w => w.ObeliskBonusPercent)
            .SingleAsync(cancellationToken);
        var clan = await db.ClanMembers.Where(m => m.UserId == user).Select(m => (Guid?)m.ClanId)
            .SingleOrDefaultAsync(cancellationToken);
        var members = clan is { } id
            ? await db.ClanMembers.Where(m => m.ClanId == id).Select(m => m.UserId).ToListAsync(cancellationToken)
            : [];
        members.Add(user);
        return (members.ToHashSet(), percent);
    }

    /// <summary>The bonus in percent of one player in a battle: the world's, or 0 outside the holder's clan.</summary>
    public static async Task<Func<Guid?, int>> OfAsync(
        ConquestDbContext db, int worldId, CancellationToken cancellationToken)
    {
        var (members, percent) = await GroupAsync(db, worldId, cancellationToken);
        return owner => owner is { } user && members.Contains(user) ? percent : 0;
    }

    /// <summary>
    /// Brings the production bonus of every village in line with who holds the obelisk now: a capture, somebody
    /// joining or leaving the clan, a deleted holder, a new percentage. A village is settled at <paramref name="at"/>
    /// at its old rate before it changes. A village somebody else is writing is left for the next call.
    /// </summary>
    public static async Task RefreshAsync(ConquestDbContext db, DateTimeOffset at, CancellationToken cancellationToken)
    {
        foreach (var world in await db.Worlds.AsNoTracking().Select(w => new { w.Id, w.Speed }).ToListAsync(cancellationToken))
        {
            var (members, percent) = await GroupAsync(db, world.Id, cancellationToken);
            var inGroup = members.ToArray();
            var stale = await db.Villages.AsNoTracking()
                .Where(v => v.WorldId == world.Id && v.OwnerId != null
                    && ((inGroup.Contains(v.OwnerId.Value) && v.ProductionBonusPercent != percent)
                        || (!inGroup.Contains(v.OwnerId.Value) && v.ProductionBonusPercent != 0)))
                .Select(v => v.Id)
                .ToListAsync(cancellationToken);

            foreach (var id in stale)
            {
                db.ChangeTracker.Clear();
                var village = await db.Villages.Include(v => v.Buildings).SingleAsync(v => v.Id == id, cancellationToken);
                var queue = await db.ConstructionOrders.Where(o => o.VillageId == id).ToListAsync(cancellationToken);
                var wanted = village.OwnerId is { } owner && members.Contains(owner) ? percent : 0;
                db.ConstructionOrders.RemoveRange(village.ApplyProductionBonus(wanted, queue, at, world.Speed));
                db.Entry(village).Property(v => v.ResourcesUpdatedAt).IsModified = true;
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateConcurrencyException)
                {
                    // Someone else wrote this village just now; the next call sees it again.
                }
            }
        }

        db.ChangeTracker.Clear();
    }
}
