using Conquest.Application;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Persistence;

internal sealed class VillageQueries(ConquestDbContext db) : IVillageQueries
{
    public async Task<IReadOnlyList<Village>> OwnedByAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Villages
            .AsNoTracking()
            .Include(v => v.Buildings.OrderBy(b => b.BuildingId))
            .Where(v => v.OwnerId == userId)
            .OrderBy(v => v.CreatedAt)
            .ToListAsync(cancellationToken);
}
