using BossOfTheDungeons.Tests.Battles;
using static BossOfTheDungeons.Items.Enums.ItemPropertyType;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class SpeedComparisonTests(ITestOutputHelper output)
{
    private enum Variant { Class, Equal, Boots, Critical, Haste, Slow, HeavyAir, Lingering }
    private const int Seeds = 8;

    [Fact]
    public void EveryPathCanWinThreeCrownsAtItsBaseInitiative()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var (a, b) = BuildPairs.Tactical(kind, path);
                var crowns = new AtlasComparisonTests.Voyage();
                int echo = 0;
                foreach (var plan in new[] { a.Plan, b.Plan })
                {
                    Assert.DoesNotContain(plan.Priorities, t => Talents.Initiative.Nodes.Contains(t));
                    foreach (int seed in Enumerable.Range(40000, Seeds))
                    {
                        var game = new Expedition(kind, seed, Strategy.Tactical, plan, tactical: true)
                        {
                            IgnoreUniques = true,
                            SkipSpeedBoots = true
                        };
                        var run = game.Play(training: Training.Path);
                        if (run.State != CampaignState.Completed) continue;
                        echo++;
                        AtlasComparisonTests.Sail(run, crowns, peril: true, refit: game.Refit);
                        Assert.Equal(run.Hero.Profile.Initiative, run.Hero.Stats().Initiative);
                    }
                }
                output.WriteLine($"Base speed {path} Echo {echo}/{2 * Seeds}, crowns {string.Join('/', crowns.Finished)}");
                Assert.True(crowns.Finished[^1] > 0, $"{path} could not finish without initiative bonuses");
            }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompareSpeedSourcesOnTheSameFieldWithEachBuild(bool group)
    {
        var variants = Enum.GetValues<Variant>();
        var totals = variants.ToDictionary(v => v, _ => new Totals());
        var rooms = Rooms(group).ToArray();
        Assert.Equal(group ? Seeds : 2 * Seeds, rooms.Length);
        int faster = 0, critical = 0;
        output.WriteLine($"Wins by class: {string.Join('/', variants)}");
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var wins = variants.ToDictionary(v => v, _ => 0);
            foreach (var path in Talents.Paths(kind))
            {
                var (a, b) = BuildPairs.Tactical(kind, path);
                foreach (var plan in new[] { a.Plan, b.Plan })
                {
                    var heroes = variants.Where(v => v != Variant.Equal).ToDictionary(v => v, v => Prepare(kind, plan, v));
                    var hero = heroes[Variant.Class];
                    heroes[Variant.Equal] = hero.PreviewInitiative(10);
                    Assert.Equal(10f, heroes[Variant.Equal].Stats().Initiative);
                    Assert.Equal(Archetypes.For(kind).Initiative, hero.Stats().Initiative);
                    Assert.Equal(hero.Stats().Initiative + 1, heroes[Variant.Boots].Stats().Initiative);
                    Assert.Equal(hero.Stats().Initiative + 1.8f, heroes[Variant.Haste].Stats().Initiative);
                    Assert.Equal(hero.Stats().Initiative + .8f, heroes[Variant.Lingering].Stats().Initiative);
                    foreach (var (seed, room) in rooms)
                    {
                        var won = variants.ToDictionary(v => v, v => Fight(heroes[v], v, room, seed, totals[v]));
                        foreach (var variant in variants)
                        {
                            if (won[variant]) wins[variant]++;
                            if (won[variant] && !won[Variant.Class]) totals[variant].Gained++;
                            if (!won[variant] && won[Variant.Class]) totals[variant].Lost++;
                        }
                        if (won[Variant.Boots] && !won[Variant.Critical]) faster++;
                        if (!won[Variant.Boots] && won[Variant.Critical]) critical++;
                        if (hero.Profile.Initiative == 10) Assert.Equal(won[Variant.Class], won[Variant.Equal]);
                    }
                }
            }
            output.WriteLine($"{kind} {string.Join('/', variants.Select(v => wins[v]))}");
        }

        var baseline = totals[Variant.Class];
        foreach (var (variant, t) in totals)
        {
            Assert.Equal(48 * rooms.Length, t.Fights);
            Assert.Equal(baseline.Wins + t.Gained - t.Lost, t.Wins);
            if (Spell(variant) != null) Assert.True(t.Slowed > 0);
            else Assert.Equal(0, t.Slowed);
            output.WriteLine($"{variant} fights {t.Fights} hero first {t.First} opening deaths {t.OpeningDeaths} " +
                $"actions hero/foe {t.Hero}/{t.Foe} time {t.Time} ailments dealt/taken {t.Dealt}/{t.Taken} " +
                $"waves hit/stopped {t.Hit}/{t.Stopped} collapse {t.Collapse} slow {t.Slowed} " +
                $"wins {t.Wins} heart {t.Heart} gained/lost {t.Gained}/{t.Lost}");
            if (group)
                output.WriteLine($"{variant} companion actions {t.Companion} both slowed {t.Both}");
        }
        output.WriteLine($"Boots vs critical chance: gained/lost {faster}/{critical}");
        Assert.Equal(totals[Variant.Critical].Wins + faster - critical, totals[Variant.Boots].Wins);
        Assert.True(totals[Variant.Boots].First > baseline.First);
        Assert.Equal(baseline.First, totals[Variant.Slow].First);
        Assert.Equal(baseline.First, totals[Variant.HeavyAir].First);
        foreach (var (_, room) in rooms) Assert.All(room.Enemies, enemy => Assert.Equal(0, enemy.TurnsTaken));
        if (group) Assert.True(totals[Variant.HeavyAir].Both > 0);
        Assert.Equal(0, totals[Variant.Slow].Both);
    }

    // Both rulers have a natural initiative of 10 and cannot slow the hero.
    // Generate each field once, independent of the hero and the chosen variant.
    private static IEnumerable<(int Seed, Dungeon Room)> Rooms(bool group)
    {
        foreach (int seed in Enumerable.Range(40000, Seeds))
        {
            if (group)
            {
                var room = AtlasRooms.Generate(new RunRandom(seed), 1, new Decision.Venture(District.Foundry, true),
                    rank: 1, stage: 1, alarm: 0, known: new HashSet<SkillId>(), tactical: true);
                Assert.Equal(2, room.Enemies.Count);
                Assert.Equal(10f, room.Enemies[0].Initiative);
                yield return (seed, room);
                continue;
            }

            foreach (var district in new[] { District.Observatory, District.Heart })
            {
                bool heart = district == District.Heart;
                var room = AtlasRooms.Generate(new RunRandom(seed), heart ? 10 : 3,
                    new Decision.Venture(district, !heart), rank: 1, stage: heart ? 1 : 3, alarm: 0,
                    known: new HashSet<SkillId>(), seals: heart ? 3 : 0, tactical: true);
                Assert.Equal(10f, Assert.Single(room.Enemies).Initiative);
                yield return (seed, room);
            }
        }
    }

    private static SkillId? Spell(Variant variant) => variant switch
    {
        Variant.Slow or Variant.Lingering => SkillId.Slow,
        Variant.HeavyAir => SkillId.HeavyAir,
        _ => null
    };

    private static Character Prepare(CharacterClassEnum kind, Build plan, Variant variant)
    {
        var hero = TrainingExamples.Veteran(kind);
        hero.Tactical = true;
        hero.GuardiansDefeated = 4;
        hero.ResistancePenalty = 3 * Dungeon.SealPenalty;
        Assert.True(hero.Specialize(plan.Path, Dungeon.CampaignDepth));
        foreach (var talent in plan.PathOrder!) Assert.True(hero.Train(talent));
        Talent[] talents = variant is Variant.Haste or Variant.Lingering
            ? [.. plan.Priorities[..16], Talent.Fleet, Talent.SteadyStride, Talent.LightStep,
                variant == Variant.Haste ? Talent.Haste : Talent.LingeringChill]
            : plan.Priorities;
        foreach (var talent in talents) Assert.True(hero.Learn(talent));
        Assert.Equal(0, hero.Points);
        Assert.Equal(0, hero.PathPoints);
        hero.Study(plan.Skills[2]);
        Assert.True(hero.SetSkill(2, plan.Skills[2]));
        Assert.Equal(plan.Skills, hero.Skills);
        foreach (var (support, skill) in plan.Links) Assert.True(hero.Link(support, skill));
        if (plan.Aura != Aura.None) Assert.True(hero.ActiveSet.Attune(plan.Aura));
        if (Spell(variant) is { } id)
        {
            Assert.True(Shopping.Shop.BuySkill(hero, id));
            Assert.True(hero.SetSkill(3, id));
        }

        // Legal three-modifier rares. The boots have a spare suffix in the control.
        foreach (var slot in Enum.GetValues<ItemTypeEnum>().Append(ItemTypeEnum.Ring))
        {
            WeaponItemTypeEnum? weapon = slot == ItemTypeEnum.Weapon ? WeaponItemTypeEnum.TwoHanded : null;
            var suffix = slot switch
            {
                ItemTypeEnum.Helmet or ItemTypeEnum.Armor or ItemTypeEnum.Amulet => new Modifier(MagicResistance, 21, 1),
                ItemTypeEnum.Boots or ItemTypeEnum.Belt or ItemTypeEnum.Gloves => new Modifier(ChaosResistance, 21, 1),
                _ => new Modifier(CriticalChance, 7, 1)
            };
            var prefix = slot == ItemTypeEnum.Ring ? new Modifier(Affliction, 34, 1) : new Modifier(Life, 34, 1);
            var item = new Item(slot, weapon, ItemGenerator.LevelCap, ItemRate.Rare, [prefix, suffix, new(HitDamage, 20, 1)]);
            if (slot == ItemTypeEnum.Boots && variant == Variant.Boots)
                item = item.Add(new(ItemPropertyType.Initiative, 100, 1));
            if (slot == ItemTypeEnum.Boots && variant == Variant.Critical)
                item = item.Add(new(CriticalChance, 7, 1));
            Arena.Wear(hero, item);
        }
        return hero;
    }

    private bool Fight(Character hero, Variant variant, Dungeon room, int seed, Totals totals)
    {
        var battle = Combat.Open(hero, Battle.Begin(hero, room), seed);
        if (variant == Variant.Equal) Assert.Equal(10f, battle.HeroInitiative);
        totals.Fights++;
        int collapses = totals.Collapse;
        if (battle.Over) totals.OpeningDeaths++;
        else if (battle.Enemies.All(e => e.TurnsTaken == 0)) totals.First++;
        totals.Count(battle.OpeningEvents);
        while (!battle.Over)
        {
            var combat = new Combat(hero, battle, seed);
            var move = battle.HeroActions == 0 && Spell(variant) is { } id && combat.Blocked(Command.Attack(id)) == null
                ? Command.Attack(id)
                : Expedition.Move(hero, battle, seed, Strategy.Tactical, empower: true);
            var outcome = combat.Commit(move)!;
            totals.Count(outcome.Events);
            battle = outcome.Next;
        }
        if (totals.Collapse > collapses || battle.HeroActions == 0)
            output.WriteLine($"At {battle.Time}: {hero.Path} {string.Join('/', hero.Disciplines)} " +
                $"{variant} {seed} {room.Visit!.District} enemy life {battle.Enemies[0].Health}");
        totals.Hero += battle.HeroActions;
        totals.Foe += battle.Enemies[0].TurnsTaken;
        if (battle.Enemies.Count > 1) totals.Companion += battle.Enemies[1].TurnsTaken;
        totals.Time += battle.Time;
        if (battle.Won)
        {
            totals.Wins++;
            if (room.Visit!.District == District.Heart) totals.Heart++;
        }
        return battle.Won;
    }

    private sealed class Totals
    {
        public int Fights, First, OpeningDeaths, Hero, Foe, Time, Dealt, Taken, Hit, Stopped, Collapse, Slowed;
        public int Wins, Heart, Gained, Lost, Companion, Both;

        public void Count(IReadOnlyList<BattleEvent> events)
        {
            bool first = false, second = false;
            foreach (var e in events)
                switch (e.Kind)
                {
                    case EventKind.Ailment: Dealt += e.Amount; break;
                    case EventKind.WoundDamage: Taken += e.Amount; break;
                    case EventKind.Wave: Hit++; break;
                    case EventKind.WaveStopped: Stopped++; break;
                    case EventKind.Collapse: Collapse++; break;
                    case EventKind.Slowed:
                        Assert.InRange(e.Subject, 0, 1);
                        if (e.Subject == 0) first = true;
                        else second = true;
                        Slowed++;
                        break;
                }
            if (first && second) Both++;
        }
    }
}
