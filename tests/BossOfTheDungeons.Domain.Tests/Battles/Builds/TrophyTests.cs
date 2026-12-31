using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class TrophyTests
{
    private static Character Equipped(SkillId skill, params Support[] links)
    {
        var hero = Hero();
        hero.GainExperience(5000);
        hero.Study(skill);
        Assert.True(hero.SetSkill(0, skill));
        foreach (var link in links) Assert.True(hero.Link(link, skill));
        return hero;
    }

    [Fact]
    public void ShieldIsGrantedOnceEvenWithFanAndEcho()
    {
        var hero = Hero(CharacterClassEnum.Mage);
        hero.GainExperience(5000);
        hero.Study(SkillId.Bulwark);
        Assert.True(hero.SetSkill(0, SkillId.Bulwark));
        Assert.True(hero.Link(Support.Fan, SkillId.Bulwark));
        Assert.True(hero.Link(Support.Echo, SkillId.Bulwark));
        var state = Fight(hero, Foe(), Foe());
        var turn = Play(hero, state, Command.Attack(SkillId.Bulwark));
        Assert.Equal(4, turn.Events.Count(e => e.Kind == EventKind.Strike));
        Assert.Equal(hero.Stats().Life * 12 / 100, Assert.Single(turn.Events, e => e.Kind == EventKind.Barrier).Amount);
        Assert.Equal(hero.Stats().Barrier, state.Barrier);
    }

    [Fact]
    public void RamBypassesBlockAndPiercesFracturedArmour()
    {
        var hero = Equipped(SkillId.Ram);
        var plain = Fight(hero, Foe());
        var blocked = Fight(hero, Foe(blocking: true) with { Defense = new Defense(300, 0, 0) });
        var attack = Command.Attack(SkillId.Ram);
        Assert.True(Play(hero, plain, attack).DamageTo(0) > Play(hero, blocked, attack).DamageTo(0));
        blocked.Enemies[0].Effects.Apply(Status.Fracture, 0, 3);
        Assert.Equal(Play(hero, plain, attack).DamageTo(0), Play(hero, blocked, attack).DamageTo(0));
    }

    [Fact]
    public void FettersRetaliateAgainstEachEnemyAfterGuard()
    {
        var hero = Equipped(SkillId.Fetters);
        var state = Fight(hero, Foe(), Foe());
        var command = Command.Attack(SkillId.Fetters);
        var normal = Play(hero, state, command);
        var strong = Play(hero, state with { Guarded = true }, command);
        Assert.True(strong.DamageTo(1) > normal.DamageTo(1));
        Assert.All(strong.Next.Enemies, e => Assert.True(e.Effects.Has(Status.Fracture)));
    }

    [Fact]
    public void NeedlesApplyThreeIndependentPoisonsWithExtendedDuration()
    {
        var hero = Equipped(SkillId.Needles);
        Assert.False(hero.Link(Support.Echo, SkillId.Needles));
        Assert.True(hero.ActiveSet.Shape(SkillId.Needles, Facet.Tenacity));
        var turn = Play(hero, Fight(hero, Foe()), Command.Attack(SkillId.Needles));
        Assert.Equal(3, turn.Next.Enemies[0].Effects.Active.Count);
        Assert.All(turn.Next.Enemies[0].Effects.Active, e => Assert.Equal(new Effect(Status.Poison, e.Power, 3) { NextAt = 2 * Initiative.Tick }, e));
    }

    [Fact]
    public void BloodlettingOnlyLeechesOnPoisonedTargets()
    {
        var hero = Equipped(SkillId.Bloodletting, Support.Fan);
        var battle = Fight(hero, Foe(), Foe());
        battle.Life /= 2;
        battle.Enemies[1].Effects.Apply(Status.Poison, 1, 2);
        var turn = Play(hero, battle, Command.Attack(SkillId.Bloodletting));
        var second = Assert.Single(turn.Events, e => e.Kind == EventKind.Strike && e.Subject == 1);
        Assert.Equal(DamageCalculation.Round(second.Amount * .32), Assert.Single(turn.Events, e => e.Kind == EventKind.Leech).Amount);
    }

    [Fact]
    public void WebExtendsOnceBeforeDecayAndRespectsTheCeiling()
    {
        var hero = Equipped(SkillId.Web, Support.Echo);
        var battle = Fight(hero, Foe());
        var effects = battle.Enemies[0].Effects;
        effects.Apply(Status.Burn, 3, 1);
        effects.Apply(Status.Poison, 3, 5);
        effects.Apply(Status.Shock, 0, 1);
        var turn = Play(hero, battle, Command.Attack(SkillId.Web));
        Assert.Equal(1, Assert.Single(turn.Events, e => e.Kind == EventKind.Extend).Amount);
        Assert.Equal([1, 4], turn.Next.Enemies[0].Effects.Active.Select(e => e.Turns));
    }

    [Theory]
    [InlineData(SkillId.Crucible, Status.Burn)]
    [InlineData(SkillId.Sparks, Status.Bleed)]
    public void TheRequiredAilmentRaisesTheFirstKilnHitByOverHalf(SkillId id, Status condition)
    {
        var hero = Equipped(id);
        var state = Fight(hero, Foe());
        int FirstHit(Forecast turn) => turn.Events.First(e => e.Kind == EventKind.Strike).Amount;
        int baseline = FirstHit(Play(hero, state, Command.Attack(id)));
        state.Enemies[0].Effects.Apply(condition, 1, 3);
        var turn = Play(hero, state, Command.Attack(id));
        Assert.True(FirstHit(turn) > baseline * 1.5);
        Assert.Equal(id == SkillId.Sparks, turn.Next.Enemies[0].Effects.Has(condition));
    }

    [Fact]
    public void CauterizeClearsOldPoisonButNotTheResponse()
    {
        var hero = Equipped(SkillId.Cauterize, Support.Echo);
        var state = Fight(hero, Foe(EnemyKind.Viper));
        state.Wounds.Apply(Status.Poison, 8, 3);
        state.Wounds.Apply(Status.Poison, 9, 3);
        var turn = Face(hero, state, Command.Attack(SkillId.Cauterize), Move.Poison);
        Assert.Equal(2, Assert.Single(turn.Events, e => e.Kind == EventKind.Cleanse).Amount);
        Assert.Equal(Status.Poison, Assert.Single(turn.Next.Wounds.Active).Kind);
        Assert.Equal(2, state.Wounds.Active.Count);
    }

    [Fact]
    public void OvertoneIgnoresResonanceButRetainsTheLastType()
    {
        var hero = Equipped(SkillId.Overtone);
        var state = Fight(hero, Foe(EnemyKind.Ringer));
        var cmd = Command.Attack(SkillId.Overtone);
        int full = Play(hero, state, cmd).DamageTo(0);
        state.Enemies[0].Resonance = DamageType.ChaosDamage;
        var turn = Play(hero, state, cmd);
        Assert.Equal(full, turn.DamageTo(0));
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Resonance);
        Assert.Equal(DamageType.ChaosDamage, turn.Next.Enemies[0].Resonance);
    }

    [Fact]
    public void VespersRefundOnceAndOnlyOnPriorShock()
    {
        var hero = Equipped(SkillId.Vespers, Support.Echo);
        var state = Fight(hero, Foe(), Foe());
        var cmd = Command.Attack(SkillId.Vespers);
        int plain = Play(hero, state, cmd).Next.Mana;
        foreach (var enemy in state.Enemies) enemy.Effects.Apply(Status.Shock, 0, 3);
        Assert.Equal(plain + 2, Play(hero, state, cmd).Next.Mana);
    }

    [Fact]
    public void RequiemDoesNotGainADamageBonusHalfwayThroughAnAreaAttack()
    {
        var hero = Equipped(SkillId.Requiem, Support.Fan);
        var cmd = Command.Attack(SkillId.Requiem);
        var paired = Play(hero, Fight(hero, Foe(life: 1), Foe()), cmd);
        var bothAlive = Play(hero, Fight(hero, Foe(), Foe()), cmd);
        Assert.Equal(bothAlive.DamageTo(1), paired.DamageTo(1));
        Assert.True(Play(hero, Fight(hero, Foe()), cmd).DamageTo(0) > paired.DamageTo(0));
        Assert.True(Play(hero, Fight(hero, Foe()), cmd).DamageTo(0) > bothAlive.DamageTo(0));
    }
}
