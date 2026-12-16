using System.Net;
using System.Net.Http.Json;
using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Villages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Api.IntegrationTests;

public sealed class ClanTests : ConstructionTest
{
    private async Task<Guid> IdOf(string name)
    {
        var id = Guid.Empty;
        await Db(async db => id = (await db.Users.SingleAsync(u => u.UserName == name)).Id);
        return id;
    }

    private static Task<HttpResponseMessage> Found(HttpClient client, string name, string tag) =>
        Post(client, "/api/clans", new CreateClanRequest(name, tag));

    private static Task<HttpResponseMessage> Invite(HttpClient client, string player) =>
        Post(client, "/api/clans/mine/invites", new InviteRequest(player));

    private static async Task<List<ClanInviteItem>> Invites(HttpClient client) =>
        (await client.GetFromJsonAsync<List<ClanInviteItem>>("/api/invites"))!;

    private static async Task<ClanDetails> Mine(HttpClient client) =>
        (await client.GetFromJsonAsync<ClanDetails>("/api/clans/mine"))!;

    private static Task<HttpResponseMessage> Say(HttpClient client, string text) =>
        Post(client, "/api/clans/mine/chat", new SayRequest(text));

    private static Task<HttpResponseMessage> Relate(HttpClient client, Guid clan, Diplomacy? kind) =>
        Send(client, HttpMethod.Put, $"/api/clans/mine/relations/{clan}", JsonContent.Create(new RelationRequest(kind)));

    private static async Task<ChatState> Chat(HttpClient client, long after = 0) =>
        (await client.GetFromJsonAsync<ChatState>($"/api/clans/mine/chat?after={after}"))!;

    /// <summary>Founds a clan with the player as leader and takes the others in.</summary>
    private async Task<Guid> Clan(HttpClient leader, string name, string tag, params (string Name, HttpClient Client)[] others)
    {
        await Succeeds(Found(leader, name, tag));
        foreach (var (player, client) in others)
        {
            await Succeeds(Invite(leader, player));
            await Succeeds(Post(client, $"/api/invites/{(await Invites(client)).Single().Id}/accept", new { }));
        }

        return (await Mine(leader)).Id;
    }

    [Fact]
    public async Task A_clan_is_founded_by_one_player_with_a_name_and_a_tag_nobody_else_has()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");

        await Fails(Found(deniz, "ab", "KZL"), HttpStatusCode.BadRequest, "InvalidName");
        await Fails(Found(deniz, "Kızıl Kalkan", "K"), HttpStatusCode.BadRequest, "InvalidTag");
        await Fails(Found(deniz, "Kızıl Kalkan", "<b>"), HttpStatusCode.BadRequest, "InvalidTag");
        await Fails(Found(deniz, "Kızıl Kalkan", "TOOLONG"), HttpStatusCode.BadRequest, "InvalidTag");
        await Fails(Found(deniz, "<script>", "KZL"), HttpStatusCode.BadRequest, "InvalidName");
        Assert.Equal(HttpStatusCode.NotFound, (await deniz.GetAsync("/api/clans/mine")).StatusCode);

        await Succeeds(Found(deniz, "Kızıl Kalkan", "Kzl"));
        var clan = await Mine(deniz);
        Assert.Equal(("Kızıl Kalkan", "Kzl", ClanRole.Leader, 1), (clan.Name, clan.Tag, clan.Role, clan.Members.Count));

