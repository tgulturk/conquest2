namespace Conquest.Application;

public interface IEventProcessor
{
    /// <summary>Applies every event that has fallen due, oldest first.</summary>
    Task ProcessDueAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Applies every event due by <paramref name="until"/>. A command passes the time it will itself run at:
    /// reading the clock again afterwards would let it act after an event that has not been applied.
    /// </summary>
    Task ProcessDueAsync(DateTimeOffset until, CancellationToken cancellationToken);
}

public interface IVillageNotifier
{
    /// <summary>Tells the owner's open clients that a village changed.</summary>
    Task VillageChangedAsync(Guid ownerId, Guid villageId, CancellationToken cancellationToken);

    /// <summary>Tells the player's open clients that a message arrived.</summary>
    Task MessageReceivedAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Tells these players' open clients that their clan changed or has a new chat line.</summary>
    Task ClanChangedAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
}
