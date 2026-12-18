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
    /// Places a village on a free clearing of the map, from the middle outwards.
    /// Returns false when every clearing is taken.
    /// </summary>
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

            var free = MapSlots.Cells
                .Where(cell => cell.X < world.MapSize && cell.Y < world.MapSize && !taken.Contains(cell))
                .ToList();

            if (free.Count == 0)
            {
                return false;
            }

            var (cellX, cellY) = ChooseSlot(free, world.MapSize);
            db.Villages.Add(Village.Found(world.Id, ownerId, $"{ownerName} köyü", cellX, cellY, time.GetUtcNow(), capital: true));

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

    /// <summary>Clearings nearest the map centre that nobody settles: the very middle stays empty.</summary>
    private const int SkipCentre = 3;

    /// <summary>Clearings farthest from the centre that newcomers do not get until the rest are full: the rim is for bandits.</summary>
    private const int SkipRim = 10;

    /// <summary>
    /// The map fills from the middle outwards. A newcomer takes one of the three free clearings nearest the
    /// centre, leaving out the innermost few and the outer rim. Only when those are all taken does the rim open.
    /// </summary>
    private static (int X, int Y) ChooseSlot(List<(int X, int Y)> free, int mapSize)
    {
        var centre = (mapSize - 1) / 2.0;
        double Distance((int X, int Y) cell) => Math.Pow(cell.X - centre, 2) + Math.Pow(cell.Y - centre, 2);

        var ranked = MapSlots.Cells
            .Where(cell => cell.X < mapSize && cell.Y < mapSize)
            .OrderBy(Distance)
            .ToList();
        var band = ranked.Skip(SkipCentre).Take(Math.Max(0, ranked.Count - SkipCentre - SkipRim)).ToHashSet();

        var candidates = free.Where(band.Contains).ToList();
        if (candidates.Count == 0)
        {
            candidates = free;
        }

        var nearest = candidates.OrderBy(Distance).Take(Math.Min(3, candidates.Count)).ToList();
        return nearest[Random.Shared.Next(nearest.Count)];
    }
}
