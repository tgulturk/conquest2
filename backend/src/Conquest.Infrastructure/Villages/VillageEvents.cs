using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Villages;

internal static class VillageEvents
{
    /// <summary>
    /// Marks everything the village has under way for removal, without refunds: orders, its armies wherever
    /// they are and its merchants. What others have sent towards it stays. Saved with the caller's changes.
    /// </summary>
    public static async Task DropEventsAsync(
        this ConquestDbContext db, Guid villageId, CancellationToken cancellationToken) =>
        db.Events.RemoveRange(await db.Events.Where(e => e.VillageId == villageId).ToListAsync(cancellationToken));
}