        await Fails(Found(deniz, "Başka", "BSK"), HttpStatusCode.BadRequest, "AlreadyInClan");
        // Case does not make a name or a tag different, in Turkish or otherwise.
        await Fails(Found(kaya, "KIZIL KALKAN", "ABC"), HttpStatusCode.BadRequest, "NameTaken");
        await Fails(Found(kaya, "Mavi Kalkan", "KZL"), HttpStatusCode.BadRequest, "TagTaken");
        await Succeeds(Found(kaya, "Mavi Kalkan", "MVI"));
    }

    [Fact]
    public async Task A_player_joins_by_invitation_only_and_an_invitation_runs_out()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        var (other, _) = await Player("Other");
        await Succeeds(Found(deniz, "Kızıl Kalkan", "KZL"));

        await Fails(Invite(deniz, "Nobody"), HttpStatusCode.BadRequest, "UnknownPlayer");
        await Succeeds(Invite(deniz, "kaya"));
        await Fails(Invite(deniz, "Kaya"), HttpStatusCode.BadRequest, "AlreadyInvited");
        Assert.Equal("Kaya", Assert.Single((await Mine(deniz)).Invites).Player);

        // Neither a stranger nor a player without a clan can use or see someone else's invitation.
        var invite = Assert.Single(await Invites(kaya));
        Assert.Empty(await Invites(other));
        await Fails(Post(other, $"/api/invites/{invite.Id}/accept", new { }), HttpStatusCode.NotFound, "NotFound");

        Clock.Advance(ClanInvite.Lifetime + TimeSpan.FromMinutes(1));
        Assert.Empty(await Invites(kaya));
        await Fails(Post(kaya, $"/api/invites/{invite.Id}/accept", new { }), HttpStatusCode.BadRequest, "InviteExpired");

        await Succeeds(Invite(deniz, "Kaya"));
        var fresh = Assert.Single(await Invites(kaya));
        await Succeeds(Post(kaya, $"/api/invites/{fresh.Id}/accept", new { }));
        Assert.Equal(2, (await Mine(deniz)).Members.Count);
        Assert.Equal(ClanRole.Member, (await Mine(kaya)).Role);
        Assert.Empty(await Invites(kaya));

        await Fails(Invite(deniz, "Kaya"), HttpStatusCode.BadRequest, "AlreadyInClan");
        // A member may not invite; the clan can take at most fifty.
        await Fails(Invite(kaya, "Other"), HttpStatusCode.BadRequest, "NotAllowed");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/clans/mine")).StatusCode);
    }

    [Fact]
    public async Task A_player_declines_an_invitation_or_the_clan_withdraws_it()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        await Succeeds(Found(deniz, "Kızıl Kalkan", "KZL"));

        await Succeeds(Invite(deniz, "Kaya"));
        await Succeeds(Send(kaya, HttpMethod.Delete, $"/api/invites/{(await Invites(kaya)).Single().Id}"));
        Assert.Empty(await Invites(kaya));

        await Succeeds(Invite(deniz, "Kaya"));
        await Succeeds(Send(deniz, HttpMethod.Delete, $"/api/invites/{(await Invites(kaya)).Single().Id}"));
        Assert.Empty(await Invites(kaya));
    }

    [Fact]
    public async Task The_clan_is_limited_to_fifty_members()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        var clan = await Clan(deniz, "Kızıl Kalkan", "KZL");
        await Succeeds(Invite(deniz, "Kaya"));

        await Db(async db =>
        {
            for (var i = 0; i < Conquest.Domain.Clan.MaxMembers - 1; i++)
            {
                var user = new Conquest.Infrastructure.Persistence.User { UserName = $"bot{i}", NormalizedUserName = $"BOT{i}", Email = $"bot{i}@x.test" };
                db.Users.Add(user);
                db.ClanMembers.Add(new ClanMember { ClanId = clan, UserId = user.Id, JoinedAt = Clock.GetUtcNow() });
            }

            await db.SaveChangesAsync();
        });

        await Fails(Post(kaya, $"/api/invites/{(await Invites(kaya)).Single().Id}/accept", new { }), HttpStatusCode.BadRequest, "ClanFull");
        await Fails(Invite(deniz, "Kaya"), HttpStatusCode.BadRequest, "ClanFull");
    }

    [Fact]
    public async Task Ranks_decide_who_may_remove_whom_and_the_leader_cannot_just_leave()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        var (other, _) = await Player("Other");
        var (extra, _) = await Player("Extra");
        await Clan(deniz, "Kızıl Kalkan", "KZL", ("Kaya", kaya), ("Other", other), ("Extra", extra));
        var (kayaId, otherId, extraId, denizId) = (await IdOf("Kaya"), await IdOf("Other"), await IdOf("Extra"), await IdOf("Deniz"));

        // Only the leader appoints.
        Task<HttpResponseMessage> Role(HttpClient who, Guid member, ClanRole role) =>
            Send(who, HttpMethod.Put, $"/api/clans/mine/members/{member}/role", JsonContent.Create(new RoleRequest(role)));
        await Fails(Role(kaya, otherId, ClanRole.Officer), HttpStatusCode.BadRequest, "NotAllowed");
        await Fails(Role(deniz, otherId, ClanRole.Leader), HttpStatusCode.BadRequest, "InvalidRole");
        await Succeeds(Role(deniz, kayaId, ClanRole.Officer));
        await Succeeds(Role(deniz, otherId, ClanRole.Officer));

        Task<HttpResponseMessage> Kick(HttpClient who, Guid member) =>
            Send(who, HttpMethod.Delete, $"/api/clans/mine/members/{member}");
        await Fails(Kick(kaya, otherId), HttpStatusCode.BadRequest, "NotAllowed");
        await Fails(Kick(kaya, denizId), HttpStatusCode.BadRequest, "NotAllowed");
        await Fails(Kick(kaya, kayaId), HttpStatusCode.BadRequest, "NotAllowed");
        await Succeeds(Kick(kaya, extraId));
        Assert.Equal(HttpStatusCode.NotFound, (await extra.GetAsync("/api/clans/mine")).StatusCode);
        await Succeeds(Kick(deniz, otherId));

        await Fails(Post(deniz, "/api/clans/mine/leave", new { }), HttpStatusCode.BadRequest, "LeaderMustHandOver");
        await Fails(Post(deniz, "/api/clans/mine/transfer", new TransferRequest(otherId)), HttpStatusCode.NotFound, "NotFound");
        await Succeeds(Post(deniz, "/api/clans/mine/transfer", new TransferRequest(kayaId)));

        Assert.Equal(ClanRole.Leader, (await Mine(kaya)).Role);
        Assert.Equal(ClanRole.Officer, (await Mine(deniz)).Role);
        await Succeeds(Post(deniz, "/api/clans/mine/leave", new { }));
        Assert.Single((await Mine(kaya)).Members);
    }

    [Fact]
    public async Task Only_the_leader_disbands_the_clan_and_everything_of_it_goes()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        await Clan(deniz, "Kızıl Kalkan", "KZL", ("Kaya", kaya));
        await Succeeds(Say(kaya, "selam"));

        await Fails(Send(kaya, HttpMethod.Delete, "/api/clans/mine"), HttpStatusCode.BadRequest, "NotAllowed");
        await Succeeds(Send(deniz, HttpMethod.Delete, "/api/clans/mine"));

        await Db(async db =>
        {
            Assert.Empty(await db.Clans.ToListAsync());
            Assert.Empty(await db.ClanMembers.ToListAsync());
            Assert.Empty(await db.ClanMessages.ToListAsync());
        });
        Assert.Equal(HttpStatusCode.NotFound, (await kaya.GetAsync("/api/clans/mine")).StatusCode);
    }

    [Fact]
    public async Task A_leader_who_deletes_the_account_hands_the_clan_on_and_the_last_member_closes_it()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        var (other, _) = await Player("Other");
        await Clan(deniz, "Kızıl Kalkan", "KZL", ("Kaya", kaya), ("Other", other));
        await Succeeds(Send(
            deniz, HttpMethod.Put, $"/api/clans/mine/members/{await IdOf("Other")}/role",
            JsonContent.Create(new RoleRequest(ClanRole.Officer))));

        await Succeeds(Post(deniz, "/api/account/delete", new DeleteAccountRequest(Password)));

        // The officer, not the member, leads now.
        Assert.Equal(ClanRole.Leader, (await Mine(other)).Role);
        Assert.Equal(2, (await Mine(other)).Members.Count);

        await Succeeds(Post(other, "/api/account/delete", new DeleteAccountRequest(Password)));
        Assert.Equal(ClanRole.Leader, (await Mine(kaya)).Role);
        await Succeeds(Post(kaya, "/api/account/delete", new DeleteAccountRequest(Password)));
        await Db(async db => Assert.Empty(await db.Clans.ToListAsync()));
    }

    [Fact]
    public async Task An_alliance_needs_both_sides_and_enmity_only_one_and_the_map_shows_each()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        var (other, far) = await Player("Other");
        var (foe, hated) = await Player("Foe");
        var mine = await Clan(deniz, "Kızıl Kalkan", "KZL");
        var friend = await Clan(kaya, "Mavi Kalkan", "MVI");
        var third = await Clan(other, "Yeşil Kalkan", "YSL");
        var enemy = await Clan(foe, "Kara Kalkan", "KRA");

        async Task<string> Seen(VillageResponse village) =>
            (await deniz.GetFromJsonAsync<MapState>("/api/map"))!.Villages.Single(v => v.Id == village.Id).Relation;

        Assert.Equal("Own", await Seen(home));
        Assert.Equal("Neutral", await Seen(away));

        await Fails(Relate(deniz, mine, Diplomacy.Ally), HttpStatusCode.BadRequest, "SameClan");
        await Fails(Relate(deniz, Guid.NewGuid(), Diplomacy.Ally), HttpStatusCode.NotFound, "NotFound");
        await Succeeds(Relate(deniz, friend, Diplomacy.Ally));
        // A proposal is not an alliance yet, for either side.
        Assert.Equal("Neutral", await Seen(away));
        var proposal = Assert.Single((await Mine(kaya)).Relations);
        Assert.Equal((Diplomacy.Ally, true, true), (proposal.Kind, proposal.Pending, proposal.Incoming));
        Assert.False(Assert.Single((await Mine(deniz)).Relations).Incoming);

        // The proposing side cannot accept its own proposal.
        await Fails(Post(deniz, $"/api/clans/mine/relations/{friend}/accept", new { }), HttpStatusCode.NotFound, "NotFound");
        await Succeeds(Post(kaya, $"/api/clans/mine/relations/{mine}/accept", new { }));
        Assert.Equal("Ally", await Seen(away));
        Assert.False(Assert.Single((await Mine(deniz)).Relations).Pending);

        await Succeeds(Relate(deniz, enemy, Diplomacy.Enemy));
        Assert.Equal("Enemy", await Seen(hated));
        // The enemy sees it too, and cannot wave it away.
        Assert.Equal(Diplomacy.Enemy, Assert.Single((await Mine(foe)).Relations).Kind);
        await Fails(Relate(foe, mine, null), HttpStatusCode.BadRequest, "EnemyDeclared");
        await Fails(Relate(foe, mine, Diplomacy.Ally), HttpStatusCode.BadRequest, "EnemyDeclared");

        await Succeeds(Relate(deniz, third, Diplomacy.Ally));
        // Proposing back is accepting.
        await Succeeds(Relate(other, mine, Diplomacy.Ally));
        Assert.Equal("Ally", await Seen(far));

        await Succeeds(Relate(deniz, enemy, null));
        Assert.Equal("Neutral", await Seen(hated));
        await Succeeds(Relate(kaya, mine, null));
        Assert.Equal("Neutral", await Seen(away));
        Assert.Single((await Mine(deniz)).Relations);
    }

    [Fact]
    public async Task A_member_cannot_change_relations_and_a_clan_has_a_limited_number_of_allies()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        var mine = await Clan(deniz, "Kızıl Kalkan", "KZL", ("Kaya", kaya));
        var others = new List<Guid>();

        await Db(async db =>
        {
            for (var i = 0; i < Conquest.Domain.Clan.MaxAllies + 1; i++)
            {
                var clan = new Conquest.Domain.Clan
                {
                    Id = Guid.NewGuid(), Name = $"Klan {i}", Tag = $"K{i}", NormalizedName = $"KLAN {i}",
                    NormalizedTag = $"K{i}", CreatedAt = Clock.GetUtcNow(),
                };
                db.Clans.Add(clan);
                others.Add(clan.Id);
            }

            await db.SaveChangesAsync();
        });

        await Fails(Relate(kaya, others[0], Diplomacy.Enemy), HttpStatusCode.BadRequest, "NotAllowed");
        foreach (var other in others.Take(Conquest.Domain.Clan.MaxAllies))
        {
            await Succeeds(Relate(deniz, other, Diplomacy.Ally));
        }

        await Fails(Relate(deniz, others[^1], Diplomacy.Ally), HttpStatusCode.BadRequest, "TooManyAllies");
        // Enmity is not capped, and cancelling a proposal frees a place.
        await Succeeds(Relate(deniz, others[^1], Diplomacy.Enemy));
        await Succeeds(Relate(deniz, others[0], null));
        await Succeeds(Relate(deniz, others[0], Diplomacy.Ally));
        Assert.Equal(mine, (await Mine(deniz)).Id);
    }

    [Fact]
    public async Task Members_of_one_clan_cannot_attack_each_other_but_allies_and_enemies_can_be_attacked()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        var (other, far) = await Player("Other");
        var mine = await Clan(deniz, "Kızıl Kalkan", "KZL");
        var friend = await Clan(other, "Mavi Kalkan", "MVI");
        await Db(db => db.Villages.Where(v => v.Id == home.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, Army.Of((UnitIds.Axeman, 50)))));

        Task<HttpResponseMessage> Attack(VillageResponse target) =>
            Post(deniz, $"/api/villages/{home.Id}/attacks", new AttackRequest(target.X, target.Y, Army.Of((UnitIds.Axeman, 10))));

        await Succeeds(Attack(away));
        await Succeeds(Invite(deniz, "Kaya"));
        await Succeeds(Post(kaya, $"/api/invites/{(await Invites(kaya)).Single().Id}/accept", new { }));
        await Fails(Attack(away), HttpStatusCode.BadRequest, "SameClan");

        // Allies are not protected: only the clan itself is.
        await Succeeds(Relate(deniz, friend, Diplomacy.Ally));
        await Succeeds(Post(other, $"/api/clans/mine/relations/{mine}/accept", new { }));
        await Succeeds(Attack(far));

        // Support and goods are not attacks.
        await Succeeds(Post(deniz, $"/api/villages/{home.Id}/supports", new SupportRequest(away.X, away.Y, Army.Of((UnitIds.Axeman, 5)))));
    }

    [Fact]
    public async Task An_army_that_arrives_at_a_clanmate_turns_back()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        await Clan(kaya, "Kızıl Kalkan", "KZL", ("Deniz", deniz));
        await Db(db => db.Villages.Where(v => v.Id == home.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, Army.Of((UnitIds.Axeman, 50)))));

        await Succeeds(Post(deniz, "/api/clans/mine/leave", new { }));
        await Succeeds(Post(deniz, $"/api/villages/{home.Id}/attacks", new AttackRequest(away.X, away.Y, Army.Of((UnitIds.Axeman, 50)))));
        await Succeeds(Invite(kaya, "Deniz"));
        await Succeeds(Post(deniz, $"/api/invites/{(await Invites(deniz)).Single().Id}/accept", new { }));

        Clock.Advance(TimeSpan.FromDays(2));
        await ProcessEvents();

        await Db(async db =>
        {
            Assert.Empty(await db.BattleReports.ToListAsync());
            Assert.Equal(50, (await db.Villages.SingleAsync(v => v.Id == home.Id)).Units[UnitIds.Axeman - 1]);
        });
    }

    [Fact]
    public async Task Alliances_accepted_all_at_once_still_stop_at_the_cap()
    {
        var (deniz, _) = await Player("Deniz");
        var mine = await Clan(deniz, "Kızıl Kalkan", "KZL");
        var others = new List<Guid>();
        await Db(async db =>
        {
            for (var i = 0; i < 12; i++)
            {
                var clan = new Conquest.Domain.Clan
                {
                    Id = Guid.NewGuid(), Name = $"Klan {i}", Tag = $"K{i}", NormalizedName = $"KLAN {i}",
                    NormalizedTag = $"K{i}", CreatedAt = Clock.GetUtcNow(),
                };
                db.Clans.Add(clan);
                var (a, b) = ClanRelation.Pair(mine, clan.Id);
                db.ClanRelations.Add(new ClanRelation
                {
                    ClanA = a, ClanB = b, Kind = Diplomacy.Ally, Pending = true, ProposedBy = clan.Id,
                });
                others.Add(clan.Id);
            }

            await db.SaveChangesAsync();
        });

        var token = await CsrfToken(deniz);
        var responses = await Task.WhenAll(others.Select(other =>
            Send(deniz, HttpMethod.Post, $"/api/clans/mine/relations/{other}/accept", JsonContent.Create(new { }), token)));

        Assert.Equal(Conquest.Domain.Clan.MaxAllies, responses.Count(response => response.IsSuccessStatusCode));
        await Db(async db =>
            Assert.Equal(Conquest.Domain.Clan.MaxAllies, await db.ClanRelations.CountAsync(r => !r.Pending)));
    }

    [Fact]
    public async Task A_clan_has_a_chat_that_only_its_members_read_and_write()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        var (other, _) = await Player("Other");
        await Clan(deniz, "Kızıl Kalkan", "KZL", ("Kaya", kaya));
        Notifier.ClanUsers.Clear();

        await Succeeds(Say(deniz, "  Merhaba  "));
        Assert.Equal(2, Notifier.ClanUsers.Count);

        var chat = await Chat(kaya);
        var line = Assert.Single(chat.Lines);
        Assert.Equal(("Deniz", "Merhaba", false), (line.Author, line.Text, line.Mine));
        Assert.False(chat.Moderator);
        Assert.True((await Chat(deniz)).Moderator);

        await Fails(Say(deniz, "   "), HttpStatusCode.BadRequest, "EmptyMessage");
        await Fails(Say(deniz, new string('a', ClanMessage.MaxLength + 1)), HttpStatusCode.BadRequest, "MessageTooLong");
        await Succeeds(Say(deniz, new string('a', ClanMessage.MaxLength)));
        // Someone with no clan neither reads nor writes.
        await Fails(Say(other, "içeri"), HttpStatusCode.NotFound, "NotFound");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/clans/mine/chat")).StatusCode);

        // Only what is new comes back when asked.
        var newest = (await Chat(kaya)).Lines.Max(l => l.Id);
        await Succeeds(Say(kaya, "tamam"));
        var fresh = Assert.Single((await Chat(deniz, newest)).Lines);
        Assert.Equal(("Kaya", "tamam"), (fresh.Author, fresh.Text));

        // Text stays text: markup is stored and returned as it was written.
        await Succeeds(Say(kaya, "<img src=x onerror=alert(1)>"));
        Assert.Equal("<img src=x onerror=alert(1)>", (await Chat(deniz)).Lines.Last().Text);
    }

    [Fact]
    public async Task Unread_chat_is_counted_until_it_is_read_and_a_new_member_starts_with_none()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        var (late, _) = await Player("Late");
        await Clan(deniz, "Kızıl Kalkan", "KZL", ("Kaya", kaya));

        await Succeeds(Say(deniz, "bir"));
        await Succeeds(Say(deniz, "iki"));
        await Succeeds(Say(kaya, "üç"));

        async Task<int> Unread(HttpClient client) => (await client.GetFromJsonAsync<Notices>("/api/notices"))!.Clan;
        Assert.Equal(2, await Unread(kaya));
        // Your own lines are never unread.
        Assert.Equal(1, await Unread(deniz));
        Assert.Equal(2, (await Mine(kaya)).UnreadChat);

        await Chat(kaya);
        Assert.Equal(0, await Unread(kaya));

        await Succeeds(Invite(deniz, "Late"));
        await Succeeds(Post(late, $"/api/invites/{(await Invites(late)).Single().Id}/accept", new { }));
        Assert.Equal(0, await Unread(late));
    }

    [Fact]
    public async Task Chat_lines_are_deleted_by_their_author_or_a_leader_and_one_is_pinned()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        var (other, _) = await Player("Other");
        await Clan(deniz, "Kızıl Kalkan", "KZL", ("Kaya", kaya), ("Other", other));
        await Succeeds(Say(kaya, "kaya bir"));
        await Succeeds(Say(kaya, "kaya iki"));
        await Succeeds(Say(other, "other bir"));
        var lines = (await Chat(deniz)).Lines;
        long IdOfLine(string text) => lines.Single(l => l.Text == text).Id;

        await Fails(Send(other, HttpMethod.Delete, $"/api/clans/mine/chat/{IdOfLine("kaya bir")}"), HttpStatusCode.BadRequest, "NotAllowed");
        await Succeeds(Send(kaya, HttpMethod.Delete, $"/api/clans/mine/chat/{IdOfLine("kaya bir")}"));
        await Succeeds(Send(deniz, HttpMethod.Delete, $"/api/clans/mine/chat/{IdOfLine("other bir")}"));
        await Fails(Send(deniz, HttpMethod.Delete, $"/api/clans/mine/chat/{IdOfLine("other bir")}"), HttpStatusCode.NotFound, "NotFound");
        Assert.Equal(["kaya iki"], (await Chat(deniz)).Lines.Select(l => l.Text));

        // A pin is for the leader and officers, and replaces the one before.
        var pin = $"/api/clans/mine/chat/pin/{IdOfLine("kaya iki")}";
        await Fails(Send(kaya, HttpMethod.Put, pin), HttpStatusCode.BadRequest, "NotAllowed");
        await Succeeds(Send(deniz, HttpMethod.Put, pin));
        Assert.Equal("kaya iki", (await Chat(other)).Pinned!.Text);
        await Succeeds(Say(deniz, "duyuru"));
        var announcement = (await Chat(deniz)).Lines.Single(l => l.Text == "duyuru").Id;
        await Succeeds(Send(deniz, HttpMethod.Put, $"/api/clans/mine/chat/pin/{announcement}"));
        Assert.Equal("duyuru", (await Chat(other)).Pinned!.Text);
        Assert.Single((await Chat(other)).Lines, l => l.Pinned);
        await Succeeds(Send(deniz, HttpMethod.Delete, "/api/clans/mine/chat/pin"));
        Assert.Null((await Chat(other)).Pinned);
    }

    [Fact]
    public async Task Someone_who_leaves_or_is_removed_can_no_longer_read_the_chat()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        await Clan(deniz, "Kızıl Kalkan", "KZL", ("Kaya", kaya));
        await Succeeds(Say(deniz, "gizli"));

        await Succeeds(Post(kaya, "/api/clans/mine/leave", new { }));

        Assert.Equal(HttpStatusCode.NotFound, (await kaya.GetAsync("/api/clans/mine/chat")).StatusCode);
        await Fails(Say(kaya, "hâlâ buradayım"), HttpStatusCode.NotFound, "NotFound");
    }

    [Fact]
    public async Task Old_chat_lines_and_expired_invitations_are_cleaned_up_but_the_announcement_stays()
    {
        var (deniz, _) = await Player("Deniz");
        var (kaya, _) = await Player("Kaya");
        var clan = await Clan(deniz, "Kızıl Kalkan", "KZL");
        await Succeeds(Say(deniz, "eski duyuru"));
        await Succeeds(Send(deniz, HttpMethod.Put, $"/api/clans/mine/chat/pin/{(await Chat(deniz)).Lines.Single().Id}"));
        await Succeeds(Say(deniz, "eski"));
        await Succeeds(Invite(deniz, "Kaya"));

        // The cookie would not survive a month, so the newer line goes in through the database.
        Clock.Advance(ClanMessage.KeptFor + TimeSpan.FromDays(1));
        await Db(async db =>
        {
            db.ClanMessages.Add(new ClanMessage { ClanId = clan, UserId = await IdOf("Deniz"), Text = "yeni", CreatedAt = Clock.GetUtcNow() });
            await db.SaveChangesAsync();
        });
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var gone = await scope.ServiceProvider.GetRequiredService<IClanService>().CleanupAsync(default);
            Assert.Equal(2, gone);
        }

        await Db(async db =>
        {
            Assert.Equal(
                ["eski duyuru", "yeni"], (await db.ClanMessages.OrderBy(m => m.Id).ToListAsync()).Select(m => m.Text));
            Assert.Empty(await db.ClanInvites.ToListAsync());
        });

        // More than five hundred keeps the newest five hundred.
        await Db(async db =>
        {
            for (var i = 0; i < ClanMessage.KeptCount + 20; i++)
            {
                db.ClanMessages.Add(new ClanMessage { ClanId = clan, Text = $"{i}", CreatedAt = Clock.GetUtcNow() });
            }

            await db.SaveChangesAsync();
        });
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IClanService>().CleanupAsync(default);
        }

        await Db(async db => Assert.InRange(
            await db.ClanMessages.CountAsync(m => m.ClanId == clan), ClanMessage.KeptCount, ClanMessage.KeptCount + 1));
    }

    [Fact]
    public async Task The_clan_shows_in_rankings_profiles_the_map_and_reports()
    {
        var (deniz, home) = await Player("Deniz");
        var (kaya, away) = await Player("Kaya");
        var (other, far) = await Player("Other");
        var mine = await Clan(deniz, "Kızıl Kalkan", "KZL", ("Kaya", kaya));
        await Clan(other, "Mavi Kalkan", "MVI");

        var clans = (await deniz.GetFromJsonAsync<List<ClanRanking>>("/api/clan-rankings"))!;
        Assert.Equal(2, clans.Count);
        var first = clans.Single(c => c.Id == mine);
        Assert.Equal((2, "KZL"), (first.Members, first.Tag));
        Assert.Equal(1, first.Rank);
        Assert.Equal(1 + clans.Count(c => c.Points > first.Points), first.Rank);

        var players = (await deniz.GetFromJsonAsync<List<Ranking>>("/api/rankings"))!;
        Assert.Equal("KZL", players.Single(r => r.Name == "Kaya").Clan);
        var profile = (await deniz.GetFromJsonAsync<PlayerProfile>("/api/players/Kaya"))!;
        Assert.Equal(("Kızıl Kalkan", "KZL"), (profile.ClanName, profile.ClanTag));

        var seen = (await other.GetFromJsonAsync<MapState>("/api/map"))!.Villages.Single(v => v.Id == away.Id);
        Assert.Equal(("KZL", "Kızıl Kalkan", "Neutral"), (seen.ClanTag, seen.ClanName, seen.Relation));
        var own = (await kaya.GetFromJsonAsync<MapState>("/api/map"))!.Villages.Single(v => v.Id == home.Id);
        Assert.Equal("Clan", own.Relation);

        var profileOf = (await other.GetFromJsonAsync<ClanProfile>($"/api/clans/{mine}"))!;
        Assert.Equal(["Deniz", "Kaya"], profileOf.Members.Select(m => m.Name).Order());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/clans/{Guid.NewGuid()}")).StatusCode);

        // The attacker's clan is on the report.
        await Db(db => db.Villages.Where(v => v.Id == far.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Units, Army.Of((UnitIds.Axeman, 20)))));
        await Succeeds(Post(other, $"/api/villages/{far.Id}/attacks", new AttackRequest(away.X, away.Y, Army.Of((UnitIds.Axeman, 20)))));
        Clock.Advance(TimeSpan.FromHours(12));
        await ProcessEvents();
        var report = Assert.Single((await other.GetFromJsonAsync<List<ReportResponse>>("/api/reports"))!);
        Assert.Equal(("MVI", "KZL"), (report.Attacker.Clan, report.Defender.Clan));
    }
}
