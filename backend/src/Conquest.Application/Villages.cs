using Conquest.Domain.Combat;
using Conquest.Domain.Villages;

namespace Conquest.Application;

/// <summary>A village brought up to <see cref="Now"/>, with everything still under way.</summary>
/// <param name="Movements">Its own armies, and attacks on the way to it.</param>
/// <param name="Others">The villages at the other end of those movements.</param>
public sealed record VillageState(
    Village Village,
    IReadOnlyList<ConstructionOrder> Queue,
    IReadOnlyList<TrainingOrder> Training,
    IReadOnlyList<ResearchOrder> Research,
    IReadOnlyList<ArmyMovement> Movements,
    IReadOnlyDictionary<Guid, Village> Others,
    double Speed,
    DateTimeOffset Now);

/// <summary>
/// The commands return null on success, otherwise an error code. "NotFound" also covers foreign villages.
/// </summary>
public interface IVillageService
{
    Task<IReadOnlyList<VillageState>> OwnedByAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>The newest reports the player is entitled to see.</summary>
    Task<IReadOnlyList<BattleReport>> ReportsAsync(Guid userId, CancellationToken cancellationToken);

    Task<string?> BuildAsync(Guid userId, Guid villageId, int buildingId, CancellationToken cancellationToken);

    Task<string?> CancelAsync(Guid userId, Guid villageId, long orderId, CancellationToken cancellationToken);

    Task<string?> TrainAsync(Guid userId, Guid villageId, int unitId, int count, CancellationToken cancellationToken);

    Task<string?> CancelTrainingAsync(Guid userId, Guid villageId, long orderId, CancellationToken cancellationToken);

    Task<string?> ResearchAsync(Guid userId, Guid villageId, int unitId, CancellationToken cancellationToken);

    Task<string?> CancelResearchAsync(Guid userId, Guid villageId, long orderId, CancellationToken cancellationToken);

    Task<string?> AttackAsync(
        Guid userId, Guid villageId, int x, int y, int[] units, CancellationToken cancellationToken);

    Task<string?> RecallAsync(Guid userId, Guid villageId, long movementId, CancellationToken cancellationToken);
}
