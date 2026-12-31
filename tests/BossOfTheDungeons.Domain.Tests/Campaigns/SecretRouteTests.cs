using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Campaigns;

public sealed class SecretRouteTests
{
    [Fact]
    public void TheFerrymanAndDealerEachExchangeOnlyOnceAndTheSeedFixesTheirTerms()
    {
        var offers = Enumerable.Range(0, 64).Select(seed => CampTrade.At(seed, 5)!).ToArray();
        Assert.Equal(2, offers.Distinct().Count());
        Assert.Contains(offers, t => (t.Gold, t.Shards) == (-12, 3));
        Assert.Contains(offers, t => (t.Gold, t.Shards) == (18, -2));
        foreach (var t in offers.Distinct())
        {
            int seed = Array.IndexOf(offers, t);
            var run = CryptCheckpoint.Before(5, seed: seed, open: false);
            Assert.False(run.Play(new Decision.Enter(Route.Secret)));
            Assert.Equal(t, run.Trade);
            var hero = run.Hero;
            hero.Gold = hero.Shards = 0;
            Assert.False(t.CanAccept(hero));
            int decisions = run.History.Count;
            Assert.False(run.Play(new Decision.Bargain(true)));
            Assert.Equal(decisions, run.History.Count);
            Assert.Null(run.TradeResult);
            Assert.Equal((0, 0), (hero.Gold, hero.Shards));
            hero.Gold = 12;
            hero.Shards = 2;
            Assert.True(t.CanAccept(hero));
            Assert.True(run.Play(new Decision.Bargain(true)));
            Assert.False(run.Play(new Decision.Bargain(true)));
            Assert.False(run.Play(new Decision.Bargain(false)));
            Assert.Equal((12 + t.Gold, 2 + t.Shards), (hero.Gold, hero.Shards));
            Assert.Equal(t with { Accepted = true }, run.TradeResult);
            Assert.True(run.SecretUnlocked);
            Assert.Null(run.Trade);
        }
    }

    [Fact]
    public void ReturnPrayerDoesNotReopenTheExchangeOrRewardASecondTime()
    {
        var run = CryptCheckpoint.Before(6, open: false, bargain: true);
        var hero = run.Hero;
        hero.RestoreLife(0.001m);
        var before = (hero.Gold, hero.Shards, hero.Health, run.TradeResult, run.LastRewards);
        hero.AddPrayer(Prayer.Return, 1);
        Assert.True(run.Play(new Decision.Enter(Route.Secret) { Prayer = Prayer.Return }));
        while (run.Battle != null) Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        Assert.True(run.LastReturned);
        Assert.Equal(0, hero.Count(Prayer.Return));
        Assert.Equal(before, (hero.Gold, hero.Shards, hero.Health, run.TradeResult, run.LastRewards));
        Assert.False(run.Play(new Decision.Bargain(true)));
        Assert.Contains(Route.Secret, run.Routes);
        CryptCheckpoint.Prepare(run);
        int gold = hero.Gold, shards = hero.Shards, penalty = hero.ResistancePenalty;
        CryptCheckpoint.Fight(run, Route.Secret);
        Assert.Equal(7, run.Depth);
        Assert.Equal((gold + 50, shards + 4, penalty), (hero.Gold, hero.Shards, hero.ResistancePenalty));
        Assert.Equal(1, hero.GuardiansDefeated);
        Assert.False(run.Play(new Decision.Enter(Route.Secret)));
        CryptCheckpoint.Prepare(run);
        CryptCheckpoint.Fight(run, Route.Shelter);
        Assert.Equal(8, run.Depth);
        Assert.Equal(Route.Boss, Assert.Single(run.Routes));
        Assert.Equal(EnemyKind.Widow, Assert.Single(run.Scout(Route.Boss).Enemies).Kind);
    }

    [Theory]
    [InlineData(RunMode.OneLife, ChallengeId.None)]
    [InlineData(RunMode.Challenge, ChallengeId.SelfReliant)]
    [InlineData(RunMode.Challenge, ChallengeId.NoFlask)]
    public void RestrictedModesAllowTheCryptButRejectReturnPrayer(RunMode mode, ChallengeId challenge)
    {
        var run = CryptCheckpoint.Before(6, rules: new(mode, challenge));
        Assert.Contains(Route.Secret, run.Routes);
        Assert.False(run.Play(new Decision.Enter(Route.Secret) { Prayer = Prayer.Return }));
        Assert.True(run.Play(new Decision.Enter(Route.Secret)));
        Assert.Equal(new RunRules(mode, challenge), run.Rules);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void OnlyTheOptionalSixthHallRequiresAClue(bool? accept)
    {
        var run = EchoCheckpoint.Before(5);
        var original = EchoCheckpoint.Before(6);
        int offset = run.History.Count;
        if (accept != null) Assert.True(run.Play(new Decision.Bargain(accept.Value)));
        foreach (var order in original.History.Skip(offset))
            Assert.True(run.Play(order));
        Assert.Equal(6, run.DisplayDepth);
        Assert.Equal(accept == true, run.SecretUnlocked);
        Assert.Equal(accept == true, run.Routes.Contains(Route.Secret));
        Assert.False(run.Play(new Decision.Bargain(true)));
        Assert.Equal(accept == true, run.TradeResult?.Accepted);
        foreach (var route in Dungeon.Routes(6))
            Assert.Equivalent(original.Scout(route), run.Scout(route), strict: true);
        if (accept != true)
        {
            Assert.Throws<ArgumentException>(() => run.Scout(Route.Secret));
            Assert.False(run.Play(new Decision.Enter(Route.Secret)));
            return;
        }
        var room = run.Scout(Route.Secret);
        Assert.Equal(EnemyKind.Tollkeeper, Assert.Single(room.Enemies).Kind);
        Assert.False(room.LeavesSeal);
        Assert.Equal((50, 126, 4, 20), Rewards.Guaranteed(room));
        Assert.Equal(ItemRate.Legendary, Rewards.Roll(new RunRandom(37).For(StreamId.Loot), room).Drops[0].Rarity);
    }
}
