using Conquest.Domain;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Conquest.Infrastructure.Accounts;

internal sealed class VillageFounder(ConquestDbContext db, TimeProvider time)
{
    private const int Attempts = 10;

    public async Task<bool> HasRoomAsync(CancellationToken cancellationToken)
    {
        var world = await db.Worlds.SingleAsync(w => w.Id == World.DefaultId, cancellationToken);
        var taken = (await db.Villages
                .Where(v => v.WorldId == world.Id)
                .Select(v => new { v.X, v.Y })
                .ToListAsync(cancellationToken))
            .Select(v => (v.X, v.Y))
            .ToHashSet();

        return MapSlots.Cells.Any(cell => cell.X < world.MapSize && cell.Y < world.MapSize && !taken.Contains(cell));
    }

    /// <summary>
    /// Places a village on a free clearing of the map, as far as it can from the villages already there.
    /// Returns false when every clearing is taken.
    /// </summary>
    public async Task<bool> FoundAsync(Guid ownerId, string ownerName, CancellationToken cancellationToken)
    {
        var world = await db.Worlds.SingleAsync(w => w.Id == World.DefaultId, cancellationToken);

        for (var attempt = 1; ; attempt++)
        {
            var existing = (await db.Villages
                    .Where(v => v.WorldId == world.Id)
                    .Select(v => new { v.X, v.Y })
                    .ToListAsync(cancellationToken))
                .Select(v => (v.X, v.Y))
                .ToList();
            var taken = existing.ToHashSet();

            var free = MapSlots.Cells
                .Where(cell => cell.X < world.MapSize && cell.Y < world.MapSize && !taken.Contains(cell))
                .ToList();

            if (free.Count == 0)
            {
                return false;
            }

            var (cellX, cellY) = ChooseSlot(free, existing);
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

    /// <summary>
    /// One of the few free clearings farthest from every village already on the map, so that newcomers
    /// do not start next to each other. The pick among them is random.
    /// </summary>
    private static (int X, int Y) ChooseSlot(List<(int X, int Y)> free, List<(int X, int Y)> existing)
    {
        if (existing.Count == 0)
        {
            return free[Random.Shared.Next(free.Count)];
        }

        var best = free
            .OrderByDescending(cell => existing.Min(other =>
                (cell.X - other.X) * (cell.X - other.X) + (cell.Y - other.Y) * (cell.Y - other.Y)))
            .Take(Math.Min(4, free.Count))
            .ToList();
        return best[Random.Shared.Next(best.Count)];
    }
}
