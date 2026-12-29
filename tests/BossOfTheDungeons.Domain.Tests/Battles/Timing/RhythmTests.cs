using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class RhythmTests
{
    [Fact]
    public void WarriorEarnsAtMostOneRageForIncomingHitsAndCanSaveTheCharge()
    {
        var hero = Hero();
        var state = Fight(hero, Foe(EnemyKind.Revenant), Foe(EnemyKind.Revenant), Foe(EnemyKind.Revenant));
        state.Barrier = 40;
        var first = Face(hero, state, Command.Guard, Move.Strike, Move.Strike, Move.Strike).Next;
        Assert.Equal(1, first.Charge);
        Assert.Equal(3, first.SinceLastAction.Count(e => e.Kind == EventKind.EnemyStrike));
        Assert.Equal(0, state.Charge);
        Assert.Null(new Combat(hero, first, 17).Preview(Command.Empower(SkillId.Basic)));
        var full = Play(hero, first, Command.Attack(SkillId.Basic)).Next;
        Assert.Equal(3, full.Charge);
        var later = Play(hero, full, Command.Guard).Next;
        Assert.Equal(3, later.Charge);
        var normal = Play(hero, later, Command.Attack(SkillId.SteelStrike));
        var rally = Play(hero, later, Command.Empower(SkillId.SteelStrike));
        Assert.True(rally.DamageTo(0) > normal.DamageTo(0));
        Assert.Equal(0, rally.Next.Charge);
        Assert.Equal(1, rally.Next.BuffTurns);
        Assert.Equal(normal.Next.Mana + 2, rally.Next.Mana);
        Assert.Null(new Combat(hero, rally.Next, 17).Preview(Command.Empower(SkillId.Basic)));
        var drink = Play(hero, rally.Next, Command.Flask).Next;
        Assert.Equal(1, drink.BuffTurns);
        var expired = Play(hero, drink, Command.Attack(SkillId.Basic)).Next;
        Assert.Equal(0, expired.BuffTurns);
        Assert.Equal(0, expired.Charge);
    }

    [Fact]
    public void MageCanPayFromTheSurgeAndCannotBypassTheManaCap()
    {
        var hero = Hero(CharacterClassEnum.Mage);
        var state = Fight(hero, Foe());
        var fire = Command.Attack(SkillId.FireBall);
        var first = Play(hero, state, fire).Next;
        int cost = state.Mana - first.Mana;
        Assert.Equal(cost, first.Charge);
        var full = Play(hero, first, fire).Next;
        Assert.True(full.CanEmpower(hero));
        full.Mana = cost - 3;
        Assert.Null(new Combat(hero, full, 17).Preview(fire));
        var activated = Play(hero, full, Command.Empower(SkillId.FireBall));
        Assert.Equal(1, activated.Next.Mana);
        Assert.Equal(cost - 3, full.Mana);
        Assert.Equal(6, full.Charge);
        full.Mana = hero.Stats().Mana;
        Assert.Equal(hero.Stats().Mana - cost + 1, Play(hero, full, Command.Empower(fire.Skill)).Next.Mana);
    }

    [Fact]
    public void ShadowChangesManualAttacksAndCanExploitTheFirstHitOfASeries()
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        var state = Fight(hero, Foe());
        var basic = Command.Attack(SkillId.Basic);
        var first = Play(hero, state, basic);
        Assert.Equal(first.Events.Any(e => e.Critical) ? 2 : 1, first.Next.Charge);
        var again = Play(hero, first.Next, basic);
        Assert.Equal(first.Next.Charge + (again.Events.Any(e => e.Critical) ? 1 : 0), again.Next.Charge);
        var full = Play(hero, again.Next, Command.Attack(SkillId.DoubleStrike)).Next;
        Assert.True(full.Charge > again.Next.Charge || again.Next.Charge == 3);
        state.Charge = 3;
        state.LastAttack = SkillId.Basic;
        var ordinary = Play(hero, state, Command.Attack(SkillId.DoubleStrike));
        var enhanced = Play(hero, state, Command.Empower(SkillId.DoubleStrike));
        Assert.Equal(ordinary.Events[0].Amount, enhanced.Events.First(e => e.Kind == EventKind.Strike).Amount);
        Assert.True(enhanced.DamageTo(0) > ordinary.DamageTo(0));
        Assert.Equal(ordinary.Next.Mana + 2, enhanced.Next.Mana);
    }
}
