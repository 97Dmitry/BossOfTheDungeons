using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Command;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class InfusionTests
{
    [Theory]
    [InlineData(Infusion.Rust, 4)]
    [InlineData(Infusion.Mirror, 8)]
    [InlineData(Infusion.Ash, 12)]
    [InlineData(Infusion.Chime, 16)]
    public void InfusionsUnlockAtGuardianFloorsAndReduceHealingUntilRemoved(Infusion id, int depth)
    {
        var hero = Hero();
        Assert.False(hero.Infuse(id, depth - 1));
        Assert.False(hero.Infuse((Infusion)500, depth));
        Assert.True(hero.Infuse(id, depth));
        Assert.False(hero.Infuse(id, depth));
        Assert.Equal(25, hero.FlaskPercent);
        Assert.True(hero.Infuse(Infusion.None, depth));
        Assert.Equal(40, hero.FlaskPercent);
    }

    [Fact]
    public void RustCanOpenAFightAtFullHealthWithoutConsumingAStoredRiposte()
    {
        var hero = Hero();
        Assert.True(hero.Infuse(Infusion.Rust, 4));
        var state = Fight(hero, Foe(), Foe(life: 0), Foe());
        state.Guarded = true;
        var turn = Play(hero, state, Flask);
        Assert.Equal([0, 2], turn.Events.Where(e => e.Kind == EventKind.Afflicted).Select(e => e.Subject));
        Assert.Equal(new Effect(Status.Fracture, 0, 3), Assert.Single(turn.Next.Enemies[0].Effects.Active));
        Assert.True(turn.Next.Guarded);
        Assert.Equal(state.Round, turn.Next.Round);
        Assert.Equal(state.Flasks - 1, turn.Next.Flasks);
        Assert.All(state.Enemies, enemy => Assert.Empty(enemy.Effects.Active));
        Assert.Null(new Combat(hero, turn.Next, 17).Preview(Flask));
        turn.Next.Drank = false;
        Assert.Null(new Combat(hero, turn.Next, 17).Preview(Flask));
    }

    [Fact]
    public void MirrorPreservesTheStrongerBurnAndPactRestoresManaInsteadOfLife()
    {
        var hero = Hero();
        hero.GainExperience(10_000);
        foreach (var id in new[] { Talent.Blood, Talent.Alchemy, Talent.Harvest, Talent.Pact })
            Assert.True(hero.Learn(id));
        Wear(hero, Relic.Ink);
        Assert.True(hero.Infuse(Infusion.Mirror, 8));
        var state = Fight(hero, Foe(), Foe());
        state.Mana -= 2;
        state.Life -= 30;
        state.Wounds.Apply(Status.Poison, 8, 1);
        state.Wounds.Apply(Status.Poison, 3, 3);
        state.Wounds.Apply(Status.Burn, 6, 2);
        state.Enemies[1].Effects.Apply(Status.Burn, 7, 1);
        var turn = Play(hero, state, Flask);
        Assert.Equal(state.Life, turn.Next.Life);
        Assert.Equal(hero.Stats().Mana, turn.Next.Mana);
        Assert.Equal(2, Assert.Single(turn.Events, e => e.Kind == EventKind.Mana).Amount);
        Assert.Equal(3, Assert.Single(turn.Events, e => e.Kind == EventKind.Cleanse).Amount);
        Assert.Empty(turn.Next.Wounds.Active);
        Assert.Equal(state.Wounds.Active, turn.Next.Enemies[0].Effects.Active);
        var other = turn.Next.Enemies[1].Effects.Active;
        Assert.Equal(3, other.Count);
        Assert.Contains(new Effect(Status.Burn, 7, 1), other);
        Assert.DoesNotContain(new Effect(Status.Burn, 6, 2), other);
    }

    [Fact]
    public void AshCountsRemainingMitigatedBurnDamageAndCoolsTheKiln()
    {
        var hero = Hero();
        Assert.True(hero.Infuse(Infusion.Ash, 12));
        var kiln = Foe(EnemyKind.Kiln) with { Defense = new Defense(0, 50, 0) };
        var state = Fight(hero, kiln, Foe());
        Assert.Null(new Combat(hero, state, 17).Preview(Flask));
        kiln.Effects.Apply(Status.Burn, 20, 2);
        kiln.Effects.Apply(Status.Shock, 0, 2);
        state.Enemies[1].Effects.Apply(Status.Burn, 8, 1);
        var turn = Play(hero, state, Flask);
        Assert.True(kiln.Stoked);
        Assert.False(turn.Next.Enemies[0].Stoked);
        Assert.True(turn.Next.Enemies[0].Effects.Has(Status.Shock));
        Assert.Equal(34, turn.Next.Barrier - state.Barrier);
        Assert.Equal(2, turn.Events.Count(e => e.Kind == EventKind.Extinguish));
    }

    [Fact]
    public void AshSharesTheBarrierLimitWithTransfusion()
    {
        var hero = Hero();
        hero.GainExperience(10_000);
        foreach (var id in new[] { Talent.Blood, Talent.Alchemy, Talent.Thirst, Talent.Transfusion })
            Assert.True(hero.Learn(id));
        Assert.True(hero.Infuse(Infusion.Ash, 12));
        var state = Fight(hero, Foe());
        state.Life -= 30;
        var power = hero.Stats().Life;
        Assert.Equal(power * 40 / 100, Play(hero, state, Flask).Next.Barrier);
        state.Enemies[0].Effects.Apply(Status.Burn, power, 3);
        var drink = Play(hero, state, Flask).Next;
        Assert.Equal(state.Life, drink.Life);
        Assert.Equal(power * 60 / 100, drink.Barrier);
    }

    [Fact]
    public void ChimeExtendsEachDamagingStackOnlyAndHonorsTheLimit()
    {
        var hero = Hero();
        Assert.True(hero.Infuse(Infusion.Chime, 16));
        var state = Fight(hero, Foe());
        var effects = state.Enemies[0].Effects;
        effects.Apply(Status.Shock, 0, 2);
        effects.Apply(Status.Fracture, 0, 1);
        effects.Apply(Status.Poison, 5, 5);
        Assert.Null(new Combat(hero, state, 17).Preview(Flask));
        effects.Apply(Status.Poison, 7, 4);
        effects.Apply(Status.Burn, 4, 2);
        effects.Apply(Status.Bleed, 2, 1);
        var turn = Play(hero, state, Flask);
        Assert.Equal([2, 1, 5, 5, 4, 3], turn.Next.Enemies[0].Effects.Active.Select(e => e.Turns));
        Assert.Equal(3, Assert.Single(turn.Events, e => e.Kind == EventKind.Extend).Amount);
    }
}
