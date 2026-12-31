using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Command;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class InterruptTests
{
    [Theory]
    [InlineData(EnemyKind.Keeper, false, Move.Crush)]
    [InlineData(EnemyKind.Keeper, true, Move.Slam)]
    [InlineData(EnemyKind.Widow, false, Move.Feed)]
    [InlineData(EnemyKind.Kiln, false, Move.Flare)]
    [InlineData(EnemyKind.Ringer, false, Move.Toll)]
    public void InterruptCancelsAHeavyMoveAndConsumesTheSameEnergy(
        EnemyKind kind, bool enraged, Move expected)
    {
        var hero = Hero();
        var enemy = Foe(kind) with { Enraged = enraged };
        var battle = Fight(hero, enemy);
        var normal = Face(hero, battle, Attack(SkillId.SteelStrike), expected);
        var turn = Face(hero, battle, Interrupt(SkillId.SteelStrike), expected);
        Assert.Single(normal.Events, e => e.Kind == EventKind.EnemyStrike);
        Assert.Equal(normal.DamageTo(0), turn.DamageTo(0));
        Assert.Equal(normal.Next.Mana - Battle.InterruptCost, turn.Next.Mana);
        Assert.Equal(battle.Life, turn.Next.Life);
        Assert.True(turn.Next.InterruptSpent);
        Assert.Equal(0, Assert.Single(turn.Events, e => e.Kind == EventKind.Interrupted).Subject);
        Assert.DoesNotContain(turn.Events, e => e.Kind is EventKind.EnemyStrike or EventKind.EnemyHeal);
        Assert.Equal(normal.Next.Enemies[0].Energy, turn.Next.Enemies[0].Energy);
        Assert.Equal(0, enemy.TurnsTaken);
        Assert.False(battle.InterruptSpent);
        Assert.Equal(turn.Events, Face(hero, battle, Interrupt(SkillId.SteelStrike), expected).Events);
    }

    [Fact]
    public void NoInterruptOnOrdinaryMonstersOrInvalidTargets()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(), Foe(EnemyKind.Keeper), Foe(EnemyKind.Kiln, life: 0));
        var combat = new Combat(hero, battle, 1);
        foreach (int target in new[] { -1, 0, 2, 3 })
        {
            Assert.False(battle.CanInterrupt(target));
            Assert.NotNull(combat.Blocked(Interrupt(SkillId.Basic, target)));
            Assert.Null(combat.Preview(Interrupt(SkillId.Basic, target)));
        }
        Assert.False(battle.InterruptSpent);
        Assert.Equal(hero.Stats().Mana, battle.Mana);
    }

    [Fact]
    public void ThePairSharesOneInterruptAndWoundsStillTick()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Keeper), Foe(EnemyKind.Widow));
        battle.Wounds.Apply(Status.Poison, 3, 2);
        var next = Face(hero, battle, Interrupt(SkillId.Sunder, 1), Move.Fracture, Move.Feed);
        Assert.True(next.DamageTo(0) > 0 && next.DamageTo(1) > 0);
        Assert.Equal(0, Assert.Single(next.Events, e => e.Kind == EventKind.EnemyStrike).Subject);
        Assert.Equal(1, Assert.Single(next.Events, e => e.Kind == EventKind.Interrupted).Subject);
        Assert.Single(next.Events, e => e.Kind == EventKind.WoundDamage);
        Assert.True(next.Next.Wounds.Has(Status.Fracture));
        var drink = Play(hero, next.Next, Flask);
        Assert.True(drink.Next.InterruptSpent);
        Assert.Null(new Combat(hero, drink.Next, 17).Preview(Interrupt(SkillId.Basic, 0)));
        Assert.False(battle.InterruptSpent);
    }

    [Fact]
    public void InterruptIsPaidBeforeManaRecoveryAndCannotUseTheLifeCostOfASkill()
    {
        var hero = Hero();
        hero.GainExperience(120);
        Assert.True(hero.Link(Support.BloodPrice, SkillId.SteelStrike));
        var battle = Fight(hero, Foe(EnemyKind.Keeper));
        battle.Mana = Battle.InterruptCost - 1;
        var combat = new Combat(hero, battle, 1);
        Assert.Null(combat.Preview(Interrupt(SkillId.Basic)));
        Assert.Null(combat.Preview(Interrupt(SkillId.SteelStrike)));
        Assert.NotNull(combat.Preview(Attack(SkillId.SteelStrike)));
        battle.Mana++;
        var turn = Play(hero, battle, Interrupt(SkillId.SteelStrike));
        Assert.Equal(0, turn.Next.Mana);
        Assert.Equal(battle.Life - SkillPlan.Build(hero, combat.Stats, SkillId.SteelStrike).LifeCost, turn.Next.Life);
        Assert.Equal(hero.ManaGain, Play(hero, battle, Interrupt(SkillId.Basic)).Next.Mana);
    }

    [Fact]
    public void InterruptingAtHalfHealthStillAdvancesTheGuardianPhase()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(EnemyKind.Keeper) with { Health = 251 });
        var next = Face(hero, battle, Interrupt(SkillId.Basic), Move.Crush);
        Assert.Equal(EventKind.Interrupted, next.Events[^2].Kind);
        Assert.Equal(EventKind.Enrage, next.Events[^1].Kind);
        Assert.Contains(Move.Slam, next.Next.Enemies[0].Pattern);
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
        var battle = Fight(hero, Foe(EnemyKind.Widow));
        var normal = Face(hero, battle, Attack(SkillId.DoubleStrike), Move.Feed);
        var turn = Face(hero, battle, Interrupt(SkillId.DoubleStrike), Move.Feed);
        Assert.Single(normal.Events, e => e.Kind == EventKind.Reaction);
        Assert.Single(turn.Events, e => e.Kind == EventKind.ReactionMissed);
        Assert.Contains(turn.Events, e => e.Kind == EventKind.Afflicted && e.Status == Status.Poison);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Ailment);
        Assert.True(turn.Next.Enemies[0].Effects.Has(Status.Poison));
    }

    [Fact]
    public void AfterAFreeFlaskTheHeroCanStillInterrupt()
    {
        var hero = Hero();
        var before = Fight(hero, Foe(EnemyKind.Keeper, strength: 500)) with { Guarded = true };
        before.Wounds.Apply(Status.Bleed, 300, 2);
        var command = Attack(SkillId.Basic);
        var fatal = Play(hero, before, command);
        Assert.Equal(0, fatal.Next.Life);
        var drink = Play(hero, before, Flask);
        var saved = Face(hero, drink.Next, Interrupt(SkillId.Basic), Move.Crush);
        Assert.True(saved.Next.InterruptSpent);
        Assert.True(saved.Next.Life > 0);
    }
}
