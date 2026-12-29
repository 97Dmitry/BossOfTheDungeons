using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class PartyPrayerTests
{
    private static PartyCampaign Begin(Prayer prayer)
    {
        var run = PartyCampaign.Start([new("Ива", CharacterClassEnum.Shadow),
            new("Лис", CharacterClassEnum.Shadow), new("Иней", CharacterClassEnum.Shadow)], 37);
        run.Heroes[0].AddPrayer(prayer, 1);
        var order = new Decision.Enter(Route.Treasury) { Prayer = prayer };
        Assert.True(run.Play(new PartyDecision.Propose(0, order, 0)));
        for (int i = 0; i < 3; i++)
            Assert.True(run.Play(new PartyDecision.Confirm(i, 1)));
        return run;
    }

    private static void Finish(PartyCampaign run)
    {
        while (run.Battle is { ActiveSeat: int seat } battle)
        {
            int target = battle.Members[seat].Provoker ??
                Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive);
            Assert.True(run.Play(new PartyDecision.Act(seat, Command.Attack(SkillId.Basic, target))));
        }
    }

    [Fact]
    public void RespiteReturnsOneChargeToEachEligibleSurvivorOnce()
    {
        var run = Begin(Prayer.Respite);
        var fight = run.Battle!;
        foreach (var member in fight.Members)
        {
            member.Life--;
            member.Flasks = 1;
            member.KillsToCharge = 3;
        }
        for (int i = 0; i < 3; i++)
        {
            int seat = fight.ActiveSeat!.Value;
            if (seat != 2) Assert.True(run.Play(new PartyDecision.Act(seat, Command.Flask)));
            Assert.True(run.Play(new PartyDecision.Act(seat, Command.Guard)));
        }
        Finish(run);
        Assert.True(fight.Won);
        Assert.Equal(1, run.PrayersTriggered);
        Assert.Equal([0, 1], fight.Events.Where(e => e.Event.Kind == EventKind.Prayer).Select(e => e.Seat));
        Assert.All(run.Heroes, h => Assert.Equal(1, h.Flasks));
        Assert.Equal(0, run.Heroes[0].Count(Prayer.Respite));
    }

    [Theory]
    [InlineData(Prayer.Return)]
    [InlineData(Prayer.Respite)]
    [InlineData(Prayer.Cleansing)]
    [InlineData(Prayer.Protection)]
    public void VictoryWithOneFallenHeroConsumesAnUnusedPrayerWithoutRestoringThePayer(Prayer prayer)
    {
        var run = Begin(prayer);
        var fight = run.Battle!;
        int first = fight.ActiveSeat!.Value;
        if (first == 0) Assert.True(run.Play(new PartyDecision.Act(0, Command.Guard)));
        fight.Members[0].Life = 0;
        Finish(run);
        Assert.True(fight.Won);
        Assert.False(run.Alive(0));
        Assert.Equal(0, run.Returns);
        Assert.False(fight.PrayerTriggered);
        Assert.Equal(0, run.Heroes[0].Count(prayer));
        Assert.Equal(1, run.Leader);
        Assert.Equal(1, run.Cleared);
    }

    [Fact]
    public void ChallengeAndOneLifeCannotBuyOrSpendAnyPrayer()
    {
        foreach (var rule in new[] { new RunRules(RunMode.OneLife), new RunRules(RunMode.Challenge, ChallengeId.NoFlask),
                     new RunRules(RunMode.Challenge, ChallengeId.SelfReliant) })
        {
            var run = Campaign.Start("Лис", CharacterClassEnum.Warrior, 10, rule);
            run.Shop.RestockPrayers(run.Hero, 5);
            run.Hero.Gold = 10000;
            foreach (var prayer in Prayers.All)
            {
                Assert.False(run.Shop.Available(prayer));
                Assert.False(run.Play(new Decision.BuyPrayer(prayer)));
                run.Hero.AddPrayer(prayer, 1);
                Assert.False(run.Play(new Decision.Enter(Route.Shelter) { Prayer = prayer }));
                Assert.Equal(1, run.Hero.Count(prayer));
            }
            Assert.Empty(run.History);
            Assert.Empty(run.Encounters);
        }
    }

    [Fact]
    public void RecordsSeparatePartySizesAndReturnsWhilePreservingEarlierCleanCrowns()
    {
        var run = AtlasCheckpoint.OpenTactical();
        foreach (var district in Enum.GetValues<District>()) AtlasCheckpoint.Conquer(run, district);
        var first = Assert.Single(RunBook.Empty.Record(run).Records);
        Assert.False(first.Group.Returned);
        Assert.NotEqual(first.Group, first.Group with { Returned = true });
        var book = RunBook.Empty;
        for (int size = 1; size <= 4; size++)
        {
            var party = first.Group.Start with { PartySize = size, Revision = size == 1 ? RulesEdition.Solo : RulesEdition.Party };
            var best = first with { Group = first.Group with { Start = party } };
            book = book with { Records = [.. book.Records, best] };
        }
        using var buffer = new MemoryStream();
        book.Write(buffer);
        buffer.Position = 0;
        Assert.Equal([1, 2, 3, 4], RunBookJson.Read(buffer).Records.Select(r => r.Group.Start.PartySize));
    }
}
