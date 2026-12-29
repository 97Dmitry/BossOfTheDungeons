using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Tests.Battles.TrainingExamples;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class UniqueCombatTests
{
    // Keep the same base, bonuses and drawbacks when disabling only the unique power.
    private static void Equip(Character hero, UniqueId id, bool enabled = true)
    {
        var item = Uniques.Get(id);
        Wear(hero, enabled ? item : item with { Rarity = ItemRate.Rare, Unique = UniqueId.None });
    }

    [Fact]
    public void SealChangesFireHitsAndAllPlayerBurnsButNotLightningOrIncomingFire()
    {
        var mage = Veteran(CharacterClassEnum.Mage);
        Assert.True(mage.Specialize(Ascendancy.Elementalist, 4));
        Equip(mage, UniqueId.AshSeal);
        var stats = mage.Stats();
        foreach (var id in new[] { SkillId.FireBall, SkillId.Crucible, SkillId.Cauterize })
            Assert.Equal(DamageType.ChaosDamage, SkillPlan.Build(mage, stats, id).Type);
        Assert.Equal(DamageType.ChaosDamage, SkillPlan.Preview(mage, stats, SkillId.Hook, [Support.Kindling]).Type);
        Assert.Equal(DamageType.MagicalDamage, SkillPlan.Build(mage, stats, SkillId.Storm).Type);
        Assert.Equal(DamageType.MagicalDamage, SkillPlan.Build(mage, stats, SkillId.Lance).Type);
        var before = Fight(mage, Foe(EnemyKind.Chimera));
        var storm = Face(mage, before, Command.Attack(SkillId.Storm), Move.Burn);
        Assert.Equal(DamageType.FireDamage, Assert.Single(storm.Next.Wounds.Active).Type);
        var burn = Assert.Single(storm.Next.Enemies[0].Effects.Active, e => e.Kind == Status.Burn);
        Assert.Equal(DamageType.ChaosDamage, burn.Type);
        Assert.True(mage.Inventory.Unequip(Slot.Amulet));
        Assert.Equal(DamageType.FireDamage, SkillPlan.Build(mage, mage.Stats(), SkillId.FireBall).Type);
        var normal = Play(mage, Fight(mage, Foe()), Command.Attack(SkillId.Storm));
        Assert.Equal(DamageType.FireDamage, Assert.Single(normal.Next.Enemies[0].Effects.Active, e => e.Kind == Status.Burn).Type);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SealUsesTheSameResistanceForTheReactionTickAndRemainingBurn(bool enabled)
    {
        var mage = Veteran(CharacterClassEnum.Mage);
        Equip(mage, UniqueId.AshSeal, enabled);
        mage.Study(SkillId.Harvest);
        Assert.True(mage.SetSkill(2, SkillId.Harvest));
        Assert.True(mage.Link(Support.OnGuard, SkillId.FireBall));
        var plan = SkillPlan.Build(mage, mage.Stats(), SkillId.FireBall);
        var enemy = Foe(life: 2000) with { Defense = new(0, 75, 0) };
        var fire = Play(mage, Fight(mage, enemy), Command.Guard);
        Assert.Contains(fire.Events, e => e.Kind == EventKind.Reaction);
        int expected = DamageCalculation.Round(plan.Power(Status.Burn) * (enabled ? 1 : .25));
        Assert.Equal(expected, Assert.Single(fire.Events, e => e.Kind == EventKind.Ailment).Amount);
        var harvest = Play(mage, fire.Next, Command.Attack(SkillId.Harvest));
        Assert.Equal(expected * 2, Assert.Single(harvest.Events, e => e.Kind == EventKind.Harvest).Amount);
        Assert.Empty(harvest.Next.Enemies[0].Effects.Active);
    }

    [Fact]
    public void WildfireTransfersTheWinningBurnWithItsDamageTypeAndPyreMark()
    {
        var mage = Veteran(CharacterClassEnum.Mage);
        Equip(mage, UniqueId.AshSeal);
        Assert.True(mage.Specialize(Ascendancy.Elementalist, 4));
        mage.GuardiansDefeated = 2;
        Assert.True(mage.Train(Discipline.Thunder));
        Assert.True(mage.Train(Discipline.Wildfire));
        foreach (var id in Talents.ShortestPath(Talent.Pyre, mage.Learned)) Assert.True(mage.Learn(id));
        var lit = Play(mage, Fight(mage, Foe(), Foe(life: 2000)), Command.Attack(SkillId.FireBall)).Next;
        lit.Enemies[0].Health = 1;
        lit.Enemies[1].Effects.Cleanse();
        var next = Play(mage, lit, Command.Attack(SkillId.Basic)).Next;
        var copy = Assert.Single(next.Enemies[1].Effects.Active);
        Assert.True(copy.Explosive);
        Assert.Equal(DamageType.ChaosDamage, copy.Type);
        Assert.Equal(Status.Burn, copy.Kind);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShieldShocksOnlyAttackersOnGuard(bool enabled)
    {
        var hero = Hero();
        Equip(hero, UniqueId.Reprisal, enabled);
        var state = Fight(hero, Foe(), Foe());
        var guard = Face(hero, state, Command.Guard, Move.Strike, Move.Block).Next;
        Assert.Equal(enabled, guard.Enemies[0].Effects.Has(Status.Shock));
        if (enabled) Assert.Equal(2, Assert.Single(guard.Enemies[0].Effects.Active).Turns);
        Assert.Empty(guard.Enemies[1].Effects.Active);
        Assert.Empty(Play(hero, state, Command.Attack(SkillId.Basic)).Next.Enemies[0].Effects.Active);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SpindleOpensEachFreshTargetButRespectsBrutality(bool enabled)
    {
        var hero = Veteran(CharacterClassEnum.Mage);
        Equip(hero, UniqueId.Spindle, enabled);
        var state = Fight(hero, Foe(), Foe(), Foe());
        state.Enemies[1].Health--;
        var command = Command.Attack(SkillId.Storm);
        var result = Play(hero, state, command).Next;
        foreach (int i in new[] { 0, 1, 2 })
        {
            Assert.Equal(enabled && i != 1, result.Enemies[i].Effects.Has(Status.Fracture));
            Assert.Equal(enabled && i != 1, result.Enemies[i].Effects.Has(Status.Bleed));
        }
        Assert.True(hero.Link(Support.Brutality, SkillId.Storm));
        Assert.All(Play(hero, state, command).Next.Enemies, e => Assert.Empty(e.Effects.Active));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReaperHarvestsOnlyTheOldBleedAndLeavesNewWounds(bool enabled)
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        Equip(hero, UniqueId.Reaper, enabled);
        Equip(hero, UniqueId.Spindle);
        var state = Fight(hero, Foe(life: 5000));
        state.Mana = 0;
        var wounds = state.Enemies[0].Effects;
        wounds.Apply(Status.Bleed, 2, 4);
        wounds.Apply(Status.Poison, 3, 2);
        wounds.Apply(Status.Burn, 4, 2);
        var turn = Play(hero, state, Command.Attack(SkillId.Basic));
        Assert.Equal(enabled ? 2 : 3, turn.Next.Mana);
        Assert.Equal(enabled ? 8 : 0, turn.Events.Where(e => e.Kind == EventKind.Harvest).Sum(e => e.Amount));
        var active = turn.Next.Enemies[0].Effects;
        Assert.True(active.Has(Status.Poison) && active.Has(Status.Burn));
        Assert.True(Assert.Single(active.Active, e => e.Kind == Status.Bleed).Power > 2);
        Assert.Equal(4, Assert.Single(wounds.Active, e => e.Kind == Status.Bleed).Turns);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MidnightRefundsAnExactSpendOnceButNotASurchargeOrLifePayment(bool enabled)
    {
        var hero = Veteran(CharacterClassEnum.Mage);
        Equip(hero, UniqueId.Midnight, enabled);
        var state = Fight(hero, Foe(EnemyKind.Keeper), Foe());
        state.Mana = 5;
        Assert.Equal(enabled ? 3 : 0, Play(hero, state, Command.Attack(SkillId.FireBall)).Next.Mana);
        Assert.Equal(0, Play(hero, state, Command.Interrupt(SkillId.Storm)).Next.Mana);
        Assert.True(hero.Link(Support.BloodPrice, SkillId.FireBall));
        state.Mana = 0;
        Assert.Equal(0, Play(hero, state, Command.Attack(SkillId.FireBall)).Next.Mana);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WindAshRemembersShockEvenWhenTheLastTickKillsTheCarrier(bool enabled)
    {
        var hero = Hero();
        Equip(hero, UniqueId.WindAsh, enabled);
        var state = Fight(hero, Foe(life: 4), Foe(), Foe());
        state.Enemies[0].Effects.Apply(Status.Shock, 0, 1);
        state.Enemies[0].Effects.Apply(Status.Poison, 5, 1);
        var turn = Play(hero, state, Command.Guard);
        Assert.Single(turn.Events, e => e.Kind == EventKind.Death);
        Assert.All(turn.Next.Enemies.Skip(1), e => Assert.Equal(enabled, e.Effects.Has(Status.Shock)));
        Assert.Equal(turn.Events, Play(hero, state, Command.Guard).Events);
    }
}
