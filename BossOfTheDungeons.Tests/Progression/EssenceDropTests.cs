using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class EssenceDropTests
{
    [Fact]
    public void EachPositionHasItsOwnChanceStartingOnFloorNineRegardlessOfTraits()
    {
        Assert.Equal(25, Enumerable.Range(0, 100).Count(Essence.Drops));
        Assert.True(Essence.Drops(24));
        Assert.False(Essence.Drops(25));
        var guard = Foe(EnemyKind.Guard);
        var room = new Dungeon(9, Route.Treasury, [], [guard, Foe(EnemyKind.Leech), guard]);
        var early = room with { Depth = 8 };
        Assert.Null(Essence.From(early, guard));
        Assert.Null(Essence.From(room, room.Enemies[1]));
        int doubles = 0;
        foreach (int seed in Enumerable.Range(0, 128))
        {
            var random = new RunRandom(seed);
            Assert.Empty(Essence.Roll(random, early));
            var dice = random.For(StreamId.Essence, 9, (int)Route.Treasury);
            bool first = dice.Next(100) < 25;
            dice.Next(100);
            bool last = dice.Next(100) < 25;
            if (first && last) doubles++;
            foreach (var material in Essence.All)
            {
                var changed = room with
                {
                    Enemies = [Foe(material.Source, trait: Trait.Savage),
                    Foe(EnemyKind.Leech), Foe(material.Source)]
                };
                var drops = Essence.Roll(random, changed);
                Assert.Equal((first ? 1 : 0) + (last ? 1 : 0), drops.Length);
                Assert.All(drops, type => Assert.Equal(material.Type, type));
                Assert.Equal(drops.ToArray(), Essence.Roll(random, changed).ToArray());
            }
        }
        Assert.True(doubles > 0);
    }

    [Fact]
    public void MaterialsDoNotReplaceLootOrPagesAndOnlyGrantIntoTheirOwnStock()
    {
        int found = 0;
        for (int seed = 0; seed < 100; seed++)
        {
            var random = new RunRandom(seed);
            var hero = Hero();
            var room = Dungeon.Generate(random, 9, Route.Altar);
            var initial = Rewards.Roll(random.For(StreamId.Loot, 9, (int)Route.Altar), room);
            var prize = initial.WithEnemyDrops(random, room, hero.Trophies);
            var gear = MonsterLoot.Include(random, room, initial);
            Assert.Equal(gear.Drops.ToArray(), prize.Drops.ToArray());
            Assert.Equal(Grimoire.Roll(random, room, hero.Trophies).ToArray(), prize.Trophies.ToArray());
            int size = hero.Inventory.Bag.Count;
            prize.Grant(hero);
            Assert.Equal(size + gear.Drops.Length, hero.Inventory.Bag.Count);
            foreach (var type in DamageParts.Types)
                Assert.Equal(prize.Essences.Count(t => t == type), hero.EssenceCount(type));
            found += prize.Essences.Length;
        }
        Assert.True(found > 0);
    }
}
