namespace BossOfTheDungeons.Tests.Progression;

public sealed partial class PartyCampaignTests
{
    internal static PartyCampaign AtCache(int seed = 37, int size = 2)
    {
        var run = Start(size, seed);
        Fight(run, Route.Treasury);
        Fight(run, Route.Shelter);
        Assert.Equal(3, run.DisplayDepth);
        return run;
    }

    [Fact]
    public void TheCacheIsAGroupDecisionBoundToTheSharedSeedAndTheThirdFloor()
    {
        var action = new Decision.Cache(true);
        var run = Start(seed: 37);
        Assert.Null(run.Cache);
        Assert.False(run.Play(new PartyDecision.Propose(0, action)));
        var empty = AtCache(seed: 3);
        Assert.Null(empty.Cache);
        Assert.False(empty.Play(new PartyDecision.Propose(0, action)));
        Assert.False(empty.Play(new PartyDecision.Propose(0, new Decision.Cache(false))));

        run = AtCache();
        var cache = Assert.IsType<CampCache>(run.Cache);
        Assert.Equal((6, 2), (cache.Price, cache.Shards));
        Assert.False(run.Play(new PartyDecision.Personal(0, action)));
        Assert.False(run.Play(new PartyDecision.Propose(1, action)));
        Assert.False(run.Play(new PartyDecision.Propose(0, action, 1)));
        var before = run.Heroes.Select(h => (h.Gold, h.Shards)).ToArray();
        int n = Propose(run, action);
        Assert.True(run.Play(new PartyDecision.Confirm(0, n)));
        Assert.False(run.Play(new PartyDecision.Confirm(0, n)));
        Assert.Equal(before, run.Heroes.Select(h => (h.Gold, h.Shards)));
        Assert.Null(run.CacheResult);
        Assert.True(run.Play(new PartyDecision.Decline(1, n)));
        Assert.Equal(cache, run.Cache);
        Assert.Null(run.CacheResult);
        Assert.False(run.Play(new PartyDecision.Confirm(1, n)));
        int time = run.ElapsedTicks;
        Agree(run, action);
        Assert.Equal(time, run.ElapsedTicks);
        Assert.Equal(3, run.DisplayDepth);
        Assert.Equal(cache with { Opened = true }, run.CacheResult);
        Assert.Null(run.Cache);
        Assert.Equal(before.Select(b => (b.Gold - 6, b.Shards + 2)), run.Heroes.Select(h => (h.Gold, h.Shards)));
        Assert.False(run.Play(new PartyDecision.Propose(0, action)));
        Assert.False(run.Play(new PartyDecision.Propose(0, new Decision.Cache(false))));
    }

    [Fact]
    public void TheWholeCostIsRecheckedBeforeTheLastVoteAndFallenHeroesPayNothing()
    {
        var run = AtCache(size: 3);
        var action = new Decision.Cache(true);
        var fallen = run.Heroes[2];
        fallen.ChangeHealth(-fallen.Health, fallen.Stats().Life);
        fallen.Gold = 0;
        var before = (fallen.Gold, fallen.Shards);
        var second = run.Heroes[1];
        second.Gold = 5;
        Assert.False(run.Play(new PartyDecision.Propose(0, action)));
        second.Gold = 6;
        int n = Propose(run, action);
        Assert.Equal([0, 1], run.Pending!.Required);
        Assert.False(run.Play(new PartyDecision.Confirm(2, n)));
        Assert.True(run.Play(new PartyDecision.Confirm(0, n)));
        int gold = run.Heroes[0].Gold;
        second.Gold = 5;
        Assert.False(run.Play(new PartyDecision.Confirm(1, n)));
        Assert.Equal(gold, run.Heroes[0].Gold);
        Assert.Null(run.CacheResult);
        second.Gold = 6;
        Assert.True(run.Play(new PartyDecision.Confirm(1, n)));
        Assert.Equal(before, (fallen.Gold, fallen.Shards));
        Assert.Equal(gold - 6, run.Heroes[0].Gold);
        Assert.Equal(0, second.Gold);
    }

    [Fact]
    public void CacheVoteReservesTheNextFloorIncludingItsVotes()
    {
        var run = AtCache();
        int votes = 1 + run.Heroes.Count;
        int floorBudget = votes + 2 * Initiative.MaxActions * run.Heroes.Count;
        while (run.DecisionsLeft > floorBudget + votes)
            Assert.True(run.Play(new PartyDecision.PassLead(0, 1)));
        var action = new Decision.Cache(true);
        int n = Propose(run, action);
        Assert.True(run.Play(new PartyDecision.Decline(1, n)));
        Assert.False(run.Play(new PartyDecision.Propose(0, action)));
        Assert.False(run.Play(new PartyDecision.Propose(0, new Decision.Cache(false))));
        Assert.NotNull(run.Cache);
        Agree(run, new Decision.Enter(Route.Shelter));
        Assert.False(run.CacheResult!.Opened);
        Assert.Null(run.Cache);
    }
}
