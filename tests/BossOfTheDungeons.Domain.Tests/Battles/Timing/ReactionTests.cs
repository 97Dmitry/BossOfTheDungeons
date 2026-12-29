using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Command;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class ReactionTests
{
    [Theory]
    [InlineData(Support.OnGuard, 6)]
    [InlineData(Support.OnCritical, 9)]
    [InlineData(Support.OnKill, 12)]
    public void ReactionsUnlockGraduallyAndCannotSpendLife(Support support, int level)
    {
        const SkillId skill = SkillId.Sunder;
        var hero = Hero();
        while (hero.Level < level - 1) hero.GainExperience(hero.NextLevel);
        Assert.False(hero.Link(support, skill));
        hero.GainExperience(hero.NextLevel);
        Assert.True(hero.Link(support, skill));
        Assert.False(hero.Link(Support.BloodPrice, skill));
        Assert.True(hero.Unlink(support));
        Assert.True(hero.Link(Support.BloodPrice, skill));
        Assert.False(hero.Link(support, skill));
    }

    [Fact]
    public void GuardGainsManaBeforeReactionAndKeepsItsProtection()
    {
        var hero = Hero();
        hero.GainExperience(500);
        Assert.True(hero.Link(Support.OnGuard, SkillId.Sunder));
        var battle = Fight(hero, Foe(EnemyKind.Viper), Foe());
        battle.Mana = 0;
        var turn = Play(hero, battle, Guard);
        Assert.Equal(EventKind.Guard, turn.Events[0].Kind);
        Assert.Equal(new BattleEvent(EventKind.Reaction, 0, 3, Skill: SkillId.Sunder), turn.Events[1]);
        Assert.All(turn.Next.Enemies, e => Assert.True(e.Effects.Has(Status.Fracture)));
        Assert.Equal(0, turn.Next.Mana);
        Assert.Empty(turn.Next.Wounds.Active);
        Assert.True(turn.Next.Guarded);
        Assert.Equal(2, turn.Next.Round);
        Assert.Equal(1, battle.Round);
        Assert.Equal(turn.Events, Play(hero, battle, Guard).Events);
    }

    [Fact]
    public void AutomaticAndManualActivationsUseTheSameReducedPower()
    {
        var hero = Hero();
        hero.GainExperience(500);
        var normal = SkillPlan.Build(hero, hero.Stats(), SkillId.SteelStrike);
        Assert.True(hero.Link(Support.OnGuard, SkillId.SteelStrike));
        var linked = SkillPlan.Build(hero, hero.Stats(), SkillId.SteelStrike);
        Assert.True(linked.Hit < normal.Hit);
        Assert.True(linked.Power(Status.Bleed) < normal.Power(Status.Bleed));
        var battle = Fight(hero, Foe());
        var automatic = Play(hero, battle, Guard);
        var manual = Play(hero, battle, Attack(SkillId.SteelStrike));
        Assert.Equal(manual.DamageTo(0), automatic.DamageTo(0));
        Assert.Equal(manual.Next.Mana, automatic.Next.Mana);
    }

    [Fact]
    public void TooLittleManaSkipsTheWholeReaction()
    {
        var hero = Hero();
        hero.GainExperience(500);
        Assert.True(hero.Link(Support.OnGuard, SkillId.SteelStrike));
        var battle = Fight(hero, Foe());
        battle.Mana = 0;
        var turn = Play(hero, battle, Guard);
        Assert.Equal(4, Assert.Single(turn.Events, e => e.Kind == EventKind.ReactionMissed).Amount);
        Assert.Equal(hero.GuardManaGain, turn.Next.Mana);
        Assert.Equal(0, turn.DamageTo(0));
    }

    private static Character Assassin()
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        hero.GainExperience(2000);
        Assert.True(hero.Specialize(Ascendancy.Assassin, Dungeon.BossInterval));
        Assert.True(hero.Link(Support.OnCritical, SkillId.Harvest));
        return hero;
    }

    [Fact]
    public void CriticalDoubleStrikeCanHarvestItsPoisonBeforeTheFirstTick()
    {
        var hero = Assassin();
        var battle = Fight(hero, Foe(), Foe());
        var turn = Play(hero, battle, Attack(SkillId.DoubleStrike, 1));
        Assert.True(turn.Events[0].Critical);
        Assert.Equal(new BattleEvent(EventKind.Reaction, 1, 3, Skill: SkillId.Harvest),
            Assert.Single(turn.Events, e => e.Kind == EventKind.Reaction));
        Assert.Single(turn.Events, e => e.Kind == EventKind.Harvest);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Ailment);
        Assert.Empty(turn.Next.Enemies[1].Effects.Active);
        Assert.Equal(0, turn.DamageTo(0));
        Assert.Equal(0, turn.Next.Mana);
    }

    [Fact]
    public void KillingCriticalPrefersPursuitAndCannotChainFromItsOwnKill()
    {
        var hero = Assassin();
        Assert.True(hero.Link(Support.OnKill, SkillId.DoubleStrike));
        var battle = Fight(hero, Foe(life: 1), Foe(life: 1), Foe());
        var turn = Play(hero, battle, Attack(SkillId.Basic));
        var reaction = Assert.Single(turn.Events, e => e.Kind == EventKind.Reaction);
        Assert.Equal(SkillId.DoubleStrike, reaction.Skill);
        Assert.Equal(1, reaction.Subject);
        Assert.Equal(2, turn.Events.Count(e => e.Kind == EventKind.Death));
        Assert.Equal(0, turn.DamageTo(2));
    }

    [Fact]
    public void ReactionCannotTriggerItselfAndNeverChargesForADeadTarget()
    {
        var hero = Assassin();
        var manual = Play(hero, Fight(hero, Foe()), Attack(SkillId.Harvest));
        Assert.True(manual.Events[0].Critical);
        Assert.DoesNotContain(manual.Events, e => e.Kind == EventKind.Reaction);
        var win = Play(hero, Fight(hero, Foe(life: 1)), Attack(SkillId.Basic));
        Assert.True(win.Next.Won);
        Assert.Equal(hero.Stats().Mana, win.Next.Mana);
        Assert.DoesNotContain(win.Events, e => e.Kind == EventKind.Reaction);
    }

    [Fact]
    public void APeriodicKillCannotTriggerPursuitLaterInTheRound()
    {
        var hero = Hero();
        hero.GainExperience(2000);
        Assert.True(hero.Link(Support.OnKill, SkillId.SteelStrike));
        Assert.False(hero.Link(Support.OnCritical, SkillId.SteelStrike));
        var weak = Foe(life: 2);
        weak.Effects.Apply(Status.Poison, 5, 1);
        var turn = Play(hero, Fight(hero, weak, Foe()), Attack(SkillId.Basic, 1));
        Assert.False(turn.Next.Enemies[0].Alive);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Reaction);
    }
}
