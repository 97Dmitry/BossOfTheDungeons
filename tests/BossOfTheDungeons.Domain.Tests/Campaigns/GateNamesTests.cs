using BossOfTheDungeons.Domain.Watch;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Campaigns;

public sealed class GateNamesTests
{
    [Fact]
    public void OnlyTheCurrentQuestionCanBeAnsweredAndOnlyOnce()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Warrior, 37);
        var page = Assert.Single(run.Story);
        Assert.Equal(StoryChapter.Gates, page.Chapter);
        Assert.Equal([StoryChoice.Give, StoryChoice.Keep, StoryChoice.Pass], page.Options.Select(o => o.Order.Choice));
        Assert.False(run.Play(new Decision.Testimony(StoryChapter.Mines, StoryChoice.Give)));
        Assert.False(run.Play(new Decision.Testimony((StoryChapter)99, StoryChoice.Keep)));
        Assert.False(run.Play(new Decision.Testimony(StoryChapter.Gates, (StoryChoice)99)));
        Assert.False(run.Play(new Decision.Testimony(StoryChapter.Gates, StoryChoice.None)));
        Assert.False(run.Play(new Decision.Enter(Route.Boss)));
        Assert.Empty(run.History);
        Assert.Equal(default, run.Names);

        var order = page.Options[0].Order;
        Assert.True(run.Play(order));
        Assert.All(page.Options, o => Assert.False(run.Play(o.Order)));
        Assert.Equal(order, Assert.Single(run.History));
        var answer = Assert.Single(run.Story);
        Assert.Empty(answer.Options);
        Assert.NotEqual(page.Dialogue, answer.Dialogue);
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        while (run.Battle is { } battle)
            Assert.True(run.Play(new Decision.Act(Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical))));
        Assert.Equal(1, run.Cleared);
        var next = Assert.Single(run.Story);
        Assert.NotEqual(answer.Dialogue, next.Dialogue);
        Assert.Equal(answer.Summary, next.Summary);
        Assert.False(run.Play(order));
        Assert.Null(next.Ending);
        Assert.Single(run.History.OfType<Decision.Testimony>());
    }

    [Theory]
    [InlineData(StoryChoice.Give)]
    [InlineData(StoryChoice.Keep)]
    [InlineData(StoryChoice.Pass)]
    public void OneLifeLossClosesOnlyTheMeetingsAlreadyReached(StoryChoice choice)
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 0, new RunRules(RunMode.OneLife));
        if (choice != StoryChoice.Pass) Assert.True(run.Play(new Decision.Testimony(StoryChapter.Gates, choice)));
        Assert.True(run.Play(new Decision.Enter(Route.Altar)));
        Assert.Equal(choice, run.Names.Gates);
        Assert.Empty(Assert.Single(run.Story).Options);
        while (run.Battle is { } battle)
        {
            int target = battle.Provoker ?? Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive);
            Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic, target))));
        }
        Assert.Equal(CampaignState.Fallen, run.State);
        var lost = Assert.Single(run.Story);
        Assert.Equal(choice, lost.Choice);
        Assert.Equal([StoryMoment.Meeting, StoryMoment.Answer, StoryMoment.Ending],
            lost.Conversation().Select(p => p.Moment));
        Assert.NotNull(lost.Ending);
        Assert.NotEqual(run.Names.Read(16, CampaignState.Crowned)[0].Ending, lost.Ending);
        Assert.False(run.Play(new Decision.Testimony(StoryChapter.Gates, StoryChoice.Give)));
        Assert.Equal(default, run.Restart().Names);
    }

    [Fact]
    public void AllEightyOneEndingCombinationsSurviveDeathInTheEcho()
    {
        var answers = new[] { StoryChoice.Give, StoryChoice.Keep, StoryChoice.Pass };
        HashSet<string> endings = [];
        foreach (var gate in answers)
            foreach (var bridge in answers)
                foreach (var mine in answers)
                    foreach (var church in answers)
                    {
                        var names = new GateNames(gate, bridge, mine, church);
                        var pages = names.Read(16, CampaignState.Crowned);
                        Assert.Equal([1, 5, 9, 13], pages.Select(page => page.Floor));
                        Assert.All(pages, page =>
                        {
                            Assert.Empty(page.Options);
                            Assert.False(string.IsNullOrWhiteSpace(page.Ending));
                            Assert.False(string.IsNullOrWhiteSpace(page.Dialogue));
                            var history = page.Conversation();
                            Assert.Equal([StoryMoment.Meeting, StoryMoment.Answer, StoryMoment.Return, StoryMoment.Ending],
                                history.Select(p => p.Moment));
                            Assert.All(history, p => Assert.Empty(p.Options));
                            Assert.All(history[..^1], p => Assert.Null(p.Ending));
                            Assert.Equal(StoryChoice.None, history[0].Choice);
                            Assert.Equal(page.Choice, history[1].Choice);
                        });
                        Assert.Equal(pages, names.Read(18, CampaignState.Fallen));
                        Assert.True(endings.Add(string.Join('|', pages.Select(p => p.Ending))));
                    }
        Assert.Equal(81, endings.Count);
    }

    [Fact]
    public void WatchDoesNotAcceptCampaignConversationsEvenWhenTheSeedMatches()
    {
        var daily = new DailyWatch(new DateOnly(2026, 12, 31));
        var run = Campaign.Start("Ива", daily.HeroClass, daily.Seed);
        var order = new Decision.Testimony(StoryChapter.Gates, StoryChoice.Keep);
        daily.Bind(run);
        Assert.Empty(run.Story);
        Assert.False(run.Play(order));
        var ordinary = run.Restart();
        Assert.True(ordinary.Play(order));
        Assert.False(daily.Matches(ordinary));
        Assert.Throws<InvalidDataException>(() => daily.Bind(ordinary));
        Assert.Null(daily.Evaluate(ordinary.AttemptId, ordinary.History, TestContext.Current.CancellationToken));
    }
}
