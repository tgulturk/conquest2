using Conquest.Domain.Villages;
namespace Conquest.Application;

public interface IAdminService
{
    /// <summary>
    /// Players, a page at a time, by name unless another order is asked for. The search matches part of the name or the
    /// e-mail address. Who is online is known only to the caller, so it passes the ones that are.
    /// </summary>
    Task<AdminPlayerPage> PlayersAsync(
        string? search,
        int page,
        AdminPlayerSort sort,
        bool descending,
        IReadOnlyCollection<Guid> online,
        CancellationToken cancellationToken);

    /// <summary>Shuts the player out and ends their sessions. Their villages stay as they are.</summary>
    Task<AccountResult> BanAsync(Guid userId, string? reason);

    Task<AccountResult> UnbanAsync(Guid userId);

    /// <summary>Ends every session of the player, who has to sign in again. Nothing else changes.</summary>
    Task<AccountResult> SignOutAsync(Guid userId);

    /// <summary>Null when there is no such player.</summary>
    Task<AdminPlayerDetail?> PlayerAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Null when there is no such village.</summary>
    Task<AdminVillage?> VillageAsync(Guid villageId, CancellationToken cancellationToken);

    /// <summary>
    /// Everything on the road, the soonest to arrive first. The player filter matches part of the name of
    /// whoever holds the village at either end.
    /// </summary>
    Task<AdminMovementPage> MovementsAsync(
        AdminMovementKind? kind, string? player, int page, CancellationToken cancellationToken);

    /// <summary>
    /// Every battle and trade report, the newest first. Attack is a battle report of an attacker, Support the
    /// copy a village that stood in the defence reads. The player filter matches part of the name of either side.
    /// </summary>
    Task<AdminReportPage> ReportsAsync(
        AdminReportKind? kind, string? player, int page, CancellationToken cancellationToken);

    /// <summary>
    /// Makes an army or merchants due now; the event processor does the rest. Only the leg under way
    /// ends: the way back is another event. Fails with NotFound or TryAgain.
    /// </summary>
    Task<(string? Error, AdminArrival? Old)> ArriveNowAsync(long movementId, CancellationToken cancellationToken);

    /// <summary>What players sent in through the bug button, the newest first.</summary>
    Task<AdminFeedbackPage> FeedbackAsync(int page, CancellationToken cancellationToken);

    Task<AdminBotSettings> BotSettingsAsync();

    /// <summary>Takes hold at once on this server and within seconds on any other.</summary>
    Task SetBotSettingsAsync(AdminBotSettings settings, CancellationToken cancellationToken);

    Task<AdminWorld> WorldAsync(CancellationToken cancellationToken);

    /// <summary>Takes hold at once on this server and within seconds on any other. Fails with InvalidExchange.</summary>
    Task<string?> SetExchangeAsync(ExchangeSettings settings, CancellationToken cancellationToken);

    /// <summary>
    /// What the villages produced and recovered until now is counted at the old speed. What is already
    /// queued or on the road keeps its times. Fails with InvalidSpeed or TryAgain.
    /// </summary>
    Task<(string? Error, AdminWorld? Old)> SetSpeedAsync(double speed, CancellationToken cancellationToken);
}

public sealed record AdminWorld(double Speed, ExchangeSettings Exchange);

public sealed record AdminFeedbackPage(int Total, int PageSize, IReadOnlyList<AdminFeedback> Items);

/// <summary>A bug report or a suggestion. The player is null once that account is deleted.</summary>
public sealed record AdminFeedback(
    long Id, Guid? PlayerId, string? Player, string Kind, string Body, DateTimeOffset At);

public sealed record AdminArrival(Guid VillageId, Guid TargetVillageId, DateTimeOffset DueAt);

public sealed record AdminResources(double Wood, double Clay, double Iron);

/// <summary>A village named in a list. A null owner is a bandit village.</summary>
public sealed record AdminVillageRef(Guid Id, string Name, int X, int Y, Guid? OwnerId, string? Owner);

public sealed record AdminPlayerDetail(AdminPlayer Player, IReadOnlyList<AdminVillageSummary> Villages);

/// <param name="Units">The village's own troops wherever they are: at home, on the road and abroad.</param>
public sealed record AdminVillageSummary(
    Guid Id, string Name, int X, int Y, int Points, AdminResources Resources, int[] Units);

