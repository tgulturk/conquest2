using Conquest.Domain;

namespace Conquest.Domain.Tests;

public sealed class BotScoringTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 0, 0, 0, TimeSpan.Zero);

    private static Sample At(TimeSpan offset, SampleKind kind = SampleKind.Command, bool browser = true, bool script = false) =>
        new(Start + offset, kind, browser, script);

    /// <summary>A program: a round of three requests every two minutes, every hour of the day, no page.</summary>
    private static List<Sample> Program(bool browser = false, bool script = true)
    {
        var samples = new List<Sample>();
        for (var minute = 0; minute < 24 * 60; minute += 2)
        {
            var round = TimeSpan.FromMinutes(minute);
            samples.Add(At(round, SampleKind.Read, browser, script));
            samples.Add(At(round + TimeSpan.FromSeconds(1), SampleKind.Command, browser, script));
            samples.Add(At(round + TimeSpan.FromSeconds(3), SampleKind.Command, browser, script));
        }

        return samples;
    }

    [Fact]
    public void A_program_that_polls_all_day_without_a_page_scores_high_and_says_why()
    {
        var result = BotScoring.Assess(Program());

        Assert.Equal(100, result.Score);
        Assert.Contains(BotScoring.NoHumanActivity, result.Reasons);
        Assert.Contains(BotScoring.RegularRhythm, result.Reasons);
        Assert.Contains(BotScoring.AroundTheClock, result.Reasons);
        Assert.Contains(BotScoring.ScriptAgent, result.Reasons);
        Assert.Contains(BotScoring.NoBrowserHeaders, result.Reasons);
    }

    [Fact]
    public void A_person_who_plays_in_uneven_visits_with_a_page_open_scores_nothing()
    {
        var gaps = new[] { 3, 47, 5, 130, 9, 22, 4, 300, 12, 61 };
        var samples = new List<Sample>();
        var clock = TimeSpan.FromHours(9);
        foreach (var gap in gaps)
        {
            clock += TimeSpan.FromMinutes(gap);
            for (var i = 0; i < 4; i++)
            {
                samples.Add(At(clock + TimeSpan.FromSeconds(i * 3)));
            }

            samples.Add(At(clock + TimeSpan.FromSeconds(20), SampleKind.Beat));
        }

        var result = BotScoring.Assess(samples);

        Assert.Equal(0, result.Score);
        Assert.Empty(result.Reasons);
    }

    [Fact]
    public void One_call_to_an_address_no_page_uses_is_enough()
    {
        var result = BotScoring.Assess([At(TimeSpan.Zero, SampleKind.Honeypot)]);

        Assert.Equal(100, result.Score);
        Assert.Equal([BotScoring.Honeypot], result.Reasons);
    }

    [Fact]
    public void Too_little_activity_is_not_judged_on_rhythm_or_missing_beats()
    {
        var samples = Enumerable.Range(0, BotScoring.MinCommands - 1)
            .Select(i => At(TimeSpan.FromMinutes(i * 2), SampleKind.Command, browser: false, script: true))
            .ToList();

        Assert.Equal(0, BotScoring.Assess(samples).Score);
    }

    [Fact]
    public void Commands_without_any_sign_of_a_person_count_even_when_the_rhythm_varies()
    {
        var random = new Random(7);
        var minutes = 0;
        var samples = Enumerable.Range(0, 30)
            .Select(_ => At(TimeSpan.FromMinutes(minutes += random.Next(1, 400))))
            .ToList();

        var result = BotScoring.Assess(samples);

        Assert.Equal([BotScoring.NoHumanActivity], result.Reasons);
        Assert.Equal(30, result.Score);
    }
}

