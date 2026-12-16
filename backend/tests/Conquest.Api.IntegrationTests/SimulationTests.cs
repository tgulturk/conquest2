using System.Net;
using System.Net.Http.Json;
using Conquest.Domain.Villages;

namespace Conquest.Api.IntegrationTests;

public sealed class SimulationTests : ConstructionTest
{
    private static SimulationRequest Valid() => new(
        Army.Of((UnitIds.Axeman, 2000), (UnitIds.Ram, 40)), Army.Of((UnitIds.Spearman, 300)), 10, 0);

    private static Task<HttpResponseMessage> Simulate(HttpClient client, SimulationRequest request) =>
        Post(client, "/api/simulations", request);

    [Fact]
    public async Task A_signed_in_player_gets_the_outcome()
    {
        var (deniz, _) = await Player("Deniz");

        var response = await Simulate(deniz, Valid());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<SimulationResponse>())!;
        Assert.True(result.AttackerWon);
        Assert.Equal(300, result.DefenderLosses[UnitIds.Spearman - 1]);
        Assert.True(result.WallAfter < 10);
    }

    [Fact]
    public async Task Numbers_no_battle_could_have_are_refused()
    {
        var (deniz, _) = await Player("Deniz");
        var valid = Valid();
        SimulationRequest[] bad =
        [
            valid with { Attacker = new int[8] },
            valid with { Defender = Army.Of((UnitIds.Spearman, -1)) },
            valid with { Attacker = Army.Of((UnitIds.Axeman, 1_000_001)) },
            valid with { Luck = 26 },
            valid with { WallLevel = -1 },
            valid with { TargetBuildingId = BuildingIds.Farm },
            valid with { TargetBuildingId = 1, TargetLevel = 5 },
        ];

        foreach (var request in bad)
        {
            await Fails(Simulate(deniz, request), HttpStatusCode.BadRequest, "InvalidSimulation");
        }
    }
}
