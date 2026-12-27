using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Dungeons.Command;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class InterruptTests
{
    [Theory]
    [InlineData(EnemyKind.Keeper, 1, false, Move.Crush)]
    [InlineData(EnemyKind.Keeper, 0, true, Move.Slam)]
    [InlineData(EnemyKind.Widow, 2, false, Move.Feed)]
    [InlineData(EnemyKind.Kiln, 1, false, Move.Flare)]
    [InlineData(EnemyKind.Ringer, 2, false, Move.Toll)]
    public void InterruptSkipsOnlyTheAnnouncedResponseAndAdvancesThePattern(
        EnemyKind kind, int step, bool enraged, Move expected)
    {
        var hero = Hero();
        var enemy = Foe(kind, step: step) with { Enraged = enraged };
        var battle = Fight(hero, enemy);
        Assert.Equal(expected, enemy.Intent);
        var normal = Play(hero, battle, Attack(SkillId.SteelStrike));
        var turn = Play(hero, battle, Interrupt(SkillId.SteelStrike));
        Assert.Single(normal.Events, e => e.Kind == EventKind.EnemyStrike);
        Assert.Equal(normal.DamageTo(0), turn.DamageTo(0));
        Assert.Equal(normal.Next.Focus - Battle.InterruptCost, turn.Next.Focus);
        Assert.Equal(battle.Life, turn.Next.Life);
        Assert.True(turn.Next.InterruptSpent);
        Assert.Equal(0, Assert.Single(turn.Events, e => e.Kind == EventKind.Interrupted).Subject);
        Assert.DoesNotContain(turn.Events, e => e.Kind is EventKind.EnemyStrike or EventKind.EnemyHeal);
        Assert.Equal(normal.Next.Enemies[0].Intent, turn.Next.Enemies[0].Intent);
        Assert.Equal(step, enemy.Step);
        Assert.False(battle.InterruptSpent);
        Assert.Equal(turn.Events, Play(hero, battle, Interrupt(SkillId.SteelStrike)).Events);
    }

    [Fact]
    public void NoInterruptOnOrdinaryMonstersWeakMovesOrInvalidTargets()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(step: 2), Foe(EnemyKind.Keeper), Foe(EnemyKind.Kiln, life: 0, step: 1));
        var combat = new Combat(hero, battle, 1);
        foreach (int target in new[] { -1, 0, 1, 2, 3 })
        {
            Assert.False(battle.CanInterrupt(target));
            Assert.NotNull(combat.Blocked(Interrupt(SkillId.Basic, target)));
            Assert.Null(combat.Preview(Interrupt(SkillId.Basic, target)));
        }
        Assert.False(battle.InterruptSpent);
        Assert.Equal(hero.Stats().Focus, battle.Focus);
    }

    [Fact]
    public void ThePairSharesOneInterruptAndWoundsStillTick()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Keeper), Foe(EnemyKind.Widow, step: 2));
        battle.Wounds.Apply(Status.Poison, 3, 2);
        var next = Play(hero, battle, Interrupt(SkillId.Sunder, 1));
        Assert.True(next.DamageTo(0) > 0 && next.DamageTo(1) > 0);
        Assert.Equal(0, Assert.Single(next.Events, e => e.Kind == EventKind.EnemyStrike).Subject);
        Assert.Equal(1, Assert.Single(next.Events, e => e.Kind == EventKind.Interrupted).Subject);
        Assert.Single(next.Events, e => e.Kind == EventKind.WoundDamage);
        Assert.True(next.Next.Wounds.Has(Status.Fracture));
        Assert.Equal(Move.Crush, next.Next.Enemies[0].Intent);
        var drink = Play(hero, next.Next, Flask);
        Assert.True(drink.Next.InterruptSpent);
        Assert.Null(new Combat(hero, drink.Next, 17).Preview(Interrupt(SkillId.Basic, 0)));
        Assert.False(battle.InterruptSpent);
    }

    [Fact]
    public void InterruptIsPaidBeforeFocusRecoveryAndCannotUseTheLifeCostOfASkill()
    {
        var hero = Hero();
        hero.GainExperience(120);
        Assert.True(hero.Link(Support.BloodPrice, SkillId.SteelStrike));
        var battle = Fight(hero, Foe(EnemyKind.Keeper, step: 1));
        battle.Focus = Battle.InterruptCost - 1;
        var combat = new Combat(hero, battle, 1);
        Assert.Null(combat.Preview(Interrupt(SkillId.Basic)));
        Assert.Null(combat.Preview(Interrupt(SkillId.SteelStrike)));
        Assert.NotNull(combat.Preview(Attack(SkillId.SteelStrike)));
        battle.Focus++;
        var turn = Play(hero, battle, Interrupt(SkillId.SteelStrike));
        Assert.Equal(0, turn.Next.Focus);
        Assert.Equal(battle.Life - SkillPlan.Build(hero, combat.Stats, SkillId.SteelStrike).LifeCost, turn.Next.Life);
        Assert.Equal(hero.FocusGain, Play(hero, battle, Interrupt(SkillId.Basic)).Next.Focus);
    }

    [Fact]
    public void CrossingHalfHealthDoesNotCancelTheNextPhase()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Keeper, step: 1) with { Health = 251 });
        var next = Play(hero, battle, Interrupt(SkillId.Basic));
        Assert.Equal(EventKind.Interrupted, next.Events[^2].Kind);
        Assert.Equal(EventKind.Enrage, next.Events[^1].Kind);
        Assert.Equal(Move.Slam, next.Next.Enemies[0].Intent);
        Assert.False(next.Next.CanInterrupt(0));
        Assert.False(next.Next.Enemies[0].Effects.Has(Status.Fracture));
    }

    [Fact]
    public void PayingForAnInterruptCanLeaveTooLittleForSpark()
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        hero.GainExperience(2000);
        Assert.True(hero.Specialize(Ascendancy.Assassin, Dungeon.BossInterval));
        Assert.True(hero.Link(Support.OnCritical, SkillId.Harvest));
        var battle = Fight(hero, Foe(EnemyKind.Widow, step: 2));
        var normal = Play(hero, battle, Attack(SkillId.DoubleStrike));
        var turn = Play(hero, battle, Interrupt(SkillId.DoubleStrike));
        Assert.Single(normal.Events, e => e.Kind == EventKind.Reaction);
        Assert.Single(turn.Events, e => e.Kind == EventKind.ReactionMissed);
        Assert.Single(turn.Events, e => e.Kind == EventKind.Ailment);
        Assert.True(turn.Next.Enemies[0].Effects.Has(Status.Poison));
    }

    [Fact]
    public void DefeatReviewCanFindAnInterruptAfterAFreeFlask()
    {
        var hero = Hero();
        var before = Fight(hero, Foe(EnemyKind.Keeper, strength: 500, step: 1)) with { Guarded = true };
        before.Wounds.Apply(Status.Bleed, 300, 2);
        var command = Attack(SkillId.Basic);
        var fatal = Play(hero, before, command);
        Assert.Equal(0, fatal.Next.Life);
        var analysis = DefeatAnalysis.Analyze(hero, [new PlayedTurn(before, command, fatal)], 17);
        Assert.NotEmpty(analysis.Escapes);
        Assert.All(analysis.Escapes, line =>
        {
            Assert.NotNull(line.First.Flask);
            Assert.Equal(ActionKind.Interrupt, line.First.Move.Command.Kind);
            Assert.Equal(2, line.Outcome.Round);
        });
    }
}
