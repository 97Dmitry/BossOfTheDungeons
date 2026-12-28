using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public class GrimoireTests
{
    [Fact]
    public void OnlyGuardianWinsAddSkillsAndTheSecondOpensOneEmptySlot()
    {
        var run = EchoCheckpoint.Before(4);
        Assert.Empty(run.Hero.Trophies);
        var original = run.Hero.Skills.ToArray();
        foreach (var step in EchoCheckpoint.Through(5).Skip(run.History.Count).TakeWhile(d => d is Decision.Enter or Decision.Act))
            Assert.True(run.Play(step));
        var first = Assert.Single(run.Hero.Trophies);
        Assert.Equal(EnemyKind.Keeper, Skill.Get(first).Source);
        Assert.Equal(first, Assert.Single(run.LastRewards!.Trophies));
        Assert.Equal(original, run.Hero.Skills);
        Assert.Equal(3, run.Hero.SkillSlots);
        var second = EchoCheckpoint.Before(9);
        Assert.Equal(2, second.Hero.Trophies.Count);
        Assert.Equal(4, second.Hero.SkillSlots);
        Assert.Equal(3, second.Hero.Skills.Count);
        Assert.True(second.Play(new Decision.SetSkill(3, first)));
    }

    [Fact]
    public void TwinGatesGiveOneNewSkillPerGuardian()
    {
        var run = new Expedition(CharacterClassEnum.Warrior, 100, Strategy.Tactical, Build.For(Ascendancy.Berserker)).Play();
        Assert.Equal(CampaignState.Completed, run.State);
        Assert.Equal(8, run.Hero.Trophies.Count);
        Assert.Equal(2, run.LastRewards!.Trophies.Length);
        Assert.All(run.Hero.Trophies.GroupBy(id => Skill.Get(id).Source), group => Assert.Equal(2, group.Count()));
        Assert.Equal(19, Skill.Available(20).Count());
    }

    [Fact]
    public void AGuardianHasThreeDistinctDropsAndCanRunOut()
    {
        var kinds = new[] { EnemyKind.Keeper, EnemyKind.Widow, EnemyKind.Kiln, EnemyKind.Ringer };
        foreach (var kind in kinds)
        {
            var known = new HashSet<SkillId>();
            var seen = new HashSet<SkillId>();
            for (int seed = 0; seed < 32; seed++)
                seen.Add(Grimoire.Roll(kind, known, new RunRandom(seed).For(StreamId.Grimoire))!.Value);
            Assert.Equal(3, seen.Count);
            for (int i = 0; i < 3; i++)
            {
                var next = Grimoire.Roll(kind, known, new RunRandom(42).For(StreamId.Grimoire))!.Value;
                Assert.True(known.Add(next));
                Assert.Equal(kind, Skill.Get(next).Source);
            }
            Assert.Null(Grimoire.Roll(kind, known, new RunRandom(42).For(StreamId.Grimoire)));
        }
    }

    [Fact]
    public void AFacetIsOptionalLocalToOneSetAndRemovedOnReplacement()
    {
        var run = Campaign.Start("Яр", CharacterClassEnum.Warrior, 42);
        var id = SkillId.SteelStrike;
        var (a, b) = Facets.For(id);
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
        Assert.True(run.Play(new Decision.SetSkill(0, SkillId.FireBall)));
        Assert.Equal(Facet.None, run.Hero.ActiveSet.FacetOf(id));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.Shape(id, Facet.None)));
        Assert.Equal(Facet.None, run.Hero.ActiveSet.FacetOf(id));
    }
}