/// <summary>Unit counts are by unit, unit 1 first.</summary>
/// <param name="Home">Its own troops standing in it.</param>
/// <param name="InTraining">Ordered and not ready yet.</param>
/// <param name="Marching">Its own troops on the road, in either direction.</param>
/// <param name="Abroad">Its own troops standing in other villages.</param>
/// <param name="Hosting">Other villages' troops standing in it.</param>
/// <param name="Incoming">Other villages' attacks and support on the road to it.</param>
public sealed record AdminVillage(
    AdminVillageRef Village,
    int Loyalty,
    int Points,
    AdminResources Resources,
    AdminResources HourlyProduction,
    int Capacity,
    long Population,
    int PopulationCapacity,
    IReadOnlyList<AdminBuilding> Buildings,
    int[] Home,
    int[] InTraining,
    int[] Marching,
    IReadOnlyList<AdminStationed> Abroad,
    IReadOnlyList<AdminStationed> Hosting,
    IReadOnlyList<AdminIncoming> Incoming,
    IReadOnlyList<AdminConstruction> Construction,
    IReadOnlyList<AdminTraining> Training,
    IReadOnlyList<AdminResearch> Research);

public sealed record AdminBuilding(int Id, int Level);

/// <param name="Village">The host of troops abroad, or the home of troops hosted.</param>
public sealed record AdminStationed(long Id, AdminVillageRef Village, int[] Units);

/// <param name="Village">Where the army set out from.</param>
public sealed record AdminIncoming(
    long Id, string Kind, AdminVillageRef Village, int[] Units, DateTimeOffset ArrivesAt);

public sealed record AdminConstruction(long Id, int BuildingId, int Level, DateTimeOffset DueAt);

public sealed record AdminTraining(
    long Id, int UnitId, int Remaining, DateTimeOffset NextAt, DateTimeOffset EndsAt);

public sealed record AdminResearch(long Id, int UnitId, DateTimeOffset DueAt);

public enum AdminMovementKind
{
    Attack,
    Support,
    Return,
    Trade,
}

public enum AdminReportKind
{
    Attack,
    Support,
    Trade,
}

public sealed record AdminReportPage(int Total, int PageSize, IReadOnlyList<AdminReport> Reports);

/// <summary>
/// One report as it was kept. From is the attacker or sender, To the defender or receiver; a player is null for
/// a bandit village or a deleted account. Units and losses are null for a trade; Won and Conquered only apply
/// to a battle. Resources is what was plundered or sent.
/// </summary>
public sealed record AdminReport(
    long Id,
    string Kind,
    DateTimeOffset At,
    string FromVillage,
    int FromX,
    int FromY,
    string? FromPlayer,
    string ToVillage,
    int ToX,
    int ToY,
    string? ToPlayer,
    bool? AttackerWon,
    bool Conquered,
    int[]? AttackerUnits,
    int[]? AttackerLosses,
    int[]? DefenderUnits,
    int[]? DefenderLosses,
    AdminResources Resources,
    int Luck,
    int? LoyaltyBefore,
    int? LoyaltyAfter,
    int? WallBefore,
    int? WallAfter,
    int? TargetBuildingId,
    int? TargetBefore,
    int? TargetAfter,
    AdminResources? Seen,
    int[]? SeenBuildings,
    int[]? SeenOutsideUnits);

public sealed record AdminMovementPage(int Total, int PageSize, IReadOnlyList<AdminMovement> Movements);

/// <summary>
/// An army or merchants of <paramref name="Home"/> on the road to <paramref name="Target"/>, or back from it
/// if <paramref name="Returning"/>. Units is null for merchants; Resources is what is carried.
/// </summary>
public sealed record AdminMovement(
    long Id,
    string Kind,
    bool Returning,
    AdminVillageRef Home,
    AdminVillageRef Target,
    int[]? Units,
    AdminResources Resources,
    DateTimeOffset SentAt,
    DateTimeOffset ArrivesAt);

/// <summary>What the player list can be ordered by.</summary>
public enum AdminPlayerSort
{
    Name,
    Email,
    Registered,
    Villages,
    LastLogin,
    Online,
    Banned,
}

public sealed record AdminPlayerPage(int Total, int PageSize, IReadOnlyList<AdminPlayer> Players);

public sealed record AdminPlayer(
    Guid Id,
    string UserName,
    string Email,
    bool EmailConfirmed,
    DateTimeOffset CreatedAt,
    int Villages,
    bool Banned,
    string? BanReason,
    IReadOnlyList<LoginEntry> Logins,
    bool Online);
