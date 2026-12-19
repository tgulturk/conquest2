using System.Net;
using System.Net.Http.Json;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Villages;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Api.IntegrationTests;

public sealed class ObeliskTests : ConstructionTest
{
    [Fact]
    public async Task The_world_opens_with_a_bandit_held_obelisk_in_the_middle()
    {
        await Db(async db =>
        {
            var obelisk = await db.Villages.SingleAsync(v => v.WorldId == World.DefaultId && v.IsObelisk);

            Assert.Equal(MapSlots.Obelisk, (obelisk.X, obelisk.Y));
            Assert.Null(obelisk.OwnerId);
            Assert.Null(obelisk.ObeliskHolderId);
            Assert.Equal(200, obelisk.Units[UnitIds.Spearman - 1]);
            Assert.Equal(200, obelisk.Units[UnitIds.Swordsman - 1]);
            Assert.DoesNotContain((obelisk.X, obelisk.Y), MapSlots.Cells);
        });
    }

    private static Task<HttpResponseMessage> Attack(HttpClient client, VillageResponse from, params (int, int)[] units) =>
        Post(client, $"/api/villages/{from.Id}/attacks", new AttackRequest(MapSlots.Obelisk.X, MapSlots.Obelisk.Y, Army.Of(units)));

    private static Task<HttpResponseMessage> Support(HttpClient client, VillageResponse from, params (int, int)[] units) =>
        Post(client, $"/api/villages/{from.Id}/supports", new SupportRequest(MapSlots.Obelisk.X, MapSlots.Obelisk.Y, Army.Of(units)));

    private Task SetUnits(VillageResponse village, params (int, int)[] units)
    {
        var army = Army.Of(units);
        return Db(db => db.Villages.Where(v => v.Id == village.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, army)));
    }

    [Fact]
    public async Task The_obelisk_cannot_be_spied_on_and_the_bandits_have_nobody_to_support()
    {
        var (deniz, home) = await Player("Deniz");
        await SetUnits(home, (UnitIds.Spy, 5), (UnitIds.Spearman, 5));

        await Fails(Attack(deniz, home, (UnitIds.Spy, 5)), HttpStatusCode.BadRequest, nameof(AttackError.ObeliskSpy));
        await Fails(Support(deniz, home, (UnitIds.Spearman, 5)), HttpStatusCode.BadRequest, nameof(SupportError.ObeliskNotHeld));
    }

    [Fact]
    public async Task Whoever_beats_the_bandits_holds_the_obelisk_in_secret_and_is_left_alone_for_a_while()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, kayaHome) = await Player("Kaya");
        // The clock jumps a day at a time here, so the protection is made long enough to still hold afterwards.
        await Db(db => db.Worlds.ExecuteUpdateAsync(set => set.SetProperty(w => w.ObeliskProtectionMinutes, 30 * 60)));
        await SetUnits(home, (UnitIds.Axeman, 600));
        await SetUnits(kayaHome, (UnitIds.Axeman, 600), (UnitIds.Spearman, 10));

        await Succeeds(Attack(deniz, home, (UnitIds.Axeman, 600)));
        Clock.Advance(TimeSpan.FromHours(24));
        await ProcessEvents();

        await Db(async db =>
        {
            var obelisk = await db.Villages.SingleAsync(v => v.IsObelisk);
            Assert.Equal(home.Id, (await db.Villages.SingleAsync(v => v.Id == home.Id)).Id);
            Assert.Equal((await db.Villages.SingleAsync(v => v.Id == home.Id)).OwnerId, obelisk.ObeliskHolderId);
            Assert.NotNull(obelisk.ObeliskProtectedUntil);
            Assert.All(obelisk.Units, count => Assert.Equal(0, count));
            var garrison = await db.Stationed.SingleAsync(s => s.HostVillageId == obelisk.Id);
            Assert.Equal(home.Id, garrison.HomeVillageId);
            Assert.True(garrison.Units[UnitIds.Axeman - 1] > 0);

            // The holder, with no clan, gets the bonus alone, and the other player does not.
            Assert.Equal(25, (await db.Villages.SingleAsync(v => v.Id == home.Id)).ProductionBonusPercent);
            Assert.Equal(0, (await db.Villages.SingleAsync(v => v.Id == kayaHome.Id)).ProductionBonusPercent);
        });

        var report = (await deniz.GetFromJsonAsync<List<ReportResponse>>("/api/reports"))!.Single();
        Assert.True(report.Attacking);
        Assert.True(report.AttackerWon);
        Assert.Null(report.DefenderUnits);

        // Nobody can attack it while it is new; the other player is not of the holder's clan, so cannot support it either.
        await Fails(Attack(kaya, kayaHome, (UnitIds.Axeman, 600)), HttpStatusCode.BadRequest, nameof(AttackError.ObeliskProtected));
        await Fails(Support(kaya, kayaHome, (UnitIds.Spearman, 10)), HttpStatusCode.BadRequest, nameof(SupportError.ObeliskNotYours));

        // After the protection the holder cannot attack it, and the attacker stays unknown to the holder.
        Clock.Advance(TimeSpan.FromHours(7));
        await Fails(Attack(deniz, home, (UnitIds.Axeman, 1)), HttpStatusCode.BadRequest, "OwnSupport");
        await Succeeds(Attack(kaya, kayaHome, (UnitIds.Axeman, 600)));
        Clock.Advance(TimeSpan.FromHours(24));
        await ProcessEvents();

        var seen = (await deniz.GetFromJsonAsync<List<ReportResponse>>("/api/reports"))!.Single(r => !r.Attacking);
        Assert.Equal(("", 0, 0), (seen.Attacker.Name, seen.Attacker.X, seen.Attacker.Y));
        Assert.NotNull(seen.DefenderUnits);
        // The holder fought with the bonus; the attacker, outside the clan, had none, and the report says so.
        Assert.Equal(25, seen.DefenderBonus);
        Assert.Equal(0, seen.AttackerBonus);

        // Kaya took it from Deniz in the end. Only the holder reads the garrison; the attacker sees who holds it and nothing of what stands there.
        var holderView = (await kaya.GetFromJsonAsync<ObeliskInfo>("/api/obelisk"))!;
        Assert.Equal("Kaya", holderView.Holder);
        Assert.Equal(25, holderView.BonusPercent);
        Assert.True(holderView.GarrisonVisible);
        Assert.NotEmpty(holderView.Supporters!);
        var outsiderView = (await deniz.GetFromJsonAsync<ObeliskInfo>("/api/obelisk"))!;
        Assert.Equal("Kaya", outsiderView.Holder);
        Assert.False(outsiderView.GarrisonVisible);
        Assert.Null(outsiderView.Supporters);
    }
}
