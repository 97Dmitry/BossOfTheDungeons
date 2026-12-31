using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Campaigns;

public sealed class CampCacheTests
{
    [Theory]
    [InlineData(37, 2)]
    [InlineData(2, 1)]
    [InlineData(3, null)]
    public void TheWellHasItsOwnStreamAndOnlyAppearsBeforeTheThirdFloor(int seed, int? shards)
    {
        Assert.Null(CampCache.At(seed, 2));
        Assert.Null(CampCache.At(seed, 4));
        Assert.Equal(shards, CampCache.At(seed, 3)?.Shards);
        Assert.Equal(CampCache.At(seed, 3), CampCache.At(seed, 3));
        Assert.False(Campaign.Start("Ива", CharacterClassEnum.Mage, seed).Play(new Decision.Cache(true)));
    }

    [Fact]
    public void AnUnaffordableOfferAndAnIllegalEntranceLeaveTheCacheIntact()
    {
        var run = Campaign.Start("Ива", CharacterClassEnum.Warrior, 37);
        while (run.Cleared < 2)
        {
            Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
            while (run.Battle is { } battle)
                Assert.True(run.Play(new Decision.Act(Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical))));
        }
        run.Hero.Gold = 5;
        int count = run.History.Count;
        var offer = run.Cache;
        Assert.NotNull(offer);
        Assert.False(run.Play(new Decision.Cache(true)));
        Assert.False(run.Play(new Decision.Enter(Route.Boss)));
        Assert.False(run.Play(new Decision.Enter(Route.Altar) { Prayer = Prayer.Return }));
        Assert.Equal(offer, run.Cache);
        Assert.Null(run.CacheResult);
        Assert.Equal(5, run.Hero.Gold);
        Assert.Equal(count, run.History.Count);
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        Assert.False(run.CacheResult!.Opened);
        Assert.Null(run.Cache);
        Assert.False(run.Play(new Decision.Cache(true)));
    }

    [Fact]
    public void EachGateNamesTheGuardiansWhoActuallyAppearIncludingTheTwoEchoPairs()
    {
        for (int depth = 1; depth <= Dungeon.FinalDepth; depth++)
        {
            int gate = (depth + 3) / 4 * 4;
            var room = Dungeon.Generate(new RunRandom(37), gate, Route.Boss);
            Assert.Equal(string.Join(" и ", room.Enemies.Select(e => e.Name)), Dungeon.Gate(37, depth));
        }
    }
}
