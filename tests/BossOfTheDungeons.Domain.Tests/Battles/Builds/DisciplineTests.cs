using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class DisciplineTests
{
    private static Character Trained(Ascendancy path, Discipline root, Discipline upgrade)
    {
        var hero = Hero(Enum.GetValues<CharacterClassEnum>().Single(c => Talents.Paths(c).Contains(path)));
        Assert.True(hero.Specialize(path, 4));
        hero.GuardiansDefeated = 2;
        Assert.True(hero.Train(root));
        Assert.True(hero.Train(upgrade));
        return hero;
    }

    private static int First(Forecast result) => result.Events.First(e => e.Kind == EventKind.Strike).Amount;

    [Fact]
    public void BerserkerBuildsBleedThenLeechesAndCanReplaceItWithBloodScaling()
    {
        var hero = Trained(Ascendancy.Berserker, Discipline.Rend, Discipline.Feast);
        var state = Fight(hero, Foe());
        state.Life = 80;
        var hit = Command.Attack(SkillId.Basic);
        var first = Play(hero, state, hit);
        Assert.DoesNotContain(first.Events, e => e.Kind == EventKind.Leech);
        Assert.True(first.Next.Enemies[0].Effects.Has(Status.Bleed));
        Assert.Contains(Play(hero, first.Next, hit).Events, e => e.Kind == EventKind.Leech);
        var paid = Trained(Ascendancy.Berserker, Discipline.BloodOath, Discipline.LastWall);
        var skill = SkillId.SteelStrike;
        Assert.True(SkillPlan.Preview(paid, paid.Stats(), skill, [Support.BloodPrice]).Hit >
            SkillPlan.Preview(paid, paid.Stats(), skill, []).Hit);
        state.Life = 50;
        Assert.Equal(12, Play(paid, state, hit).Events.Single(e => e.Kind == EventKind.Barrier).Amount);
        Assert.DoesNotContain(Play(paid, state, Command.Attack(skill)).Events, e => e.Kind == EventKind.Barrier);
    }

    [Fact]
    public void ShieldBreakPrecedesWatchAndCounterAffectsOnlyTheNextManualHit()
    {
        var hero = Trained(Ascendancy.Guardian, Discipline.ShieldBash, Discipline.Counter);
        hero.GainExperience(1000);
        Assert.True(hero.Link(Support.OnGuard, SkillId.SteelStrike));
        var unarmed = Play(hero, Fight(hero, Foe()), Command.Guard);
        Assert.DoesNotContain(unarmed.Events, e => e.Status == Status.Fracture);
        hero.Inventory.Backpack.Add(new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.Shield, 1, ItemRate.Common, []));
        Assert.True(hero.Inventory.Equip(0, Slot.Weapon2));
        var guard = Play(hero, Fight(hero, Foe(), Foe()), Command.Guard);
        Assert.Equal(2, guard.Events.TakeWhile(e => e.Kind != EventKind.Reaction).Count(e => e.Status == Status.Fracture));
        var basic = Command.Attack(SkillId.Basic);
        int counter = First(Play(hero, guard.Next, basic));
        guard.Next.Guarded = false;
        Assert.True(counter > First(Play(hero, guard.Next, basic)));
    }

    [Fact]
    public void GuardianMirrorsOnlyRealDamageAndShelterComesBeforeTheHit()
    {
        var hero = Trained(Ascendancy.Guardian, Discipline.Shelter, Discipline.Mirror);
        var guard = Face(hero, Fight(hero, Foe(life: 5, strength: 50)), Command.Guard, Move.Strike);
        Assert.Equal([10, 1], guard.Events.Where(e => e.Kind == EventKind.Barrier).Select(e => e.Amount));
        Assert.True(guard.Next.Won);
    }

    [Fact]
    public void PenanceChecksDifferentEffectsBeforeAnAreaCastAndPaysOnce()
    {
        var hero = Trained(Ascendancy.Inquisitor, Discipline.Stigma, Discipline.Penance);
        Assert.Contains(Status.Bleed, SkillPlan.Preview(hero, hero.Stats(), SkillId.Storm, []).Inflicts(hero));
        var state = Fight(hero, Foe(), Foe());
        var cast = Command.Attack(SkillId.Sunder);
        foreach (var enemy in state.Enemies)
        {
            enemy.Effects.Apply(Status.Poison, 1, 3);
            enemy.Effects.Apply(Status.Poison, 1, 3);
        }
        var first = Play(hero, state, cast);
        Assert.DoesNotContain(first.Events, e => e.Kind == EventKind.Mana);
        Assert.Equal(2, Play(hero, first.Next, cast).Events.Single(e => e.Kind == EventKind.Mana).Amount);
        var verdict = Trained(Ascendancy.Inquisitor, Discipline.Judgment, Discipline.Verdict);
        Assert.Contains(Status.Shock, SkillPlan.Build(verdict, verdict.Stats(), SkillId.Sunder).Inflicts(verdict));
        Assert.True(First(Play(verdict, first.Next, cast)) > First(Play(hero, first.Next, cast)));
    }

    [Fact]
    public void ColdBloodFundsOnlyOneReactionEvenWhenAllTargetsCrit()
    {
        var hero = Trained(Ascendancy.Assassin, Discipline.Clarity, Discipline.Execute);
        hero.GainExperience(1000);
        Assert.True(hero.Link(Support.Fan, SkillId.DoubleStrike));
        Assert.True(hero.Link(Support.OnCritical, SkillId.Harvest));
        var state = Fight(hero, Foe(life: 3000), Foe(life: 3000));
        state.Mana = SkillPlan.Build(hero, hero.Stats(), SkillId.DoubleStrike).Cost +
            SkillPlan.Build(hero, hero.Stats(), SkillId.Harvest).Cost - 1;
        var result = Play(hero, state, Command.Attack(SkillId.DoubleStrike));
        Assert.True(result.Events.Count(e => e.Critical) >= 2);
        Assert.Single(result.Events, e => e.Kind == EventKind.Mana);
        Assert.Single(result.Events, e => e.Kind == EventKind.Reaction);
        Assert.False(SkillPlan.Build(hero, hero.Stats(), SkillId.DoubleStrike).Cull);
        Assert.True(SkillPlan.Build(hero, hero.Stats(), SkillId.Harvest).Cull);
    }

    [Fact]
    public void AssassinNeedsPoisonBeforeTheCriticalHitAndBrutalityPreventsBleeding()
    {
        var hero = Trained(Ascendancy.Assassin, Discipline.Incision, Discipline.Bounty);
        var state = Fight(hero, Foe());
        var hit = Command.Attack(SkillId.DoubleStrike);
        var clean = Play(hero, state, hit);
        Assert.True(clean.Next.Enemies[0].Effects.Has(Status.Bleed));
        state.Enemies[0].Effects.Apply(Status.Poison, 1, 2);
        Assert.True(First(Play(hero, state, hit)) > First(clean));
        Assert.Empty(SkillPlan.Preview(hero, hero.Stats(), hit.Skill, [Support.Brutality]).Inflicts(hero, critical: true));
    }

    [Fact]
    public void RaiderCanBuildAroundAlternationOrRepetition()
    {
        var hero = Trained(Ascendancy.Raider, Discipline.Weave, Discipline.Paired);
        var state = Fight(hero, Foe());
        var hit = Command.Attack(SkillId.DoubleStrike);
        int first = First(Play(hero, state, hit));
        state.LastAttack = SkillId.Basic;
        Assert.True(First(Play(hero, state, hit)) > first);
        state.LastAttack = hit.Skill;
        Assert.Equal(first, First(Play(hero, state, hit)));
        var blade = new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.OneHanded, 1, ItemRate.Common, []);
        Assert.Equal(45, HeroStats.Calculate(hero, [blade, blade]).CriticalMultiplier - hero.Stats().CriticalMultiplier);
        var cycle = Trained(Ascendancy.Raider, Discipline.Cycle, Discipline.Slipstream);
        state.BuffTurns = 1;
        var second = Play(cycle, state, hit);
        Assert.Equal(state.Mana - 2, second.Next.Mana);
        Assert.Equal(cycle.Stats().Life / 10, second.Events.Single(e => e.Kind == EventKind.Barrier).Amount);
    }

    [Fact]
    public void TricksterCanUseLingeringVenomOrConvertBarrierToDamage()
    {
        var hero = Trained(Ascendancy.Trickster, Discipline.Lingering, Discipline.VenomBlade);
        var poison = Play(hero, Fight(hero, Foe()), Command.Attack(SkillId.Basic));
        Assert.Equal(new[] { Status.Poison }, poison.Next.Enemies[0].Effects.Active.Select(e => e.Kind));
        Assert.Equal(4, poison.Next.Enemies[0].Effects.Active.Single().Turns);
        var shroud = Trained(Ascendancy.Trickster, Discipline.Erosion, Discipline.Shroud);
        var state = Fight(shroud, Foe());
        var harvest = Command.Attack(SkillId.Harvest);
        var first = Play(shroud, state, harvest);
        Assert.Contains(first.Events, e => e.Status == Status.Fracture);
        state.Barrier = 1;
        Assert.True(First(Play(shroud, state, harvest)) > First(first));
    }

    [Fact]
    public void WildfireCarriesOnlyTheRemainingBurnAndPrismIsOncePerCast()
    {
        var hero = Trained(Ascendancy.Elementalist, Discipline.Thunder, Discipline.Wildfire);
        var state = Fight(hero, Foe(life: 1), Foe());
        state.Enemies[0].Effects.Apply(Status.Burn, 7, 2);
        var result = Play(hero, state, Command.Attack(SkillId.Basic));
        Assert.Equal(new Effect(Status.Burn, 7, 1) { NextAt = 2 * Initiative.Tick }, Assert.Single(result.Next.Enemies[1].Effects.Active));
        var prism = Trained(Ascendancy.Elementalist, Discipline.Kindle, Discipline.Prism);
        var cast = Play(prism, Fight(prism, Foe(), Foe()), Command.Attack(SkillId.FireBall));
        Assert.Equal(4, cast.Events.Single(e => e.Kind == EventKind.Barrier).Amount);
        var storm = Command.Attack(SkillId.Basic);
        var shocked = Fight(hero, Foe());
        shocked.Enemies[0].Effects.Apply(Status.Shock, 0, 2);
        Assert.True(First(Play(hero, shocked, storm)) > First(Play(prism, shocked, storm)));
        Assert.Contains(Status.Burn, SkillPlan.Build(prism, prism.Stats(), SkillId.Basic).Inflicts(prism));
    }

    [Fact]
    public void NecromancerTakesOneTithePerDeathAndCombinesExplosionsBeforeMitigation()
    {
        var hero = Trained(Ascendancy.Necromancer, Discipline.Tithe, Discipline.Detonation);
        Wear(hero, Relic.Bell);
        var state = Fight(hero, Foe(life: 100), Foe(life: 10), Foe());
        state.Enemies[0].Health = 1;
        state.Mana = 0;
        var result = Play(hero, state, Command.Attack(SkillId.Basic));
        Assert.Equal(2, result.Events.Count(e => e.Kind == EventKind.Death));
        Assert.Equal([32, 3], result.Events.Where(e => e.Kind == EventKind.Explosion && e.Subject == 2).Select(e => e.Amount));
        Assert.Equal(2, result.Events.Count(e => e.Kind == EventKind.Mana));
        var drain = Trained(Ascendancy.Necromancer, Discipline.Infection, Discipline.SoulDrain);
        var wounded = Fight(drain, Foe());
        wounded.Life = 20;
        wounded.Enemies[0].Effects.Apply(Status.Poison, 1, 3);
        wounded.Enemies[0].Effects.Apply(Status.Poison, 1, 3);
        Assert.Contains(Play(drain, wounded, Command.Attack(SkillId.Basic)).Events, e => e.Kind == EventKind.Leech);
        Assert.Contains(Status.Poison, SkillPlan.Build(drain, drain.Stats(), SkillId.Basic).Inflicts(drain, critical: true));
    }

    [Fact]
    public void OccultistCanTradeDirectDamageForTimeOrSpendTheLastMana()
    {
        var longBurn = Trained(Ascendancy.Occultist, Discipline.Blight, Discipline.Torment);
        var steel = SkillPlan.Preview(longBurn, longBurn.Stats(), SkillId.SteelStrike, []);
        Assert.Contains(Status.Poison, steel.Inflicts(longBurn));
        Assert.Equal(5, steel.Duration);
        var hero = Trained(Ascendancy.Occultist, Discipline.BlackFlame, Discipline.Void);
        Assert.Contains(Status.Burn, SkillPlan.Preview(hero, hero.Stats(), SkillId.Plague, []).Inflicts(hero));
        var state = Fight(hero, Foe());
        var fire = Command.Attack(SkillId.FireBall);
        int normal = First(Play(hero, state, fire));
        state.Mana = Skill.Get(fire.Skill).Cost;
        Assert.True(First(Play(hero, state, fire)) > normal);
        Assert.True(SkillPlan.Build(longBurn, longBurn.Stats(), fire.Skill).Hit <
            SkillPlan.Build(hero, hero.Stats(), fire.Skill).Hit);
    }
}
