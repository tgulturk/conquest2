using Conquest.Domain.Combat;
using Conquest.Domain.Villages;

namespace Conquest.Application;

/// <summary>A village brought up to <see cref="Now"/>, with everything still under way.</summary>
/// <param name="Movements">Its own armies, and attacks on the way to it.</param>
/// <param name="Abroad">Its own troops standing in other villages.</param>
/// <param name="Hosting">Other villages' troops standing in it.</param>
/// <param name="Trades">Its own merchants, and those on the way to it.</param>
/// <param name="Others">The villages at the other end of those movements and trades.</param>
public sealed record VillageState(
    Village Village,
    IReadOnlyList<ConstructionOrder> Queue,
    IReadOnlyList<TrainingOrder> Training,
    IReadOnlyList<ResearchOrder> Research,
    IReadOnlyList<ArmyMovement> Movements,
    IReadOnlyList<Stationed> Abroad,
    IReadOnlyList<Stationed> Hosting,
    IReadOnlyList<MerchantTrip> Trades,
    IReadOnlyList<TradeOffer> Offers,
    IReadOnlyDictionary<Guid, Village> Others,
    double Speed,
    DateTimeOffset Now,
    ExchangeSettings Exchange);

/// <summary>A village as everyone sees it on the map. A null owner is a bandit village, except for the obelisk, whose <c>Owner</c> is its holder (null while the bandits hold it) and whose clan is the holder's. <c>Relation</c> is the owner's to the viewer: Own, Clan, Ally, Enemy, Neutral or Bandit. The owner's points and villages are all they have in the world.</summary>
public sealed record MapVillage(
    Guid Id, string Name, int X, int Y, string? Owner, bool Own, int Points, int OwnerPoints, int OwnerVillages,
    Guid? ClanId = null, string? ClanName = null, string? ClanTag = null, string Relation = "Neutral",
    bool Obelisk = false);

public sealed record MapState(int Size, IReadOnlyList<MapVillage> Villages);

/// <summary>One player's troops standing in the obelisk, all villages together.</summary>
public sealed record ObeliskSupporter(string Player, int[] Units);

/// <summary>
/// The obelisk as the viewer may know it. The garrison is for the holder and the clan of the holder only: anyone else,
/// attackers above all, gets null. <c>Holder</c> is null while the bandits hold it.
/// </summary>
public sealed record ObeliskInfo(
    string? Holder, string? ClanName, string? ClanTag, int BonusPercent, DateTimeOffset? ProtectedUntil,
    bool GarrisonVisible, IReadOnlyList<ObeliskSupporter>? Supporters);

/// <summary>
/// The commands return null on success, otherwise an error code. "NotFound" also covers foreign villages.
/// </summary>
public interface IVillageService
{
    Task<IReadOnlyList<VillageState>> OwnedByAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Any village, whoever holds it, as its owner sees it. For the admin panel; checks no ownership.</summary>
    Task<VillageState?> StateOfAsync(Guid villageId, CancellationToken cancellationToken);

    // What the admin panel does to a village, whoever holds it. Null on success, otherwise an error code.

    Task<(string? Error, AdminResources? Old)> SetResourcesAsync(
        Guid villageId, AdminResources resources, CancellationToken cancellationToken);

    /// <summary>Sets the village's own troops standing in it. Those elsewhere or in training stay as they are.</summary>
    Task<(string? Error, int[]? Old)> SetUnitsAsync(
        Guid villageId, int[] units, CancellationToken cancellationToken);

    /// <summary>
    /// Sets the levels of the buildings given; the rest stay. Queued orders are left as they are. Fails with
    /// InvalidBuilding or InvalidLevel.
    /// </summary>
    Task<(string? Error, IReadOnlyList<AdminBuilding>? Old)> SetBuildingsAsync(
        Guid villageId, IReadOnlyList<AdminBuilding> levels, CancellationToken cancellationToken);

    /// <summary>Due now, together with the orders ahead of it. Old is when it would have been done.</summary>
    Task<(string? Error, AdminConstruction? Old)> FinishConstructionAsync(
        Guid villageId, long orderId, CancellationToken cancellationToken);

    /// <summary>The whole batch joins the village at once.</summary>
    Task<(string? Error, AdminTraining? Old)> FinishTrainingAsync(
        Guid villageId, long orderId, CancellationToken cancellationToken);

