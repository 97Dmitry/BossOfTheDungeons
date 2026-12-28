namespace BossOfTheDungeons.Tests.Progression;

public sealed class HuntTests
{
    [Fact]
    public void EachHunterReturnsWithADifferentPrizeAndDoesNotChangeOtherRolls()
    {
        var orders = new HashSet<string>();
        foreach (int seed in Enumerable.Range(1, 80))
        {
            var streams = new RunRandom(seed);
            int[] depths = [5, 9, 13, 17, 21, 23];
            var kinds = new List<EnemyKind>();
            var prizes = new HashSet<UniqueId>();
            foreach (int depth in depths)
            {
                var room = Dungeon.Generate(streams, depth, Route.Altar, EncounterRules.Hunts);
                var old = Dungeon.Generate(streams, depth, Route.Altar);
                Assert.Null(old.Hunt);
                Assert.NotNull(room.Hunt);
                var hunter = room.Enemies[0];
                Assert.Equal(room.Hunt.Kind, hunter.Kind);
                Assert.Equal(Trait.None, hunter.Trait);
                Assert.Equal(room.Hunt.Catalyst, hunter.Catalyst);
                Assert.True(prizes.Add(room.Hunt.Prize.Unique));
                Assert.Equal(old.Hazards, room.Hazards);
                Assert.Equal(old.Enemies.Skip(1).Select(e => (e.Kind, e.Trait, e.MaxHealth)),
                    room.Enemies.Skip(1).Select(e => (e.Kind, e.Trait, e.MaxHealth)));
                var rewards = Rewards.Roll(streams.For(StreamId.Loot, depth, 2), room);
                Assert.Equal(room.Hunt.Prize, rewards.Drops[1]);
                Assert.Equal(Rewards.Roll(streams.For(StreamId.Loot, depth, 2), old).Drops[0].Affixes.ToArray(),
                    rewards.Drops[0].Affixes.ToArray());
                kinds.Add(hunter.Kind);
            }
            Assert.Equal(3, kinds.Distinct().Count());
            Assert.Equal(kinds.Take(3), kinds.Skip(3));
            orders.Add(string.Join(',', kinds));
        }
        Assert.Equal(6, orders.Count);
    }

    [Fact]
    public void CatalystsAreOptionalInCampaignAndNeverProtectASingleGuardian()
    {
        var hosts = new HashSet<(Route, Catalyst)>();
        foreach (int seed in Enumerable.Range(100, 40))
            for (int depth = 1; depth <= Dungeon.FinalDepth; depth++)
                foreach (var route in Dungeon.Routes(depth))
                {
                    var random = new RunRandom(seed);
                    var room = Dungeon.Generate(random, depth, route, EncounterRules.Hunts);
                    var bearers = room.Enemies.Where(e => e.Catalyst != Catalyst.None).ToArray();
                    Assert.DoesNotContain(Dungeon.Generate(random, depth, route).Enemies, e => e.Catalyst != Catalyst.None);
                    if (depth < 5 || route == Route.Shelter || room.Enemies.Count == 1) Assert.Empty(bearers);
                    if (bearers.Length > 0) hosts.Add((route, Assert.Single(bearers).Catalyst));
                }
        Assert.Equal(9, hosts.Count);
    }
}
