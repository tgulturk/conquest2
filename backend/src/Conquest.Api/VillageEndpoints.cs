using System.Security.Claims;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Combat;
using Conquest.Domain.Villages;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Conquest.Api;

public sealed record ResourcesResponse(double Wood, double Clay, double Iron);
public sealed record RequirementResponse(int BuildingId, int Level);

/// <summary>Null when the building is at its top level.</summary>
/// <summary>
/// <paramref name="AffordableAt"/> is when production will have paid for it, at today's rates; if it never
/// will, <paramref name="Blocker"/> says why.
/// </summary>
public sealed record UpgradeResponse(
    int Level, ResourcesResponse Cost, int Seconds, DateTimeOffset? AffordableAt, string? Blocker);

/// <summary>What the building gives at its level and at the one after, where that is a single number.</summary>
public sealed record EffectResponse(double Current, double? Next);

public sealed record BuildingResponse(
    int Id, int Level, UpgradeResponse? Next, IReadOnlyList<RequirementResponse> Missing, EffectResponse? Effect);

public sealed record ConstructionResponse(long Id, int BuildingId, int Level, double SecondsLeft, bool Cancellable);

/// <summary>Still to be done in the smithy before the unit can be trained.</summary>
public sealed record ResearchResponse(
    ResourcesResponse Cost, int Seconds, IReadOnlyList<RequirementResponse> Missing);

public sealed record ResearchOrderResponse(long Id, int UnitId, double SecondsLeft);

/// <summary>Cost, population, training and march time are all per single unit.</summary>
public sealed record UnitResponse(
    int Id,
    int Home,
    ResourcesResponse Cost,
    int Population,
    int TrainSeconds,
    double SecondsPerField,
    int Attack,
    int InfantryDefense,
    int CavalryDefense,
    int Carry,
    IReadOnlyList<RequirementResponse> Missing,
    ResearchResponse? Research);

public sealed record TrainingResponse(
    long Id, int UnitId, int BuildingId, int Remaining, double NextSecondsLeft, double SecondsLeft);

public enum MovementKind
{
    Outgoing,
    Returning,
    Incoming,
}

/// <summary>The army and loot of an incoming attack are not told.</summary>
public sealed record MovementResponse(
    long Id,
    string Kind,
    string VillageName,
    int X,
    int Y,
    int[]? Units,
    ResourcesResponse? Loot,
    double SecondsLeft,
    double RecallSecondsLeft,
    bool Support,
    bool Founding = false);

/// <summary>
/// Troops standing in a village. For one of this village's own armies abroad it names the host; for another
/// village's army here it names the home village. The units are those standing.
/// </summary>
public sealed record StationedResponse(long Id, string VillageName, int X, int Y, int[] Units);

/// <summary>Incoming goods are told, as the legacy game did.</summary>
public sealed record TradeResponse(
    long Id,
    string Kind,
    string VillageName,
    int X,
    int Y,
    ResourcesResponse Cargo,
    int Merchants,
    double SecondsLeft,
    double RecallSecondsLeft,
    bool Exchange = false);

/// <summary>
/// An open trade offer. Resources are named Wood, Clay or Iron. <paramref name="Here"/> marks the offers made
/// from the village asking, which are the ones it can withdraw.
/// </summary>
public sealed record TradeOfferResponse(
    long Id,
    bool Own,
    bool Here,
    string Player,
    string VillageName,
    int X,
    int Y,
    string Give,
    int GiveAmount,
    string Want,
    int WantAmount,
    int TravelSeconds);

/// <summary>
/// What the trade ministry asks: <paramref name="Rate"/> given for one asked for, <paramref name="Seconds"/> each way.
/// </summary>
public sealed record ExchangeResponse(bool Enabled, double Rate, int Minimum, double Seconds);

public sealed record MerchantsResponse(
    int Free, int Total, int Capacity, double SecondsPerField, ExchangeResponse? Exchange = null);