    Task<(string? Error, AdminResearch? Old)> FinishResearchAsync(
        Guid villageId, long orderId, CancellationToken cancellationToken);

    /// <summary>The newest reports the player is entitled to see.</summary>
    Task<IReadOnlyList<BattleReport>> ReportsAsync(Guid userId, CancellationToken cancellationToken);

    Task<string?> BuildAsync(Guid userId, Guid villageId, int buildingId, CancellationToken cancellationToken);

    Task<string?> CancelAsync(Guid userId, Guid villageId, long orderId, CancellationToken cancellationToken);

    Task<string?> TrainAsync(Guid userId, Guid villageId, int unitId, int count, CancellationToken cancellationToken);

    Task<string?> CancelTrainingAsync(Guid userId, Guid villageId, long orderId, CancellationToken cancellationToken);

    Task<string?> ResearchAsync(Guid userId, Guid villageId, int unitId, CancellationToken cancellationToken);

    Task<string?> CancelResearchAsync(Guid userId, Guid villageId, long orderId, CancellationToken cancellationToken);

    /// <param name="targetBuildingId">The building catapults aim at; needed when any are sent.</param>
    Task<string?> AttackAsync(
        Guid userId, Guid villageId, int x, int y, int[] units, int? targetBuildingId,
        CancellationToken cancellationToken);

    /// <summary>Sends the village's settler to found a village on the empty clearing at (x, y).</summary>
    Task<string?> FoundAsync(Guid userId, Guid villageId, int x, int y, CancellationToken cancellationToken);

    Task<string?> RecallAsync(Guid userId, Guid villageId, long movementId, CancellationToken cancellationToken);

    /// <summary>Sends troops to stand in the village at (x, y), whoever holds it.</summary>
    Task<string?> SupportAsync(
        Guid userId, Guid villageId, int x, int y, int[] units, CancellationToken cancellationToken);

    /// <summary>The home village calls its troops back from the village where they stand.</summary>
    Task<string?> CallBackAsync(Guid userId, Guid villageId, long stationedId, CancellationToken cancellationToken);

    /// <summary>The host village sends other villages' troops away.</summary>
    Task<string?> SendAwayAsync(Guid userId, Guid villageId, long stationedId, CancellationToken cancellationToken);

    Task<string?> SendAsync(
        Guid userId, Guid villageId, int x, int y, int wood, int clay, int iron, CancellationToken cancellationToken);

    /// <summary>Pays one resource to the trade ministry for another, at the rate the admin set.</summary>
    Task<string?> ExchangeAsync(
        Guid userId, Guid villageId, ResourceKind give, ResourceKind want, int wantAmount,
        CancellationToken cancellationToken);

    Task<string?> RecallTradeAsync(Guid userId, Guid villageId, long tripId, CancellationToken cancellationToken);

    /// <summary>The offers open in the village's world, or null if the village is not the player's.</summary>
    Task<IReadOnlyList<OpenOffer>?> OffersAsync(Guid userId, Guid villageId, CancellationToken cancellationToken);

    Task<string?> OfferAsync(
        Guid userId, Guid villageId, ResourceKind give, int giveAmount, ResourceKind want, int wantAmount,
        CancellationToken cancellationToken);
    Task<string?> WithdrawOfferAsync(Guid userId, Guid villageId, long offerId, CancellationToken cancellationToken);
    Task<string?> AcceptOfferAsync(Guid userId, Guid villageId, long offerId, CancellationToken cancellationToken);

    /// <summary>The newest goods the player has sent or received.</summary>
    Task<IReadOnlyList<TradeReport>> TradeReportsAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Marks the player's copies of the reports as read, or deletes them.</summary>
    Task MarkReportsAsync(Guid userId, long[] ids, bool delete, CancellationToken cancellationToken);

    Task MarkTradeReportsAsync(Guid userId, long[] ids, bool delete, CancellationToken cancellationToken);

    /// <summary>Every village of the world the player plays in.</summary>
    Task<MapState> MapAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>The obelisk of the viewer's world, or null if the world has none.</summary>
    Task<ObeliskInfo?> ObeliskAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>A trade offer as one of the player's villages sees it.</summary>
/// <param name="Own">Made by the player, from this village or another of theirs.</param>
/// <param name="TravelSeconds">How long merchants take between the two villages.</param>
public sealed record OpenOffer(
    TradeOffer Offer, Village Village, string Player, bool Own, int TravelSeconds);
