using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Command;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class BossTests
{
    [Fact]
    public void CrossingHalfHealthDoesNotSilentlySwapTheAnnouncedMove()
    {
        var hero = Hero();
        var enemy = Foe(EnemyKind.Keeper) with { Health = 251 };
        var turn = Play(hero, Fight(hero, enemy), Attack(SkillId.Basic));
        var next = turn.Next.Enemies[0];
        Assert.True(turn.Next.Wounds.Has(Status.Fracture));
        Assert.True(next.Enraged);
        Assert.Equal(Move.Slam, next.Intent);
        Assert.Equal(EventKind.Enrage, turn.Events[^1].Kind);
        Assert.Equal(29, Intent.Read(next, turn.Next.Wounds).Power);
        var guarded = Play(hero, turn.Next, Guard);
        Assert.Equal(new Effect(Status.Fracture, 0, 2), Assert.Single(guarded.Next.Enemies[0].Effects.Active));
        Assert.DoesNotContain(guarded.Events, e => e.Kind == EventKind.Enrage);
    }

    [Fact]
    public void CleansingBeforeFeedingBreaksBothBonusDamageAndLifeSteal()
    {
        var hero = Hero();
        var widow = Foe(EnemyKind.Widow, step: 2) with { Health = 350 };
        var battle = Fight(hero, widow);
        battle.Wounds.Apply(Status.Poison, 3, 2);
        var bitten = Play(hero, battle, Attack(SkillId.Basic));
        var cleansed = Play(hero, Play(hero, battle, Flask).Next, Attack(SkillId.Basic));
        int Hit(Forecast result) => Assert.Single(result.Events, e => e.Kind == EventKind.EnemyStrike).Amount;
        Assert.True(Hit(bitten) > Hit(cleansed));
        Assert.Equal(Hit(bitten) / 2, Assert.Single(bitten.Events, e => e.Kind == EventKind.EnemyHeal).Amount);
        Assert.DoesNotContain(cleansed.Events, e => e.Kind == EventKind.EnemyHeal);
    }

    [Fact]
    public void BurningTheKilnAndBeingOnFireHaveIndependentCosts()
    {
        var hero = Hero(CharacterClassEnum.Mage);
        var kiln = Foe(EnemyKind.Kiln, step: 1);
        var state = Fight(hero, kiln);
        Assert.Equal(13, Intent.Read(kiln, state.Wounds).Power);
        state.Wounds.Apply(Status.Burn, 1, 2);
        Assert.Equal(26, Intent.Read(kiln, state.Wounds).Power);
        var turn = Play(hero, state, Attack(SkillId.FireBall));
        Assert.True(turn.Next.Enemies[0].Stoked);
        int damage = Assert.Single(turn.Events, e => e.Kind == EventKind.EnemyStrike).Amount;
        Assert.Equal(DamageCalculation.Dealt(36, DamageType.MagicalDamage, hero.Stats().Defense, state.Wounds), damage);
    }

    [Fact]
    public void ResonanceTracksWholeActionAndGuardClearsIt()
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        var ringer = Foe(EnemyKind.Ringer);
        var battle = Fight(hero, ringer);
        var doubleHit = Attack(SkillId.DoubleStrike);
        var first = Play(hero, battle, doubleHit);
        Assert.DoesNotContain(first.Events, e => e.Kind == EventKind.Resonance);
        Assert.Equal(DamageType.PhysicalDamage, first.Next.Enemies[0].Resonance);
        var repeated = Play(hero, first.Next, Attack(SkillId.Basic));
        Assert.Single(repeated.Events, e => e.Kind == EventKind.Resonance);
        var guard = Play(hero, first.Next, Guard);
        Assert.Null(guard.Next.Enemies[0].Resonance);
        Assert.DoesNotContain(Play(hero, guard.Next, doubleHit).Events, e => e.Kind == EventKind.Resonance);
        var swap = Play(hero, first.Next, Attack(SkillId.Harvest));
        Assert.Equal(DamageType.ChaosDamage, swap.Next.Enemies[0].Resonance);
    }
}
