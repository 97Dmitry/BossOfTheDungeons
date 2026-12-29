using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class KeystoneTests
{
    private static Character Trained(CharacterClassEnum kind, params Talent[] talents)
    {
        var hero = TrainingExamples.Veteran(kind);
        foreach (var talent in talents) Assert.True(hero.Learn(talent), talent.ToString());
        return hero;
    }

    [Fact]
    public void EveryClassCanTakeEitherForkButNeitherSetCanBypassTheChoice()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var fork in new[] { FractureIgnition, VenomFocus })
                foreach (var final in new[] { MagicToFire, BurnToPoison })
                {
                    var hero = TrainingExamples.Veteran(kind);
                    var stats = hero.Stats();
                    Assert.True(hero.Learn(WeaponSparks));
                    Assert.Equal(stats.Added with { Magic = stats.Added.Magic + 1, Fire = stats.Added.Fire + 1 }, hero.Stats().Added);
                    Assert.True(hero.Learn(PotentWounds));
                    Assert.Equal(stats.DotBonus + 10, hero.Stats().DotBonus);
                    Assert.False(hero.Learn(final));
                    Assert.True(hero.Learn(fork));
                    Assert.True(hero.Learn(final));
                    for (int set = 0; set < 2; set++)
                    {
                        Assert.False(hero.Learn(fork == VenomFocus ? FractureIgnition : VenomFocus));
                        Assert.False(hero.Learn(final == MagicToFire ? BurnToPoison : MagicToFire));
                        var plan = SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall);
                        Assert.Equal(final == MagicToFire, plan.MagicToFire);
                        Assert.Equal(final == BurnToPoison, plan.BurnToPoison);
                        Assert.True(hero.SwitchSkills());
                    }
                    hero.Gold = hero.RefundCost;
                    Assert.True(hero.Refund());
                    Assert.Equal(hero.Level, hero.Points);
                    Assert.Equal(stats, hero.Stats());
                }
    }

    [Fact]
    public void ConversionsAddEachBonusOnceAndDiscountEachSourceOnce()
    {
        var hero = Trained(CharacterClassEnum.Mage, WeaponSparks, PotentWounds, VenomFocus, MagicToFire);
        Wear(hero, new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.OneHanded, 1, ItemRate.Rare,
            [new(ItemPropertyType.AddedFire, 3)]));
        var stats = hero.Stats() with { Power = 19, Intelligence = 0 };
        var parts = DamageParts.Build(stats, DamageType.MagicalDamage, 1, false, true, false, 1);
        Assert.Equal(new DamageParts(0, 0, 0, 24, 0), parts);
        var plan = SkillPlan.Build(hero, stats, SkillId.Storm);
        Assert.Equal(DamageType.FireDamage, plan.Type);
        Assert.Equal(18, plan.Hit);
        Assert.Equal(18, (plan with { Parts = parts }).HitPower(false));
        Assert.Equal([Status.Shock], plan.Inflicts(hero));

        foreach (var t in new[] { Spark, HotCore, FireWick, Arc, Scholar, Capacitor }) Assert.True(hero.Learn(t));
        Wear(hero, new Item(ItemTypeEnum.Ring, null, 1, ItemRate.Rare,
            [new(ItemPropertyType.ChaosDamage, 30), new(ItemPropertyType.AddedHoly, 4)]));
        Wear(hero, Uniques.Get(UniqueId.AshSeal));
        stats = hero.Stats();
        var converted = SkillPlan.Preview(hero, stats, SkillId.Sunder, [Support.Kindling]);
        int basis = stats.BaseDamage(DamageType.PhysicalDamage);
        Assert.Equal(DamageType.ChaosDamage, converted.Type);
        Assert.Equal(2, converted.Cost);
        Assert.Equal(DamageCalculation.Round((basis * 1.5 + 3 * 1.72 + 6 * 1.5) * 1.15), converted.Parts.Chaos);
        Assert.Equal(DamageCalculation.Round(4 * 1.15), converted.Parts.Holy);
        Assert.Equal(converted.Hit, converted.Parts.Holy + converted.Parts.Chaos);
        Assert.Equal(DamageType.ChaosDamage, SkillPlan.Build(hero, stats, SkillId.Storm).Type);
    }

    [Fact]
    public void BurningAndFractureAreCheckedBeforeEachHitIncludingAutomaticAttacks()
    {
        var hero = Trained(CharacterClassEnum.Mage, WeaponSparks, PotentWounds, FractureIgnition, MagicToFire);
        Assert.True(hero.Link(Support.Echo, SkillId.FireBall));
        Assert.True(hero.Link(Support.OnGuard, SkillId.FireBall));
        var plan = SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall);
        var foe = Foe();
        foe.Effects.Apply(Status.Burn, 1, 3);
        var fight = Fight(hero, Foe(), foe);
        var forecast = Enumerable.Range(0, 100).Select(seed => Play(hero, fight, Command.Guard, seed))
            .First(t => !t.Events.Any(e => e.Critical));
        var hits = forecast.Events.Where(e => e.Kind == EventKind.Strike).Select(e => e.Amount);
        int hot = plan.HitPower(true);
        Assert.Equal([plan.HitPower(false), hot, hot, hot], hits);
        Assert.False(fight.Enemies[0].Effects.Has(Status.Burn));
        Assert.Single(forecast.Events, e => e.Kind == EventKind.Reaction);

        var warrior = Trained(CharacterClassEnum.Warrior, WeaponSparks, PotentWounds, FractureIgnition);
        var command = Command.Attack(SkillId.Sunder);
        var opening = Fight(warrior, Foe());
        Assert.False(Play(warrior, opening, command).Next.Enemies[0].Effects.Has(Status.Burn));
        Assert.True(warrior.Link(Support.Echo, command.Skill));
        var second = Play(warrior, opening, command);
        Assert.Single(second.Events, e => e.Kind == EventKind.Afflicted && e.Status == Status.Burn);
        Assert.True(second.Next.Enemies[0].Effects.Has(Status.Burn));
    }

    [Fact]
    public void RingerRemembersTheConvertedPrimaryTypeAndResistsOnlyThatPart()
    {
        var hero = Trained(CharacterClassEnum.Mage, WeaponSparks, PotentWounds, VenomFocus, MagicToFire);
        var fight = Fight(hero, Foe(EnemyKind.Ringer, 3000));
        var first = Play(hero, fight, Command.Attack(SkillId.Storm));
        Assert.Equal(DamageType.FireDamage, first.Next.Enemies[0].Resonance);
        var second = Play(hero, first.Next, Command.Attack(SkillId.FireBall));
        Assert.Single(second.Events, e => e.Kind == EventKind.Resonance);
        Assert.Equal(second.Events, Play(hero, first.Next, Command.Attack(SkillId.FireBall)).Events);
    }

    [Fact]
    public void OnlyExistingPoisonOnThePrimaryTargetPaysOncePerActivationAfterThePrice()
    {
        var hero = Trained(CharacterClassEnum.Warrior, WeaponSparks, PotentWounds, VenomFocus);
        Assert.True(hero.Link(Support.Echo, SkillId.Sunder));
        var foe = Foe();
        foe.Effects.Apply(Status.Poison, 4, 3);
        var fight = Fight(hero, Foe(), foe);
        fight.Mana = 4;
        var command = Command.Attack(SkillId.Sunder, 1);
        Assert.Null(new Combat(hero, fight, 17).Preview(command));
        fight.Mana++;
        Assert.Equal(0, Play(hero, fight, command with { Target = 0 }).Next.Mana);
        var turn = Play(hero, fight, command);
        Assert.Equal(1, turn.Next.Mana);
        Assert.Equal(4, turn.Events.Count(e => e.Kind == EventKind.Strike));
        Assert.Equal(1, Assert.Single(turn.Events, e => e.Kind == EventKind.Mana).Amount);
        fight.Mana = 0;
        Assert.Equal(hero.ManaGain, Play(hero, fight, Command.Attack(SkillId.Basic, 1)).Next.Mana);
        Assert.True(hero.Link(Support.OnGuard, SkillId.SteelStrike));
        var poisoned = Fight(hero, foe);
        poisoned.Mana = 1;
        Assert.Equal(1, Play(hero, poisoned, Command.Guard).Next.Mana);
    }

    [Fact]
    public void ARefundCanFundTheReactionWhichInTurnCanEarnItsOwnRefund()
    {
        var hero = Trained(CharacterClassEnum.Warrior, WeaponSparks, PotentWounds, VenomFocus);
        Assert.True(hero.Link(Support.OnKill, SkillId.Sunder));
        var first = Foe(life: 1);
        var second = Foe();
        foreach (var enemy in new[] { first, second }) enemy.Effects.Apply(Status.Poison, 1, 3);
        var fight = Fight(hero, first, second);
        fight.Mana = 6;
        var turn = Play(hero, fight, Command.Attack(SkillId.SteelStrike));
        Assert.Equal(1, turn.Next.Mana);
        Assert.Equal([EventKind.Mana, EventKind.Reaction, EventKind.Mana],
            turn.Events.Where(e => e.Kind is EventKind.Mana or EventKind.Reaction).Select(e => e.Kind));
    }

    [Fact]
    public void PoisonReplacesOnlyTheFinalBurnAfterReciprocalEffectsWithoutStartingANewChain()
    {
        var hero = Trained(CharacterClassEnum.Mage, WeaponSparks, PotentWounds, FractureIgnition,
            Blight, Venom, Corrosion);
        Assert.True(hero.Specialize(Ascendancy.Elementalist, 4));
        Wear(hero, Uniques.Get(UniqueId.AshSeal));
        var before = SkillPlan.Preview(hero, hero.Stats(), SkillId.FireBall, [Support.OnGuard]);
        Assert.True(hero.Learn(BurnToPoison));
        var plan = SkillPlan.Preview(hero, hero.Stats(), SkillId.FireBall, [Support.OnGuard]);
        Assert.Equal(before.AilmentBase, plan.AilmentBase);
        Assert.True(plan.Hit < before.Hit);
        Assert.Equal([Status.Shock, Status.Poison], plan.Inflicts(hero, fractured: true));
        Assert.Equal([Status.Shock, Status.Poison], SkillPlan.Build(hero, hero.Stats(), SkillId.Storm).Inflicts(hero));
        Assert.Empty(SkillPlan.Preview(hero, hero.Stats(), SkillId.FireBall, [Support.Brutality]).Inflicts(hero));
        var plague = SkillPlan.Build(hero, hero.Stats(), SkillId.Plague);
        Assert.Equal([Status.Shock, Status.Fracture, Status.Poison, Status.Poison, Status.Poison],
            plague.Inflicts(hero, fractured: true));
    }

    [Fact]
    public void ConvertedDosesRespectCapacityAndLeaveExistingBurnForHarvest()
    {
        var hero = Trained(CharacterClassEnum.Shadow, WeaponSparks, PotentWounds, FractureIgnition, BurnToPoison);
        hero.Study(SkillId.Plague);
        Assert.True(hero.SetSkill(2, SkillId.Plague));
        var foe = Foe(life: 9000);
        foe.Effects.Apply(Status.Fracture, 0, 3);
        foe.Effects.Apply(Status.Burn, 7, 3);
        for (int i = 0; i < Effects.PoisonCap; i++) foe.Effects.Apply(Status.Poison, 100, 3);
        var full = Fight(hero, foe);
        var turn = Play(hero, full, Command.Attack(SkillId.Plague));
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Afflicted && e.Status == Status.Poison);
        var wounds = turn.Next.Enemies[0].Effects;
        Assert.Equal(Effects.PoisonCap, wounds.Active.Count(e => e.Kind == Status.Poison && e.Power == 100));
        Assert.True(wounds.Has(Status.Burn));
        var harvest = Play(hero, turn.Next, Command.Attack(SkillId.Harvest));
        Assert.Equal((600 + 7) * 2, Assert.Single(harvest.Events, e => e.Kind == EventKind.Harvest).Amount);
        Assert.DoesNotContain(harvest.Next.Enemies[0].Effects.Active, e => e.Damaging);
    }
}