public sealed record VillageResponse(
    Guid Id,
    string Name,
    int X,
    int Y,
    int Loyalty,
    int Points,
    ResourcesResponse Resources,
    ResourcesResponse PerHour,
    int Capacity,
    int QueueSize,
    IReadOnlyList<ConstructionResponse> Queue,
    IReadOnlyList<BuildingResponse> Buildings,
    long Population,
    int PopulationCapacity,
    IReadOnlyList<UnitResponse> Units,
    IReadOnlyList<TrainingResponse> Training,
    IReadOnlyList<MovementResponse> Movements,
    IReadOnlyList<StationedResponse> Abroad,
    IReadOnlyList<StationedResponse> Hosting,
    ResearchOrderResponse? Research,
    MerchantsResponse Merchants,
    IReadOnlyList<TradeResponse> Trades,
    ResourcesResponse? Stock = null,
    bool Capital = false,
    bool Founded = false,
    int ProductionBonus = 0);

/// <summary><paramref name="Clan"/> is the tag of the owner's clan now, which a report does not keep.</summary>
public sealed record ReportVillageResponse(string Name, int X, int Y, string? Clan = null);

/// <summary>Units are counted unit 1 first, building levels building 1 first. Null means not learnt.</summary>
public sealed record ReportResponse(
    long Id,
    DateTimeOffset At,
    bool Attacking,
    bool AttackerWon,
    int Luck,
    ReportVillageResponse Attacker,
    ReportVillageResponse Defender,
    int[] AttackerUnits,
    int[] AttackerLosses,
    int[]? DefenderUnits,
    int[]? DefenderLosses,
    ResourcesResponse Loot,
    ResourcesResponse? SeenResources,
    int[]? SeenBuildings,
    int[]? SeenOutsideUnits,
    int? LoyaltyBefore,
    int? LoyaltyAfter,
    bool Conquered,
    bool Read,
    int? WallBefore,
    int? WallAfter,
    int? TargetBuildingId,
    int? TargetBefore,
    int? TargetAfter,
    int AttackerBonus = 0,
    int DefenderBonus = 0);

public sealed record TradeReportResponse(
    long Id,
    DateTimeOffset At,
    bool Sent,
    ReportVillageResponse Sender,
    ReportVillageResponse Receiver,
    ResourcesResponse Goods,
    bool Read);

public sealed record BuildRequest(int BuildingId);
public sealed record TrainRequest(int UnitId, int Count);
public sealed record ResearchRequest(int UnitId);
/// <param name="TargetBuildingId">What the catapults aim at; needed when any go, ignored otherwise.</param>
public sealed record AttackRequest(int X, int Y, int[] Units, int? TargetBuildingId = null);
public sealed record SupportRequest(int X, int Y, int[] Units);
/// <summary>The clearing the settler is sent to.</summary>
public sealed record FoundRequest(int X, int Y);
public sealed record TradeRequest(int X, int Y, int Wood, int Clay, int Iron);
public sealed record SwapRequest(string Give, string Want, int WantAmount);
public sealed record TradeOfferRequest(string Give, int GiveAmount, string Want, int WantAmount);

/// <summary>The catapult target and its level come together or not at all.</summary>
public sealed record SimulationRequest(
    int[] Attacker, int[] Defender, int WallLevel, int Luck, int? TargetBuildingId = null, int? TargetLevel = null);
public sealed record SimulationResponse(
    bool AttackerWon, int[] AttackerLosses, int[] DefenderLosses, int LootCapacity, int WallAfter, int? TargetAfter);

