using static BossOfTheDungeons.Domain.Abilities.DamageType;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class EffectTests
{
    [Fact]
    public void ArmorAbsorbsALargerFractionOfSmallHitsAndIgnoresBleed()
    {
        var effects = new Effects();
        var protection = new Defense(120, 0, 0);
        int Damage(int raw) => DamageCalculation.Dealt(raw, PhysicalDamage, protection, effects);
        Assert.Equal(0, Damage(0));
        Assert.Equal(1, Damage(1));
        Assert.Equal(3, Damage(10)); // 2.5 rounds away from zero.
        Assert.Equal(77, Damage(100));
        Assert.Equal(10, DamageCalculation.Dealt(10, PhysicalDamage, protection, effects, periodic: true));
        Assert.True(effects.Apply(Status.Fracture, 0, 2));
        Assert.Equal(5, Damage(10));
        Assert.Equal(10, DamageCalculation.Dealt(10, PhysicalDamage, protection, effects, pierce: true));
    }

    [Theory]
    [InlineData(MagicalDamage, 25)]
    [InlineData(ChaosDamage, 120)]
    [InlineData(PhysicalDamage, 100)]
    public void ResistancesAreSeparateAndShockIsAppliedOnce(DamageType type, int expected)
    {
        var defense = new Defense(0, 110, -20);
        var effects = new Effects();
        Assert.Equal(expected, DamageCalculation.Dealt(100, type, defense, effects));
        effects.Apply(Status.Shock, 0, 3);
        Assert.Equal(DamageCalculation.Round(expected * 1.3), DamageCalculation.Dealt(100, type, defense, effects));
    }

    [Theory]
    [InlineData(Status.Burn)]
    [InlineData(Status.Bleed)]
    public void NonStackingDamageKeepsStrongerEffectAndRefreshesEqualPower(Status kind)
    {
        var effects = new Effects();
        Assert.True(effects.Apply(kind, 10, 3));
        effects.Time += Initiative.Tick;
        effects.Elapse();
        Assert.False(effects.Apply(kind, 9, 4));
        Assert.False(effects.Apply(kind, 10, 1));
        Assert.True(effects.Apply(kind, 10, 4));
        Assert.Equal(new Effect(kind, 10, 4) { NextAt = 2 * Initiative.Tick }, Assert.Single(effects.Active));
        Assert.True(effects.Apply(kind, 12, 1));
        Assert.Equal(12, effects.Damage(default));
        effects.Time += Initiative.Tick;
        effects.Elapse();
        Assert.Empty(effects.Active);
    }

    [Fact]
    public void PoisonReplacesOnlyTheWeakestRemainingDoseAndExpiresIndependently()
    {
        var effects = new Effects();
        effects.Apply(Status.Poison, 7, 1);
        for (int i = 1; i < Effects.PoisonCap; i++)
            effects.Apply(Status.Poison, 4, 2);
        Assert.False(effects.Apply(Status.Poison, 1, 3));
        Assert.True(effects.Apply(Status.Poison, 3, 3));
        Assert.Equal(23, effects.Damage(default));
        Assert.Equal(49, effects.Damage(default, remaining: true));
        effects.Time += Initiative.Tick;
        effects.Elapse();
        effects.Time += Initiative.Tick;
        effects.Elapse();
        Assert.Equal(new Effect(Status.Poison, 3, 1) { NextAt = 3 * Initiative.Tick }, Assert.Single(effects.Active));
        effects.Time += Initiative.Tick;
        effects.Elapse();
        Assert.Empty(effects.Active);
    }

    [Fact]
    public void ConsumingDamagePreservesFractureAndShockAndLeavesOriginalUntouched()
    {
        var effects = new Effects();
        foreach (var status in Enum.GetValues<Status>()) effects.Apply(status, 10, 2);
        var copy = effects.Copy();
        copy.ConsumeDamage();
        Assert.True(copy.Has(Status.Fracture));
        Assert.True(copy.Has(Status.Shock));
        Assert.Equal(0, copy.Damage(default));
        Assert.Equal(39, effects.Damage(default));
        copy.Cleanse();
        Assert.Empty(copy.Active);
        Assert.Equal(5, effects.Active.Count);
    }
}
