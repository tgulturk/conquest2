using Conquest.Domain.Villages;

namespace Conquest.Application;

/// <summary>A village brought up to <see cref="Now"/>, with its unfinished orders.</summary>
public sealed record VillageState(
    Village Village, IReadOnlyList<ConstructionOrder> Queue, double Speed, DateTimeOffset Now);

public interface IVillageService
{
    Task<IReadOnlyList<VillageState>> OwnedByAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Returns null on success, otherwise an error code. "NotFound" also covers foreign villages.</summary>
    Task<string?> BuildAsync(Guid userId, Guid villageId, int buildingId, CancellationToken cancellationToken);

    Task<string?> CancelAsync(Guid userId, Guid villageId, long orderId, CancellationToken cancellationToken);
}
