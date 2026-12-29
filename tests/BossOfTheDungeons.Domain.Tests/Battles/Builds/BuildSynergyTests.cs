using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Tests.Battles.TrainingExamples;
using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class BuildSynergyTests
{
    [Theory]
    [InlineData(WeaponItemTypeEnum.OneHanded, 1.25)]
    [InlineData(WeaponItemTypeEnum.TwoHanded, 1.65)]
    public void GreatCutNeedsABleedAndRewardsAHeavyWeapon(WeaponItemTypeEnum weapon, double ratio)
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        Wear(hero, new Item(ItemTypeEnum.Weapon, weapon, 12, ItemRate.Common, []));
        foreach (var id in new[] { Temper, SawEdge, SteelGrip }) Assert.True(hero.Learn(id));
        int Hit(bool bleed)
        {
            var enemy = Foe(life: 5000);
            if (bleed) enemy.Effects.Apply(Status.Bleed, 10, 3);
            return Play(hero, Fight(hero, enemy), Command.Attack(SkillId.SteelStrike))
                .Events.Single(e => e.Kind == EventKind.Strike).Amount;
        }
        int first = Hit(false);
        Assert.Equal(first, Hit(true));
        Assert.True(hero.Learn(GreatCut));
        Assert.Equal(first, Hit(false));
        Assert.InRange(Math.Abs(Hit(true) - first * ratio), 0, 1.5);
    }

    [Fact]
    public void ShieldLineOnlyTurnsArmorIntoGuardBarrierWithAShield()
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        foreach (var id in new[] { IronFrame, Rivets, ShieldLine }) Assert.True(hero.Learn(id));
        int Guard() => Play(hero, Fight(hero, Foe(blocking: true)), Command.Guard).Next.Barrier;
        int baseBarrier = hero.Stats().Life * 9 / 100;
        Assert.Equal(baseBarrier, Guard());
        Wear(hero, new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.Shield, 14, ItemRate.Common, []));
        Assert.Equal(baseBarrier + hero.Stats().Defense.Armor / 5, Guard());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TrailStartsPoisonOnlyAfterSpecializationAndNeverConvertsBurnByItself(bool seal)
    {
        var hero = Veteran(CharacterClassEnum.Mage);
        if (seal) Wear(hero, Uniques.Get(UniqueId.AshSeal));
        foreach (var id in new[] { Spark, HotCore }) Assert.True(hero.Learn(id));
        SkillPlan Plan() => SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall);
        Assert.DoesNotContain(Status.Poison, Plan().Inflicts(hero));
        Assert.True(hero.Specialize(Ascendancy.Occultist, 4));
        Assert.Equal(seal, Plan().Inflicts(hero).Contains(Status.Poison));
        var before = Plan();
        var candidate = hero.PreviewLearning(FireTrail)!;
        var preview = SkillPlan.Build(candidate, candidate.Stats(), SkillId.FireBall);
        Assert.False(hero.Has(FireTrail));
        Assert.True(hero.Learn(FireTrail));
        Assert.Equal(preview, Plan());
        Assert.Equal(DamageType.ChaosDamage, Plan().Type);
        Assert.True(Plan().Hit < before.Hit);
        Assert.Equal(Skill.Get(SkillId.Storm).Type, SkillPlan.Build(hero, hero.Stats(), SkillId.Storm).Type);
        var wave = Play(hero, Fight(hero, Foe(), Foe()), Command.Attack(SkillId.FireBall));
        foreach (var foe in wave.Next.Enemies)
        {
            var burn = Assert.Single(foe.Effects.Active, e => e.Kind == Status.Burn);
            Assert.Equal(seal ? DamageType.ChaosDamage : DamageType.FireDamage, burn.Type);
            Assert.Single(foe.Effects.Active, e => e.Kind == Status.Poison);
        }
    }

    [Theory]
    [InlineData(false, false, 120)]
    [InlineData(false, true, 280)]
    [InlineData(true, false, 320)]
    [InlineData(true, true, 480)]
    public void BellAndPyreCanTurnTheLastTickIntoAVictory(bool bell, bool marked, int damage)
    {
        var hero = Veteran(CharacterClassEnum.Mage);
        Assert.True(hero.Specialize(Ascendancy.Necromancer, 4));
        hero.GuardiansDefeated = 3;
        Assert.True(hero.Train(Discipline.Infection));
        Assert.True(hero.Train(Discipline.Tithe));
        Assert.True(hero.Train(Discipline.Detonation));
        foreach (var id in new[] { Spark, HotCore, FireTrail, Pyre }) Assert.True(hero.Learn(id));
        Wear(hero, new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.TwoHanded, 10, ItemRate.Legendary,
            [], bell ? Relic.Bell : Relic.None));
        var target = Foe(life: 1000);
        target.Health = 1;
        target.Effects.Apply(Status.Burn, 1, 1, explosive: marked);
        var blast = Play(hero, Fight(hero, target, Foe(life: 1000)), Command.Guard);
        Assert.Equal(damage, Assert.Single(blast.Events, e => e.Kind == EventKind.Explosion).Amount);
        Assert.Equal(bell && marked, Play(hero, Fight(hero, target, Foe(life: 400)), Command.Guard).Next.Won);
        Assert.DoesNotContain(Play(hero, Fight(hero, target), Command.Guard).Events, e => e.Kind == EventKind.Explosion);
    }
}
