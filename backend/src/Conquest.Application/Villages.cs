using Conquest.Domain.Villages;

namespace Conquest.Application;

public interface IVillageQueries
{
    Task<IReadOnlyList<Village>> OwnedByAsync(Guid userId, CancellationToken cancellationToken);
}
