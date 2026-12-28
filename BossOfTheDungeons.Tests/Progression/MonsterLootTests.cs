using BossOfTheDungeons.Tests.Simulation;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class MonsterLootTests
{
    [Fact]
    public void EveryPathHasOneSourcePerRegionAndEveryRollHasAtMostOneWinner()
    {
        var all = Enum.GetValues<Ascendancy>().Where(p => p != Ascendancy.None).ToArray();
        var ordinary = new HashSet<Ascendancy>();
        var guardians = new HashSet<Ascendancy>();
        var rulers = new HashSet<Ascendancy>();
        foreach (var kind in Enum.GetValues<EnemyKind>())
        {
            var enemy = Foe(kind);
            var room = new Dungeon(5, Route.Treasury, [], [enemy]);
            Assert.Null(MonsterLoot.For(room, enemy));
            room = room with { Encounters = EncounterRules.Hunts };
            if (kind is EnemyKind.Bran or EnemyKind.Iva or EnemyKind.Roy or
                EnemyKind.Cinderling or EnemyKind.Briar or EnemyKind.Wisp)
            {
                Assert.Null(MonsterLoot.For(room, enemy));
                continue;
            }
            if (!enemy.Boss)
            {
                Assert.Null(MonsterLoot.For(room with { Depth = 3 }, enemy));
                var paths = Check(room, enemy, 3, 6);
                foreach (var trait in Enum.GetValues<Trait>().Where(t => t != Trait.None))
                    Assert.Equal(paths, Check(room, enemy with { Trait = trait }, 3, 12));
                foreach (var path in paths) Assert.True(ordinary.Add(path));
            }
            else if (kind is EnemyKind.Keeper or EnemyKind.Widow or EnemyKind.Kiln or EnemyKind.Ringer)
            {
                var paths = Check(room with { Depth = 4, Route = Route.Boss }, enemy, 6, 40);
                Assert.Equal(paths, Check(room with { Depth = 20, Route = Route.Boss }, enemy, 6, 60));
                foreach (var path in paths) Assert.True(guardians.Add(path));
            }
            else
            {
                var district = Enum.GetValues<District>().Single(d => Atlas.Ruler(d) == kind);
                var atlas = AtlasRooms.Generate(new(7), 1, new(district, false), 1, 3, 0,
                    new HashSet<SkillId>(), EncounterRules.Hunts);
                foreach (var path in Check(atlas, Assert.Single(atlas.Enemies), 6, 70))
                    Assert.True(rulers.Add(path));
            }
        }
        Assert.True(ordinary.SetEquals(all));
        Assert.True(guardians.SetEquals(all));
        Assert.True(rulers.SetEquals(all));

        static Ascendancy[] Check(Dungeon room, Enemy enemy, int size, int chance)
        {
            var pool = MonsterLoot.For(room, enemy)!.Value;
            Assert.Equal(size, pool.Paths.Length);
            Assert.Equal(chance, pool.PerThousand);
            var rolls = Enumerable.Range(0, 1000).Select(pool.At).ToArray();
            Assert.Equal(1000 - size * chance, rolls.Count(item => item == null));
            foreach (var path in pool.Paths)
                Assert.Equal(chance, rolls.Count(item => item == Uniques.For(path)));
            return pool.Paths.ToArray();
        }
    }

    [Fact]
    public void HuntingPrizePrecedesAnyExtraEquipmentAndHuntersHaveNoSecondRoll()
    {
        var extras = new HashSet<Ascendancy>();
        for (int seed = 1; seed <= 400; seed++)
        {
            var random = new RunRandom(seed);
            var room = Dungeon.Generate(random, 9, Route.Altar, EncounterRules.Hunts);
            var baseLoot = Rewards.Roll(random.For(StreamId.Loot, 9, (int)Route.Altar), room);
            var result = MonsterLoot.Include(random, room, baseLoot);
            Assert.Same(baseLoot.Drops[0], result.Drops[0]);
            Assert.Same(room.Hunt!.Prize, result.Drops[1]);
            Assert.InRange(result.Drops.Length, 2, 1 + room.Enemies.Count);
            var others = room.Enemies.Skip(1).SelectMany(e => MonsterLoot.For(room, e)!.Value.Paths).ToArray();
            foreach (var extra in result.Drops.Skip(2))
            {
                Assert.Contains(extra.RequiredPath, others);
                extras.Add(extra.RequiredPath);
            }
            Assert.Same(baseLoot, MonsterLoot.Include(random, room with { Encounters = EncounterRules.Classic }, baseLoot));
        }
        Assert.NotEmpty(extras);
    }

    [Fact]
    public void BothGuardiansCanDropInPositionOrderOnlyOnVictory()
    {
        const int floor = 20;
        var empty = new Rewards(0, 0, 0, 0, []);
        int seed = Enumerable.Range(1, 500).First(value =>
        {
            var random = new RunRandom(value);
            var room = Dungeon.Generate(random, floor, Route.Boss, EncounterRules.Hunts);
            return MonsterLoot.Include(random, room, empty).Drops.Length == 2;
        });
        var build = ClassBuilds.For(CharacterClassEnum.Warrior, Ascendancy.Berserker);
        var source = new Expedition(CharacterClassEnum.Warrior, seed, Strategy.Tactical, build)
            .Play(training: Training.Schools);
        var win = source.Restart();
        foreach (var decision in source.History)
        {
            Assert.True(win.Play(decision));
            if (win.Depth == floor && win.Battle != null) break;
        }
        var twin = win.Battle!.Room;
        Assert.True(twin.TwinGate);
        var loss = win.Restart();
        foreach (var decision in win.History) Assert.True(loss.Play(decision));
        var bag = loss.Hero.Inventory.Bag.ToArray();
        while (loss.Battle is { } battle)
        {
            int target = battle.Enemies[0].Health >= battle.Enemies[1].Health ? 0 : 1;
            Assert.True(loss.Play(new Decision.Act(Command.Attack(SkillId.Basic, target))));
        }
        Assert.Equal(CampaignState.Fallen, loss.State);
        Assert.Null(loss.LastRewards);
        Assert.Equal(bag, loss.Hero.Inventory.Bag);

        AtlasCheckpoint.Finish(win);
        Assert.Equal(floor, win.Cleared);
        var prize = win.LastRewards!;
        Assert.Equal(4, prize.Drops.Length);
        for (int i = 0; i < 2; i++)
            Assert.Contains(prize.Drops[i + 2].RequiredPath, MonsterLoot.For(twin, twin.Enemies[i])!.Value.Paths);
        Assert.Equal(prize.Drops, win.Hero.Inventory.Bag.Skip(bag.Length));
    }

    [Fact]
    public void BothStakesAnnounceTheSameExtraAndItRemainsAtRiskUntilReturning()
    {
        var known = new HashSet<SkillId>();
        var order = new Decision.Venture(District.Foundry, false);
        var hero = Hero();
        var atlas = new Atlas();
        int seed = Enumerable.Range(0, 2000).First(s =>
            atlas.Scout(new(s), order, known, EncounterRules.Hunts)!.Visit!.Prize.Drops.Length > 1);
        var room = atlas.Scout(new(seed), order, known, EncounterRules.Hunts)!;
        var visit = room.Visit!;
        var extra = Assert.Single(visit.Prize.Drops.Skip(1));
        Assert.Contains(extra.RequiredPath, MonsterLoot.For(room, room.Enemies[1])!.Value.Paths);
        var peril = atlas.Scout(new(seed), order with { Peril = true }, known, EncounterRules.Hunts)!;
        Assert.Same(extra, peril.Visit!.Prize.Drops[1]);
        var legacy = atlas.Scout(new(seed), order, known, EncounterRules.Classic)!;
        Assert.Single(legacy.Visit!.Prize.Drops);
        Assert.Equal(legacy.Visit.Prize.Drops[0].Affixes.ToArray(), visit.Prize.Drops[0].Affixes.ToArray());
        atlas.Depart(visit);
        var battle = Battle.Begin(hero, room);
        foreach (var enemy in battle.Enemies) enemy.Health = 0;
        Assert.Same(visit.Prize, atlas.Finish(battle, hero));
        Assert.Contains(extra, atlas.Cargo.Drops);
        Assert.DoesNotContain(extra, hero.Inventory.Bag);
        atlas.Extract(hero);
        Assert.Contains(extra, hero.Inventory.Bag);
        var lost = new Atlas();
        var other = Hero();
        lost.Depart(peril.Visit);
        Assert.Null(lost.Finish(Battle.Begin(other, peril) with { Life = 0 }, other));
        Assert.Empty(lost.Cargo.Drops);
        Assert.DoesNotContain(extra, other.Inventory.Bag);
    }
}
