using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public class GrimoireTests
{
    [Fact]
    public void EveryClassStartsWithTwoSkillsAndCanBuyEveryOtherOrdinarySkill()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var run = Campaign.Start("Лис", kind, 37);
            var hero = run.Hero;
            var opening = hero.Skills.ToArray();
            Assert.Equal(2, opening.Length);
            hero.GainExperience(10000);
            Assert.Equal(opening.Order(), Enum.GetValues<SkillId>().Where(hero.Knows));
            Assert.Equal(3, hero.SkillSlots);
            Assert.False(run.Play(new Decision.BuySkill((SkillId)900)));
            Assert.False(run.Play(new Decision.BuySkill(SkillId.Basic)));
            Assert.False(run.Play(new Decision.BuySkill(opening[0])));
            foreach (var id in Grimoire.All) Assert.False(run.Play(new Decision.BuySkill(id)));
            Assert.Empty(run.History);
            foreach (var id in Skill.Ordinary.Except(opening))
            {
                hero.Gold = 29;
                Assert.False(run.Play(new Decision.BuySkill(id)));
                Assert.Equal(29, hero.Gold);
                Assert.False(run.Play(new Decision.SetSkill(0, id)));
                hero.Gold = 60;
                Assert.True(run.Play(new Decision.BuySkill(id)));
                Assert.False(run.Play(new Decision.BuySkill(id)));
                Assert.Equal(30, hero.Gold);
                Assert.True(hero.Knows(id));
            }
            Assert.Equal(19, run.History.Count);
            Assert.Empty(hero.Trophies);
            Assert.Equal(opening, hero.Skills);
            Assert.True(run.Play(new Decision.SwitchSkills()));
            Assert.True(run.Play(new Decision.SetSkill(2, SkillId.Drain)));
            Assert.Equal(opening, hero.ReserveSet!.Skills);
        }
    }

    [Fact]
    public void FourthSlotDependsOnlyOnClearingTheEighthFloor()
    {
        var run = EchoCheckpoint.Before(8);
        foreach (var id in Grimoire.All) run.Hero.Study(id);
        Assert.Equal(3, run.Hero.SkillSlots);
        foreach (var action in EchoCheckpoint.Through(9).Skip(run.History.Count))
            Assert.True(run.Play(action));
        Assert.Equal(4, run.Hero.SkillSlots);
        Assert.Equal(3, run.Hero.Skills.Count);
        Assert.Empty(run.LastRewards!.Trophies);
        Assert.True(run.Play(new Decision.SetSkill(3, SkillId.Bulwark)));
    }

    [Fact]
    public void EachSourceHasFiniteDistinctPagesAndCanMiss()
    {
        var known = new HashSet<SkillId>();
        foreach (var kind in Enum.GetValues<EnemyKind>())
        {
            var pages = Grimoire.Pages(kind);
            Assert.NotEmpty(pages);
            Assert.Distinct(pages);
            Assert.All(pages, id => Assert.Contains(id, Grimoire.All));
            if (Bestiary.Get(kind).Boss)
                Assert.Equal(kind is EnemyKind.Kiln or EnemyKind.Widow or EnemyKind.Smelter or EnemyKind.Gardener ? 4 : 3, pages.Length);
            var foe = Battles.Arena.Foe(kind);
            var room = new Dungeon(16, Route.Boss, [], [foe, foe]);
            var results = Enumerable.Range(0, 500).Select(s => Grimoire.Roll(new RunRandom(s), room, known)).ToArray();
            Assert.Contains(results, r => r.Length == 0);
            Assert.All(results, r => Assert.Distinct(r));
            Assert.Equal(pages.Order(), results.SelectMany(r => r).Distinct().Order());
            Assert.All(Enumerable.Range(0, 20), s =>
                Assert.Empty(Grimoire.Roll(new RunRandom(s), room, pages.ToHashSet())));
        }
        Assert.Equal(14, Grimoire.All.Length);
        Assert.All(Grimoire.All, id => Assert.Contains(Grimoire.Sources(id), k => !Bestiary.Get(k).Boss));
    }

    [Fact]
    public void AFacetIsOptionalLocalToOneSetAndRemovedOnReplacement()
    {
        var run = Campaign.Start("Яр", CharacterClassEnum.Warrior, 42);
        var id = SkillId.SteelStrike;
        var facets = Facets.For(id);
        var (a, b) = (facets[0], facets[1]);
        Assert.NotEqual(a, b);
        Assert.False(run.Play(new Decision.Shape(id, a)));
        run.Hero.GainExperience(1000);
        Assert.False(run.Play(new Decision.SetSkill(0, SkillId.Needles)));
        Assert.False(run.Play(new Decision.Shape(id, (Facet)999)));
        Assert.Empty(run.History);
        Assert.True(run.Play(new Decision.Shape(id, a)));
        Assert.False(run.Play(new Decision.Shape(id, a)));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.Equal(a, run.Hero.ActiveSet.FacetOf(id));
        Assert.True(run.Play(new Decision.Shape(id, b)));
        Assert.Equal(a, run.Hero.ReserveSet!.FacetOf(id));
        Assert.Equal(b, SkillPlan.Build(run.Hero, run.Hero.Stats(), id).Facet);
        Assert.True(run.Play(new Decision.BuySkill(SkillId.FireBall)));
        Assert.True(run.Play(new Decision.SetSkill(0, SkillId.FireBall)));
        Assert.Equal(Facet.None, run.Hero.ActiveSet.FacetOf(id));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.Shape(id, Facet.None)));
        Assert.Equal(Facet.None, run.Hero.ActiveSet.FacetOf(id));
    }

    [Theory]
    [InlineData(SkillId.EmberWard, EnemyKind.Chimera, EnemyKind.Kiln, EnemyKind.Smelter)]
    [InlineData(SkillId.DistillVenom, EnemyKind.Viper, EnemyKind.Widow, EnemyKind.Gardener)]
    public void LastMissingPageCanOnlyDropOnceAndOnlyFromItsThreeSources(SkillId id,
        EnemyKind ordinary, EnemyKind keeper, EnemyKind ruler)
    {
        var known = Grimoire.All.Where(page => page != id).ToHashSet();
        EnemyKind[] sources = [ordinary, keeper, ruler];
        Assert.Equal(sources.Order(), Grimoire.Sources(id).Order());
        foreach (var kind in sources)
        {
            Assert.Equal(id, Grimoire.Pages(kind)[^1]);
            var foe = Battles.Arena.Foe(kind);
            var pair = new Dungeon(16, Route.Boss, [], [foe, foe]);
            var rolls = Enumerable.Range(0, 256).Select(seed => Grimoire.Roll(new(seed), pair, known)).ToArray();
            Assert.Contains(rolls, roll => roll.Length == 1);
            Assert.All(rolls.Where(roll => !roll.IsEmpty), roll => Assert.Equal(id, Assert.Single(roll)));
        }
    }
}
