using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class SkillSetTests
{
    [Fact]
    public void ASecondSetIsCreatedOnlyOnTheFirstSuccessfulSwitchInCamp()
    {
        var run = Campaign.Start("Ключ", CharacterClassEnum.Warrior, 91);
        var hero = run.Hero;
        var first = hero.ActiveSet;
        while (hero.Level < SkillSet.UnlockLevel - 1) hero.GainExperience(hero.NextLevel);
        Assert.False(run.Play(new Decision.SwitchSkills()));
        Assert.Empty(run.History);
        Assert.Null(hero.ReserveSet);
        Assert.Same(first, hero.ActiveSet);

        hero.GainExperience(hero.NextLevel);
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.Equal(2, hero.ActiveSet.Number);
        Assert.Same(first, hero.ReserveSet);
        Assert.Equal(first.Skills, hero.ActiveSet.Skills);
        Assert.Equal(first.Links, hero.ActiveSet.Links);
        Assert.Throws<NotSupportedException>(() => ((IList<SkillId>)first.Skills).Clear());
        Assert.Throws<NotSupportedException>(() => ((IDictionary<Support, SkillId>)first.Links).Clear());

        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        Assert.False(run.Play(new Decision.SwitchSkills()));
        Assert.Equal(2, run.History.Count);
        Assert.Equal(2, hero.ActiveSet.Number);
        Assert.Same(first, hero.ReserveSet);
    }

    [Fact]
    public void MovingOrRemovingLinksNeverChangesTheOtherSet()
    {
        var run = Campaign.Start("Клинок", CharacterClassEnum.Warrior, 6);
        var hero = run.Hero;
        hero.GainExperience(200);
        Assert.True(run.Play(new Decision.Link(Support.Kindling, SkillId.Sunder)));
        Assert.True(run.Play(new Decision.Link(Support.Rot, SkillId.Sunder)));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        var second = hero.ActiveSet;
        Assert.True(run.Play(new Decision.Link(Support.Kindling, SkillId.SteelStrike)));
        Assert.Empty(second.Supports(SkillId.Sunder));
        Assert.True(run.Play(new Decision.BuySkill(SkillId.FireBall)));
        Assert.True(run.Play(new Decision.SetSkill(0, SkillId.FireBall)));
        Assert.Empty(second.Links);
        Assert.True(run.Play(new Decision.Link(Support.Thrift, SkillId.FireBall)));
        Assert.False(run.Play(new Decision.SetSkill(0, SkillId.Sunder)));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.Equal(1, hero.ActiveSet.Number);
        Assert.Equal(SkillId.SteelStrike, hero.Links[Support.Thrift]);
        Assert.Equal([Support.Kindling, Support.Rot], hero.Supports(SkillId.Sunder));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.Same(second, hero.ActiveSet);
        Assert.Equal(SkillId.FireBall, hero.Links[Support.Thrift]);
    }

    [Fact]
    public void OnlyTheActiveSetCanTriggerReactionsOrProvideAttacks()
    {
        var run = EchoCheckpoint.Before();
        Assert.True(run.Play(new Decision.BuySkill(SkillId.FireBall)));
        var hero = run.Hero;
        var before = (hero.Stats(), hero.Health, hero.Shards, hero.Gold);
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.SetSkill(1, SkillId.FireBall)));
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        var combat = new Combat(hero, run.Battle!, run.Seed);
        Assert.Null(combat.Preview(Command.Attack(SkillId.Sunder)));
        Assert.Null(combat.Blocked(Command.Attack(SkillId.FireBall)));
        Assert.DoesNotContain(combat.Preview(Command.Guard)!.Events,
            e => e.Kind is EventKind.Reaction or EventKind.ReactionMissed);
        Assert.Equal(SkillId.Sunder, hero.ReserveSet!.Links[Support.OnGuard]);
        Assert.Equal(before, (hero.Stats(), hero.Health, hero.Shards, hero.Gold));
    }
}
