namespace Conquest.Application;

public interface IEventProcessor
{
    /// <summary>Applies every event that has fallen due, oldest first.</summary>
    Task ProcessDueAsync(CancellationToken cancellationToken);
}

public interface IVillageNotifier
{
    /// <summary>Tells the owner's open clients that a village changed.</summary>
    Task VillageChangedAsync(Guid ownerId, Guid villageId, CancellationToken cancellationToken);
}
