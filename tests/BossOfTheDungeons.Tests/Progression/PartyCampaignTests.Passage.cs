namespace BossOfTheDungeons.Tests.Progression;

public sealed partial class PartyCampaignTests
{
    internal static PartyCampaign AtTrade(int seed = 37, bool cache = false, int seats = 2)
    {
        var run = Start(seats, seed);
        Through(run, 2);
        if (cache) Agree(run, new Decision.Cache(true));
        Through(run, 4);
        Assert.All(run.Heroes, hero => Assert.True(hero.Alive));
        Assert.NotNull(run.Trade);
        return run;
    }

    [Theory]
    [InlineData(37)]
    [InlineData(335)]
    public void TheBargainRequiresAValidVoteAndASeparatePaymentFromEachLivingHero(int seed)
    {
        var run = AtTrade(seed);
        var deal = run.Trade!;
        var order = new Decision.Bargain(true);
        var before = run.Heroes.Select(h => (h.Gold, h.Shards)).ToArray();
        int ticks = run.ElapsedTicks;
        Assert.Equal(CampTrade.At(seed, CampTrade.Floor), deal);
        Assert.False(run.Play(new PartyDecision.Personal(0, order)));
        Assert.False(run.Play(new PartyDecision.Propose(1, order)));
        Assert.False(run.Play(new PartyDecision.Propose(0, order, 1)));
        int first = Propose(run, order);
        Assert.True(run.Play(new PartyDecision.Confirm(0, first)));
        Assert.True(run.Play(new PartyDecision.Decline(1, first)));
        Assert.Equal(before, run.Heroes.Select(h => (h.Gold, h.Shards)));
        Assert.Equal(deal, run.Trade);
        Assert.False(run.SecretUnlocked);
        int next = Propose(run, order);
        Assert.False(run.Play(new PartyDecision.Confirm(1, first)));
        Assert.True(run.Play(new PartyDecision.Confirm(0, next)));
        var second = run.Heroes[1];
        second.Gold = second.Shards = 0;
        Assert.False(run.Play(new PartyDecision.Confirm(1, next)));
        Assert.Equal(before[0], (run.Heroes[0].Gold, run.Heroes[0].Shards));
        Assert.Null(run.TradeResult);
        (second.Gold, second.Shards) = before[1];
        Assert.True(run.Play(new PartyDecision.Confirm(1, next)));
        Assert.Equal(ticks, run.ElapsedTicks);
        Assert.True(run.SecretUnlocked);
        Assert.DoesNotContain(Route.Secret, run.Routes);
        Assert.Equal(before.Select(b => (b.Gold + deal.Gold, b.Shards + deal.Shards)),
            run.Heroes.Select(h => (h.Gold, h.Shards)));
        Assert.Equal(deal with { Accepted = true }, run.TradeResult);
        Assert.Null(run.Trade);
        Assert.False(run.Play(new PartyDecision.Propose(0, order)));
        Assert.False(run.Play(new PartyDecision.Propose(0, new Decision.Bargain(false))));
    }

    [Fact]
    public void ADeadHeroCannotBlockAnExchangeAndGetsNoPayout()
    {
        var run = AtTrade(seats: 3);
        var fallen = run.Heroes[2];
        fallen.ChangeHealth(-fallen.Health, fallen.Stats().Life);
        fallen.Gold = fallen.Shards = 0;
        int number = Propose(run, new Decision.Bargain(true));
        Assert.Equal([0, 1], run.Pending!.Required);
        Assert.False(run.Play(new PartyDecision.Confirm(2, number)));
        foreach (int i in new[] { 0, 1 }) Assert.True(run.Play(new PartyDecision.Confirm(i, number)));
        Assert.True(run.SecretUnlocked);
        Assert.Equal((0, 0), (fallen.Gold, fallen.Shards));
    }

    [Fact]
    public void TheWellClueSurvivesADeclinedDealAndAChangeOfLeaderWithoutSkippingTheNextGate()
    {
        var run = AtTrade(cache: true);
        Assert.True(run.SecretUnlocked);
        Agree(run, new Decision.Bargain(false));
        Assert.True(run.Play(new PartyDecision.PassLead(0, 1)));
        Assert.True(run.Play(new PartyDecision.Confirm(1, run.Pending!.Number)));
        Through(run, 5);
        Assert.Equal([Route.Shelter, Route.Treasury, Route.Altar, Route.Secret], run.Routes);
        Assert.False(run.Play(new PartyDecision.Propose(0, new Decision.Enter(Route.Secret))));
        Assert.False(run.Play(new PartyDecision.Propose(1, new Decision.Enter(Route.Boss))));
        var hall = run.Scout(Route.Secret);
        Assert.Equal(EnemyKind.Tollkeeper, Assert.Single(hall.Enemies).Kind);
        Assert.False(hall.LeavesSeal);
        Assert.Equal((50, 126, 4, 20), Rewards.Guaranteed(hall));
        Fight(run, Route.Secret);
        Assert.Equal(7, run.DisplayDepth);
        Assert.All(run.LastRewards, reward => Assert.Equal(4, reward!.Shards));
        Assert.DoesNotContain(Route.Secret, run.Routes);
        Assert.False(run.Play(new PartyDecision.Propose(run.Leader, new Decision.Enter(Route.Secret))));
        Through(run, 7);
        Assert.Equal([Route.Boss], run.Routes);
        Assert.Equal(EnemyKind.Widow, Assert.Single(run.Scout(Route.Boss).Enemies).Kind);
    }

    [Fact]
    public void OnlyACommittedVisitOrDealAllowsScoutingAndEnteringTheCrypt()
    {
        var run = AtTrade();
        var locked = new PartyDecision.Propose(run.Leader, new Decision.Enter(Route.Secret));
        Assert.False(run.Play(locked));
        Assert.NotNull(run.Trade);
        int n = Propose(run, new Decision.Bargain(true));
        Assert.True(run.Play(new PartyDecision.Confirm(0, n)));
        Agree(run, new Decision.Enter(Route.Shelter));
        Assert.False(run.TradeResult!.Accepted);
        Win(run);
        Assert.Equal(6, run.DisplayDepth);
        Assert.False(run.SecretUnlocked);
        Assert.DoesNotContain(Route.Secret, run.Routes);
        Assert.Throws<ArgumentException>(() => run.Scout(Route.Secret));
        Assert.False(run.Play(locked));
        Assert.False(run.Play(new PartyDecision.Propose(run.Leader, new Decision.Bargain(true))));
    }

    [Fact]
    public void ATradeMustLeaveSpaceForAllEncounterVotesAndTheFight()
    {
        var run = AtTrade();
        int votes = 1 + run.Heroes.Count;
        int budget = 2 * votes + 2 * Initiative.MaxActions * run.Heroes.Count;
        while (run.DecisionsLeft > budget) Assert.True(run.Play(new PartyDecision.PassLead(0, 1)));
        int number = Propose(run, new Decision.Bargain(false));
        Assert.True(run.Play(new PartyDecision.Decline(1, number)));
        Assert.False(run.Play(new PartyDecision.Propose(0, new Decision.Bargain(false))));
        Assert.True(run.Play(new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
    }
}