public sealed class DecoyTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Player = Guid.Parse("8f4d3c1e-0b5a-4f0e-9c67-3d2f1a9b7e10");

    private static DateTimeOffset FirstWindow() => FirstWindowFor(Player);

    private static DateTimeOffset FirstWindowFor(Guid player)
    {
        for (var second = 0; second < Decoys.Slot.TotalSeconds * 2; second++)
        {
            var at = Start.AddSeconds(second);
            if (Decoys.ActiveAttack(player, at) is not null)
            {
                return at;
            }
        }

        throw new InvalidOperationException();
    }

    [Fact]
    public void The_made_up_attack_is_the_same_on_every_poll_and_counts_down()
    {
        var at = FirstWindow();

        var first = Decoys.ActiveAttack(Player, at)!;
        var later = Decoys.ActiveAttack(Player, at.AddSeconds(30))!;

        Assert.Equal(first.Id, later.Id);
        Assert.Equal((first.X, first.Y), (later.X, later.Y));
        Assert.True(first.SecondsLeft - later.SecondsLeft is > 29 and < 31);
    }

    [Fact]
    public void Its_id_is_negative_and_it_never_comes_from_a_place_a_village_can_stand()
    {
        for (var window = 0; window < 200; window++)
        {
            var player = Guid.NewGuid();
            var attack = Decoys.ActiveAttack(player, FirstWindowFor(player))!;
            Assert.True(attack.Id < 0);
            Assert.DoesNotContain((attack.X, attack.Y), MapSlots.Cells);
        }
    }

    [Fact]
    public void The_window_ends_and_the_place_is_remembered_afterwards()
    {
        var at = FirstWindow();
        var attack = Decoys.ActiveAttack(Player, at)!;
        var after = at.Add(Decoys.Window).AddSeconds(5);

        Assert.Null(Decoys.ActiveAttack(Player, after));
        Assert.Contains((attack.X, attack.Y), Decoys.RecentPlaces(Player, after));
    }

    [Fact]
    public void Commands_right_after_two_made_up_attacks_with_no_beat_are_reactions()
    {
        var later = Start.AddHours(2);
        Sample[] samples =
        [
            new(Start, SampleKind.DecoyShown, true, false),
            new(Start.AddSeconds(10), SampleKind.Command, true, false),
            new(later, SampleKind.DecoyShown, true, false),
            new(later.AddSeconds(10), SampleKind.Command, true, false),
        ];

        Assert.Contains(BotScoring.ReactedToDecoy, BotScoring.Assess(samples).Reasons);
    }

    [Fact]
    public void One_reaction_alone_can_be_chance()
    {
        Sample[] samples =
        [
            new(Start, SampleKind.DecoyShown, true, false),
            new(Start.AddSeconds(10), SampleKind.Command, true, false),
            new(Start.AddHours(2), SampleKind.DecoyShown, true, false),
        ];

        Assert.DoesNotContain(BotScoring.ReactedToDecoy, BotScoring.Assess(samples).Reasons);
    }

    [Fact]
    public void A_command_after_a_beat_is_a_person_who_just_happened_to_play()
    {
        Sample[] samples =
        [
            new(Start.AddSeconds(-30), SampleKind.Beat, true, false),
            new(Start, SampleKind.DecoyShown, true, false),
            new(Start.AddSeconds(10), SampleKind.Command, true, false),
        ];

        Assert.DoesNotContain(BotScoring.ReactedToDecoy, BotScoring.Assess(samples).Reasons);
    }

    [Fact]
    public void Taking_the_bait_scores_without_the_day_of_history_the_rest_needs()
    {
        var targeted = BotScoring.Assess([new(Start, SampleKind.DecoyTargeted, true, false)]);
        var paid = BotScoring.Assess([new(Start, SampleKind.DecoyResources, true, false)]);

        Assert.Equal([BotScoring.DecoyTargeted], targeted.Reasons);
        Assert.Equal(80, targeted.Score);
        Assert.Equal([BotScoring.DecoyResources], paid.Reasons);
    }

    [Fact]
    public void Raiding_the_same_few_villages_at_even_gaps_is_told_apart_from_a_few_raids()
    {
        var farm = Enumerable.Range(0, 20).Select(i => new Attack(Start.AddMinutes(i * 30), 4 + i % 2 * 3, 4)).ToList();
        var few = farm.Take(5).ToList();

        var result = BotScoring.Assess([], farm);

        Assert.Contains(BotScoring.RepeatedTargets, result.Reasons);
        Assert.Contains(BotScoring.RegularAttacks, result.Reasons);
        Assert.Equal(20, result.Attacks);
        Assert.Equal(2, result.Targets);
        Assert.Empty(BotScoring.Assess([], few).Reasons);
    }

    [Fact]
    public void Commands_are_counted_by_hour_of_the_day()
    {
        Sample[] samples =
        [
            new(Start.AddHours(3), SampleKind.Command, true, false),
            new(Start.AddHours(3).AddMinutes(5), SampleKind.Command, true, false),
            new(Start.AddHours(9), SampleKind.Command, true, false),
            new(Start.AddHours(9), SampleKind.Read, true, false),
        ];

        var hourly = BotScoring.Assess(samples).Hourly;

        Assert.Equal(2, hourly[3]);
        Assert.Equal(1, hourly[9]);
        Assert.Equal(3, hourly.Sum());
    }
}