public static class VillageEndpoints
{
    public static IEndpointRouteBuilder MapVillages(this IEndpointRouteBuilder app)
    {
        var villages = app.MapGroup("/api/villages").RequireAuthorization().AddEndpointFilter<DecoyFilter>();

        villages.MapGet("", async (ClaimsPrincipal user, IVillageService service, DecoyBait bait, CancellationToken ct) =>
        {
            var states = await service.OwnedByAsync(UserId(user), ct);
            return TypedResults.Ok(bait.Apply(UserId(user), states.Select(ToResponse).ToList()));
        });

        villages.MapPost("/{villageId:guid}/constructions", async (
            Guid villageId, BuildRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.BuildAsync(UserId(user), villageId, request.BuildingId, ct)))
            .AddEndpointFilter<ChallengeFilter>();

        villages.MapDelete("/{villageId:guid}/constructions/{orderId:long}", async (
            Guid villageId, long orderId, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.CancelAsync(UserId(user), villageId, orderId, ct)));

        villages.MapPost("/{villageId:guid}/trainings", async (
            Guid villageId, TrainRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.TrainAsync(UserId(user), villageId, request.UnitId, request.Count, ct)))
            .AddEndpointFilter<ChallengeFilter>();

        villages.MapDelete("/{villageId:guid}/trainings/{orderId:long}", async (
            Guid villageId, long orderId, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.CancelTrainingAsync(UserId(user), villageId, orderId, ct)));

        villages.MapPost("/{villageId:guid}/researches", async (
            Guid villageId, ResearchRequest request, ClaimsPrincipal user, IVillageService service,
            CancellationToken ct) =>
            ToResult(await service.ResearchAsync(UserId(user), villageId, request.UnitId, ct)))
            .AddEndpointFilter<ChallengeFilter>();

        villages.MapDelete("/{villageId:guid}/researches/{orderId:long}", async (
            Guid villageId, long orderId, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.CancelResearchAsync(UserId(user), villageId, orderId, ct)));

        villages.MapPost("/{villageId:guid}/attacks", async (
            Guid villageId, AttackRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.AttackAsync(
                UserId(user), villageId, request.X, request.Y, request.Units ?? [], request.TargetBuildingId, ct)))
            .AddEndpointFilter<ChallengeFilter>();

        villages.MapDelete("/{villageId:guid}/attacks/{movementId:long}", async (
            Guid villageId, long movementId, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.RecallAsync(UserId(user), villageId, movementId, ct)));

        villages.MapPost("/{villageId:guid}/supports", async (
            Guid villageId, SupportRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.SupportAsync(UserId(user), villageId, request.X, request.Y, request.Units ?? [], ct)))
            .AddEndpointFilter<ChallengeFilter>();

        // The settler sets out for an empty clearing. It can be called back like an attack: DELETE on /attacks.
        villages.MapPost("/{villageId:guid}/foundings", async (
            Guid villageId, FoundRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.FoundAsync(UserId(user), villageId, request.X, request.Y, ct)))
            .AddEndpointFilter<ChallengeFilter>();

        // The home village calls its troops back.
        villages.MapDelete("/{villageId:guid}/stationed/{stationedId:long}", async (
            Guid villageId, long stationedId, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.CallBackAsync(UserId(user), villageId, stationedId, ct)));

        // The host village sends the troops of another village away.
        villages.MapPost("/{villageId:guid}/guests/{stationedId:long}/dismissals", async (
            Guid villageId, long stationedId, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.SendAwayAsync(UserId(user), villageId, stationedId, ct)));

        villages.MapPost("/{villageId:guid}/trades", async (
            Guid villageId, TradeRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.SendAsync(
                UserId(user), villageId, request.X, request.Y, request.Wood, request.Clay, request.Iron, ct)))
            .AddEndpointFilter<ChallengeFilter>();

        villages.MapPost("/{villageId:guid}/exchange", async (
            Guid villageId, SwapRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(Enum.TryParse<ResourceKind>(request.Give, out var give)
                && Enum.TryParse<ResourceKind>(request.Want, out var want)
                ? await service.ExchangeAsync(UserId(user), villageId, give, want, request.WantAmount, ct)
                : nameof(TradeError.InvalidAmount)))
            .AddEndpointFilter<ChallengeFilter>();

        villages.MapDelete("/{villageId:guid}/trades/{tripId:long}", async (
            Guid villageId, long tripId, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.RecallTradeAsync(UserId(user), villageId, tripId, ct)));

        villages.MapGet("/{villageId:guid}/trade-offers", async Task<Results<Ok<List<TradeOfferResponse>>, NotFound<ErrorResponse>>> (
            Guid villageId, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            await service.OffersAsync(UserId(user), villageId, ct) is { } offers
                ? TypedResults.Ok(offers.Select(open => new TradeOfferResponse(
                    open.Offer.Id,
                    open.Own,
                    open.Village.Id == villageId,
                    open.Player,
                    open.Village.Name,
                    open.Village.X,
                    open.Village.Y,
                    open.Offer.Give.ToString(),
                    open.Offer.GiveAmount,
                    open.Offer.Want.ToString(),
                    open.Offer.WantAmount,
                    open.TravelSeconds)).ToList())
                : TypedResults.NotFound(new ErrorResponse(["NotFound"])));

        villages.MapPost("/{villageId:guid}/trade-offers", async (
            Guid villageId, TradeOfferRequest request, ClaimsPrincipal user, IVillageService service,
            CancellationToken ct) =>
            ToResult(Resource(request.Give) is { } give && Resource(request.Want) is { } want
                ? await service.OfferAsync(UserId(user), villageId, give, request.GiveAmount, want, request.WantAmount, ct)
                : nameof(TradeError.InvalidAmount)))
            .AddEndpointFilter<ChallengeFilter>();

        villages.MapDelete("/{villageId:guid}/trade-offers/{offerId:long}", async (
            Guid villageId, long offerId, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.WithdrawOfferAsync(UserId(user), villageId, offerId, ct)));

        villages.MapPost("/{villageId:guid}/trade-offers/{offerId:long}/acceptances", async (
            Guid villageId, long offerId, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            ToResult(await service.AcceptOfferAsync(UserId(user), villageId, offerId, ct)))
            .AddEndpointFilter<ChallengeFilter>();

        // Reads nothing of any village: the player types both sides in.
        app.MapPost("/api/simulations", Results<Ok<SimulationResponse>, BadRequest<ErrorResponse>> (
            SimulationRequest request) =>
        {
            if (!IsSimulatable(request))
            {
                return TypedResults.BadRequest(new ErrorResponse(["InvalidSimulation"]));
            }
            var result = Simulation.Run(
                request.Attacker, request.Defender, request.WallLevel, request.Luck,
                request.TargetBuildingId, request.TargetLevel);
            return TypedResults.Ok(new SimulationResponse(
                result.AttackerWon, result.AttackerLosses, result.DefenderLosses,
                result.LootCapacity, result.WallAfter, result.TargetAfter));
        }).RequireAuthorization();

        app.MapGet("/api/map", async (ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            TypedResults.Ok(await service.MapAsync(UserId(user), ct))).RequireAuthorization();

        app.MapGet("/api/obelisk", async Task<Results<Ok<ObeliskInfo>, NotFound>> (ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
            await service.ObeliskAsync(UserId(user), ct) is { } info
                ? TypedResults.Ok(info) : TypedResults.NotFound())
            .RequireAuthorization();

        app.MapGet("/api/trade-reports", async (ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
        {
            var id = UserId(user);
            var reports = await service.TradeReportsAsync(id, ct);
            return TypedResults.Ok(reports.Select(report => new TradeReportResponse(
                report.Id,
                report.At,
                report.SenderId == id,
                new ReportVillageResponse(report.SenderVillage, report.SenderX, report.SenderY),
                new ReportVillageResponse(report.ReceiverVillage, report.ReceiverX, report.ReceiverY),
                new ResourcesResponse(report.Wood, report.Clay, report.Iron),
                report.SenderId == id ? report.SenderRead : report.ReceiverRead)).ToList());
        }).RequireAuthorization();

        app.MapGet("/api/reports", async (
            ClaimsPrincipal user, IVillageService service, IClanService clans, CancellationToken ct) =>
        {
            var id = UserId(user);
            var reports = await service.ReportsAsync(id, ct);
            var tags = await clans.TagsAsync(
                reports.SelectMany(r => new[] { r.AttackerId, r.DefenderId }).OfType<Guid>(), ct);
            return TypedResults.Ok(reports.Select(report => ToResponse(report, id, tags)).ToList());
        }).RequireAuthorization();

        app.MapPost("/api/reports/read", async (
            IdsRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
        {
            await service.MarkReportsAsync(UserId(user), request.Ids ?? [], delete: false, ct);
            return TypedResults.NoContent();
        }).RequireAuthorization();

        app.MapPost("/api/reports/delete", async (
            IdsRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
        {
            await service.MarkReportsAsync(UserId(user), request.Ids ?? [], delete: true, ct);
            return TypedResults.NoContent();
        }).RequireAuthorization();

        app.MapPost("/api/trade-reports/read", async (
            IdsRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
        {
            await service.MarkTradeReportsAsync(UserId(user), request.Ids ?? [], delete: false, ct);
            return TypedResults.NoContent();
        }).RequireAuthorization();

        app.MapPost("/api/trade-reports/delete", async (
            IdsRequest request, ClaimsPrincipal user, IVillageService service, CancellationToken ct) =>
        {
            await service.MarkTradeReportsAsync(UserId(user), request.Ids ?? [], delete: true, ct);
            return TypedResults.NoContent();
        }).RequireAuthorization();

        return app;
    }

    /// <summary>Null for anything but the three names; Enum.TryParse alone would take numbers too.</summary>
    private static ResourceKind? Resource(string? name) =>
        Enum.GetValues<ResourceKind>().Cast<ResourceKind?>().SingleOrDefault(kind => kind.ToString() == name);

    private static bool IsSimulatable(SimulationRequest request)
    {
        static bool IsArmy(int[]? units) =>
            units?.Length == UnitIds.Count && units.All(count => count is >= 0 and <= Simulation.MaxUnits);

        var target = (request.TargetBuildingId, request.TargetLevel) switch
        {
            (null, null) => true,
            ({ } id, { } level) => id is >= 1 and <= 15 && Village.CanBeShot(id)
                && level >= 0 && level <= GameRules.MaxLevel(id),
            _ => false,
        };
        return target
            && IsArmy(request.Attacker)
            && IsArmy(request.Defender)
            && request.WallLevel >= 0 && request.WallLevel <= GameRules.MaxLevel(BuildingIds.Wall)
            && request.Luck is >= -Battle.MaxLuck and <= Battle.MaxLuck;
    }

    internal static Guid UserId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static Results<NoContent, NotFound<ErrorResponse>, Conflict<ErrorResponse>, BadRequest<ErrorResponse>>
        ToResult(string? error) =>
        error switch
        {
            null => TypedResults.NoContent(),
            "NotFound" => TypedResults.NotFound(new ErrorResponse([error])),
            "TryAgain" => TypedResults.Conflict(new ErrorResponse([error])),
            _ => TypedResults.BadRequest(new ErrorResponse([error])),
        };

    private static VillageResponse ToResponse(VillageState state)
    {
        var village = state.Village;
        var queue = state.Queue;
        var speed = state.Speed;
        var exchange = state.Exchange;

        return new VillageResponse(
            village.Id,
            village.Name,
            village.X,
            village.Y,
            village.LoyaltyAt(state.Now, speed),
            village.Points,
            new ResourcesResponse(village.Wood, village.Clay, village.Iron),
            ToResponse(village.HourlyProduction(speed)),
            village.Capacity,
            Village.MaxQueueLength,
            queue.Select(order => new ConstructionResponse(
                order.Id,
                order.BuildingId,
                order.TargetLevel,
                SecondsUntil(order.DueAt, state.Now),
                !queue.Any(other => other.BuildingId == order.BuildingId && other.TargetLevel > order.TargetLevel)))
                .ToList(),
            village.Buildings.Select(building => new BuildingResponse(
                building.BuildingId,
                building.Level,
                village.NextUpgrade(building.BuildingId, queue, speed) is { } next
                    ? ToResponse(next, village, state)
                    : null,
                ToResponse(village.MissingRequirements(building.BuildingId)),
                Effect(building, speed)))
                .ToList(),
            Village.PopulationUsed(village.Owned(state.Movements, state.Training, state.Abroad)),
            village.PopulationCapacity,
            GameRules.Units.Select(unit => new UnitResponse(
                unit.Id,
                village.Units[unit.Id - 1],
                ToResponse(unit.Cost),
                unit.Population,
                village.TrainingSeconds(unit.Id, speed),
                unit.Speed / 6.0 / speed,
                unit.Attack,
                unit.InfantryDefense,
                unit.CavalryDefense,
                unit.Carry,
                ToResponse(village.MissingUnitRequirements(unit.Id)),
                village.HasResearched(unit.Id)
                    ? null
                    : new ResearchResponse(
                        ToResponse(GameRules.Research(unit.Id)!.Cost),
                        village.ResearchSeconds(unit.Id, speed),
                        ToResponse(village.MissingResearchRequirements(unit.Id)))))
                .ToList(),
            state.Training.Select(order => new TrainingResponse(
                order.Id,
                order.UnitId,
                order.BuildingId,
                order.Remaining,
                SecondsUntil(order.DueAt, state.Now),
                SecondsUntil(order.EndsAt, state.Now)))
                .ToList(),
            state.Movements.Select(movement => ToResponse(movement, state)).ToList(),
            state.Abroad.Select(s => ToResponse(s, state.Others[s.HostVillageId])).ToList(),
            state.Hosting.Select(s => ToResponse(s, state.Others[s.HomeVillageId])).ToList(),
            state.Research
                .Select(order => new ResearchOrderResponse(
                    order.Id, order.UnitId, SecondsUntil(order.DueAt, state.Now)))
                .SingleOrDefault(),
            new MerchantsResponse(
                village.FreeMerchants(state.Trades, state.Offers),
                village.Merchants,
                Village.MerchantCapacity,
                Village.MerchantSecondsPerField / speed,
                new ExchangeResponse(
                    exchange.Enabled, exchange.Rate, exchange.Minimum, Village.ExchangeSeconds(exchange, speed))),
            state.Trades.Select(trip => ToResponse(trip, state)).ToList(),
            Capital: village.IsCapital,
            Founded: village.HasFounded,
            ProductionBonus: village.ProductionBonusPercent);
    }

    private static UpgradeResponse ToResponse(Upgrade next, Village village, VillageState state)
    {
        var (seconds, blocker) = village.UntilAffordable(next.Cost, state.Speed);
        return new UpgradeResponse(
            next.Level,
            ToResponse(next.Cost),
            next.DurationSeconds,
            seconds is { } wait ? state.Now.AddSeconds(Math.Ceiling(wait)) : null,
            blocker?.ToString());
    }

    private static TradeResponse ToResponse(MerchantTrip trip, VillageState state)
    {
        var own = trip.VillageId == state.Village.Id;
        var other = state.Others[own ? trip.TargetVillageId : trip.VillageId];
        var kind = !own ? MovementKind.Incoming
            : trip.Returning ? MovementKind.Returning
            : MovementKind.Outgoing;

        return new TradeResponse(
            trip.Id,
            kind.ToString(),
            other.Name,
            other.X,
            other.Y,
            new ResourcesResponse(trip.Wood, trip.Clay, trip.Iron),
            trip.Merchants,
            SecondsUntil(trip.DueAt, state.Now),
            kind == MovementKind.Outgoing && !trip.Bound ? SecondsUntil(trip.SentAt + Village.RecallWindow(trip.TravelSeconds), state.Now) : 0,
            trip.Exchange);
    }

    private static MovementResponse ToResponse(ArmyMovement movement, VillageState state)
    {
        var own = movement.VillageId == state.Village.Id;
        var kind = !own ? MovementKind.Incoming
            : movement.Returning ? MovementKind.Returning
            : MovementKind.Outgoing;

        // A settler heads for a clearing, where there is no village to name.
        string name;
        int x, y;
        if (movement.Founding)
        {
            (name, x, y) = ("", movement.TargetX!.Value, movement.TargetY!.Value);
        }
        else
        {
            var other = state.Others[own ? movement.TargetVillageId : movement.VillageId];
            (name, x, y) = (other.Name, other.X, other.Y);
        }

        return new MovementResponse(
            movement.Id,
            kind.ToString(),
            name,
            x,
            y,
            own ? movement.Units : null,
            kind == MovementKind.Returning ? new ResourcesResponse(movement.Wood, movement.Clay, movement.Iron) : null,
            SecondsUntil(movement.DueAt, state.Now),
            kind == MovementKind.Outgoing ? SecondsUntil(movement.SentAt + Village.RecallWindow(movement.TravelSeconds), state.Now) : 0,
            movement.Support,
            movement.Founding);
    }

    private static StationedResponse ToResponse(Stationed stationed, Village other) =>
        new(stationed.Id, other.Name, other.X, other.Y, stationed.Units);

    private static ReportResponse ToResponse(BattleReport report, Guid userId, IReadOnlyDictionary<Guid, string> tags)
    {
        var attacking = report.AttackerId == userId;
        // The obelisk keeps both sides in the dark: nobody learns who attacked, and the attacker learns nothing of the garrison.
        var seesDefenders = report.Obelisk ? !attacking : !attacking || report.AttackerSawDefenders;
        var hidesAttacker = report.Obelisk && !attacking;

        return new ReportResponse(
            report.Id,
            report.At,
            attacking,
            report.AttackerWon,
            report.Luck,
            hidesAttacker
                ? new ReportVillageResponse("", 0, 0, null)
                : new ReportVillageResponse(
                    report.AttackerVillage, report.AttackerX, report.AttackerY,
                    report.AttackerId is { } attacker ? tags.GetValueOrDefault(attacker) : null),
            new ReportVillageResponse(
                report.DefenderVillage, report.DefenderX, report.DefenderY,
                report.DefenderId is { } defender ? tags.GetValueOrDefault(defender) : null),
            report.AttackerUnits,
            report.AttackerLosses,
            seesDefenders ? report.DefenderUnits : null,
            seesDefenders ? report.DefenderLosses : null,
            new ResourcesResponse(report.Wood, report.Clay, report.Iron),
            attacking && report is { SeenWood: { } wood, SeenClay: { } clay, SeenIron: { } iron }
                ? new ResourcesResponse(wood, clay, iron)
                : null,
            attacking ? report.SeenBuildings : null,
            attacking ? report.SeenOutsideUnits : null,
            report.LoyaltyBefore,
            report.LoyaltyAfter,
            report.Conquered,
            attacking ? report.AttackerRead : report.DefenderRead,
            report.WallBefore,
            report.WallAfter,
            report.TargetBuildingId,
            report.TargetBefore,
            report.TargetAfter,
            hidesAttacker ? 0 : report.AttackerBonus,
            report.DefenderBonus);
    }

    private static EffectResponse? Effect(VillageBuilding building, double speed)
    {
        Func<int, double>? at = building.BuildingId switch
        {
            BuildingIds.Timber or BuildingIds.Clay or BuildingIds.Iron => level =>
                GameRules.HourlyProduction(level) * speed,
            BuildingIds.Farm => level => GameRules.PopulationCapacity(level),
            BuildingIds.HiddenStore => level => GameRules.HiddenResources(level),
            BuildingIds.Warehouse => level => GameRules.ResourceCapacity(level),
            BuildingIds.Wall => level => GameRules.WallDefense(level),
            _ => null,
        };

        return at is null
            ? null
            : new EffectResponse(
                at(building.Level),
                building.Level < GameRules.MaxLevel(building.BuildingId) ? at(building.Level + 1) : null);
    }

    private static double SecondsUntil(DateTimeOffset moment, DateTimeOffset now) =>
        Math.Max(0, (moment - now).TotalSeconds);

    private static List<RequirementResponse> ToResponse(IEnumerable<BuildingRequirement> requirements) =>
        requirements.Select(r => new RequirementResponse(r.BuildingId, r.Level)).ToList();

    private static ResourcesResponse ToResponse(ResourceAmounts amounts) =>
        new(amounts.Wood, amounts.Clay, amounts.Iron);
}
