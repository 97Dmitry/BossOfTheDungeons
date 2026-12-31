namespace BossOfTheDungeons.Tests.Parties;

public sealed class PartyNamesTests
{
    private static PartyCampaign Camp(int size) =>
        PartyCampaign.Start(Enumerable.Repeat(new PartyMember("Лис", CharacterClassEnum.Warrior), size).ToArray(), 37);

    [Theory]
    [InlineData(2, StoryChoice.Give)]
    [InlineData(3, StoryChoice.Keep)]
    [InlineData(4, StoryChoice.Pass)]
    public void TheLastLivingVoteSettlesOneAnswerForTheParty(int size, StoryChoice choice)
    {
        var run = Camp(size);
        var order = new Decision.Testimony(StoryChapter.Gates, choice);
        Assert.True(run.CanProposeTestimony(order));
        Assert.False(run.Play(1, new PartyDecision.Personal(1, order)));
        Assert.False(run.Play(1, new PartyDecision.Propose(1, order)));
        Assert.False(run.Play(0, new PartyDecision.Propose(0, order, 0)));
        Assert.False(run.Play(0, new PartyDecision.Propose(0, order with { Chapter = StoryChapter.Bridges })));
        Assert.False(run.Play(0, new PartyDecision.Propose(0, order with { Choice = StoryChoice.None })));
        Assert.Empty(run.History);

        var answers = run.Story.Single().Options;
        var before = run.Heroes.Select(h => (h.Gold, h.Shards, h.Experience)).ToArray();
        Assert.True(run.Play(0, new PartyDecision.Propose(0, order)));
        var vote = run.Pending!;
        Assert.True(run.Play(0, new PartyDecision.Confirm(0, vote.Number)));
        Assert.True(run.Play(1, new PartyDecision.Decline(1, vote.Number)));
        Assert.Equal(answers, run.Story.Single().Options);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, order)));
        Assert.False(run.Play(1, new PartyDecision.Confirm(1, vote.Number)));
        var next = run.Pending!;
        Assert.Equal(Enumerable.Range(0, size), next.Waiting);
        foreach (int i in next.Waiting)
        {
            Assert.Equal(StoryChoice.None, run.Names.Gates);
            Assert.True(run.Play(i, new PartyDecision.Confirm(i, next.Number)));
        }

        Assert.Equal(choice, run.Names.Gates);
        Assert.Empty(Assert.Single(run.Story).Options);
        Assert.False(run.CanProposeTestimony(order));
        foreach (var answer in answers)
            Assert.False(run.Play(0, new PartyDecision.Propose(0, answer.Order)));
        Assert.Equal(before, run.Heroes.Select(h => (h.Gold, h.Shards, h.Experience)));
    }

    [Fact]
    public void AnUnansweredMeetingIsSkippedOnlyByAConfirmedDeparture()
    {
        var run = Camp(2);
        var enter = new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter));
        Assert.True(run.Play(0, enter));
        Assert.True(run.Play(1, new PartyDecision.Decline(1, run.Pending!.Number)));
        Assert.Equal(StoryChoice.None, run.Names.Gates);
        Assert.True(run.Play(0, enter));
        int vote = run.Pending!.Number;
        Assert.True(run.Play(1, new PartyDecision.Confirm(1, vote)));
        Assert.Equal(StoryChoice.None, run.Names.Gates);
        Assert.True(run.Play(0, new PartyDecision.Confirm(0, vote)));
        Assert.Equal(StoryChoice.Pass, run.Names.Gates);
        Assert.False(run.Play(0, new PartyDecision.Propose(0, new Decision.Testimony(StoryChapter.Gates, StoryChoice.Give))));
    }

    [Fact]
    public void ANewLeaderCanAnswerAndFallenHeroesDoNotBlockTheVote()
    {
        var run = Camp(3);
        run.Heroes[2].EndFight(0, 0, 0);
        Assert.True(run.Play(0, new PartyDecision.PassLead(0, 1)));
        Assert.True(run.Play(1, new PartyDecision.Confirm(1, run.Pending!.Number)));
        var answer = new Decision.Testimony(StoryChapter.Gates, StoryChoice.Keep);
        Assert.False(run.Play(0, new PartyDecision.Propose(0, answer)));
        Assert.True(run.Play(1, new PartyDecision.Propose(1, answer)));
        int vote = run.Pending!.Number;
        Assert.Equal([0, 1], run.Pending.Waiting);
        Assert.False(run.Play(2, new PartyDecision.Confirm(2, vote)));
        Assert.True(run.Play(0, new PartyDecision.Confirm(0, vote)));
        Assert.True(run.Play(1, new PartyDecision.Confirm(1, vote)));
        Assert.True(run.Play(1, new PartyDecision.PassLead(1, 0)));
        Assert.True(run.Play(0, new PartyDecision.Confirm(0, run.Pending!.Number)));
        Assert.False(run.Play(0, new PartyDecision.Propose(0, answer)));
        Assert.Equal(StoryChoice.Keep, run.Names.Gates);
    }
}
