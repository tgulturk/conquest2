using Conquest.Domain;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Conquest.Infrastructure.Accounts;

internal sealed class VillageFounder(ConquestDbContext db, TimeProvider time)
{
    private const int Attempts = 10;

    /// <summary>Places a village on a random free cell. Returns false when the map is full.</summary>
    public async Task<bool> FoundAsync(Guid ownerId, string ownerName, CancellationToken cancellationToken)
    {
        var world = await db.Worlds.SingleAsync(w => w.Id == World.DefaultId, cancellationToken);

        for (var attempt = 1; ; attempt++)
        {
            var taken = (await db.Villages
                    .Where(v => v.WorldId == world.Id)
                    .Select(v => new { v.X, v.Y })
                    .ToListAsync(cancellationToken))
                .Select(v => (v.X, v.Y))
                .ToHashSet();

            var free = (from x in Enumerable.Range(0, world.MapSize)
                        from y in Enumerable.Range(0, world.MapSize)
                        where !taken.Contains((x, y))
                        select (x, y)).ToList();

            if (free.Count == 0)
            {
                return false;
            }

            var (cellX, cellY) = free[Random.Shared.Next(free.Count)];
            db.Villages.Add(Village.Found(world.Id, ownerId, $"{ownerName} köyü", cellX, cellY, time.GetUtcNow()));

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (DbUpdateException exception) when (
                attempt < Attempts
                && exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Another registration took the cell first. EF has rolled back to its savepoint.
                foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList())
                {
                    entry.State = EntityState.Detached;
                }
            }
        }
    }
}
