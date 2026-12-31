using static BossOfTheDungeons.Domain.Abilities.SkillId;
using static BossOfTheDungeons.Domain.Battles.Status;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class WoundExchangeTests
{
    private static Character Equipped(SkillId id, params Support[] links)
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Mage);
        hero.Study(id);
        Assert.True(hero.SetSkill(2, id));
        foreach (var link in links) Assert.True(hero.Link(link, id));
        return hero;
    }

    private static Enemy Poisoned(int count)
    {
        var foe = Foe(life: 5000, blocking: true);
        for (int i = 0; i < count; i++) foe.Effects.Apply(Poison, i + 1, 3);
        return foe;
    }

    private static Forecast WithoutCrit(Character hero, Battle battle, Command command) =>
        Enumerable.Range(0, 100).Select(seed => Play(hero, battle, command, seed))
            .First(turn => !turn.Events.Any(e => e.Critical));

    [Fact]
    public void EmberWardConsumesOnlyTheSelectedBurnBeforeBothHitsAndRespectsBothBarrierLimits()
    {
        var hero = Equipped(EmberWard, Support.Fan, Support.Echo);
        var left = Foe(life: 3000);
        var right = Foe(life: 3000) with { Defense = new Defense(0, 75, 75) };
        left.Effects.Apply(Burn, 1, 3);
        right.Effects.Apply(Burn, 400, 4, explosive: true, chaosBurn: true);
        right.Effects.Apply(Shock, 0, 3);
        var battle = Fight(hero, left, right);
        var action = Command.Attack(EmberWard, 1);
        var turn = Play(hero, battle, action);
        int life = hero.Stats().Life;
        Assert.Equal(new BattleEvent(EventKind.WoundSpent, 1, life * 18 / 100, Burn, Skill: EmberWard),
            Assert.Single(turn.Events, e => e.Kind == EventKind.WoundSpent));
        Assert.Equal(4, turn.Events.Count(e => e.Kind == EventKind.Strike));
        Assert.Equal(2, Assert.Single(turn.Next.Enemies[0].Effects.Active).Turns);
        Assert.Equal(new Effect(Burn, 400, 2) { NextAt = 2 * Initiative.Tick, Explosive = true, ChaosBurn = true },
            Assert.Single(turn.Next.Enemies[1].Effects.Active, e => e.Kind == Burn));
        battle.Barrier = life / 2;
        var full = Play(hero, battle, action);
        Assert.Equal(0, Assert.Single(full.Events, e => e.Kind == EventKind.WoundSpent).Amount);
        Assert.Equal(2, Assert.Single(full.Next.Enemies[1].Effects.Active, e => e.Kind == Burn).Turns);
        Assert.Equal(4, Assert.Single(battle.Enemies[1].Effects.Active, e => e.Kind == Burn).Turns);
    }

    [Fact]
    public void TheLastBurnTurnIsGoneBeforeTheHitWhileAnUnspentTurnStillQualifiesAsHot()
    {
        var hero = Equipped(EmberWard, Support.Brutality);
        foreach (var talent in new[] { Talent.WeaponSparks, Talent.PotentWounds, Talent.VenomFocus, Talent.MagicToFire })
            Assert.True(hero.Learn(talent));
        var plan = SkillPlan.Build(hero, hero.Stats(), EmberWard);
        foreach (int turns in new[] { 0, 1, 2 })
        {
            var foe = Foe();
            foe.Effects.Apply(Burn, 7, turns);
            var turn = WithoutCrit(hero, Fight(hero, foe), Command.Attack(EmberWard));
            if (turns == 0) Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.WoundSpent);
            else Assert.Equal(7, Assert.Single(turn.Events, e => e.Kind == EventKind.WoundSpent).Amount);
            Assert.Equal(plan.HitPower(turns == 2), Assert.Single(turn.Events, e => e.Kind == EventKind.Strike).Amount);
            Assert.False(turn.Next.Enemies[0].Effects.Has(Burn));
        }
    }

    [Fact]
    public void TheReactionSpendsOnlyOnSuccessAndSharesTheTurnsBarrierBudget()
    {
        var hero = Equipped(EmberWard, Support.OnGuard);
        Wear(hero, Uniques.Get(UniqueId.EmberRing));
        Assert.True(hero.ActiveSet.Attune(Aura.Ward));
        var foe = Foe(life: 5000);
        foe.Effects.Apply(Burn, 500, 1);
        var state = Fight(hero, foe);
        state.Mana = 2;
        var missed = Play(hero, state, Command.Guard);
        Assert.Single(missed.Events, e => e.Kind == EventKind.ReactionMissed);
        Assert.DoesNotContain(missed.Events, e => e.Kind == EventKind.WoundSpent);
        Assert.Equal(1, Assert.Single(missed.Next.Enemies[0].Effects.Active).Turns);
        state.Mana++;
        var paid = Play(hero, state, Command.Guard);
        int life = hero.Stats().Life;
        Assert.Equal(life * Battle.BarrierPercentPerTurn / 100 - life * 8 / 100,
            Assert.Single(paid.Events, e => e.Kind == EventKind.WoundSpent).Amount);
        Assert.Single(paid.Events, e => e.Kind == EventKind.Ailment);
        Assert.False(paid.Next.Enemies[0].Effects.Has(Burn));
    }

    [Fact]
    public void DistillingRequiresTheFullCostAndTwoDosesAndRefundsAfterPaying()
    {
        var hero = Equipped(DistillVenom);
        var foe = Foe(blocking: true);
        foe.Effects.Apply(Poison, 3, 1);
        foe.Effects.Apply(Poison, 2, 2);
        foe.Effects.Apply(Poison, 5, 3);
        var battle = Fight(hero, foe);
        var action = Command.Attack(DistillVenom);
        battle.Mana = 3;
        Assert.Null(new Combat(hero, battle, 17).Preview(action));
        battle.Mana++;
        var turn = Play(hero, battle, action);
        Assert.Equal(3, turn.Next.Mana);
        Assert.Equal(3, Assert.Single(turn.Events, e => e.Kind == EventKind.WoundSpent).Amount);
        Assert.Equal(new Effect(Poison, 5, 2) { NextAt = 2 * Initiative.Tick }, Assert.Single(turn.Next.Enemies[0].Effects.Active));
        Assert.Equal(3, battle.Enemies[0].Effects.Active.Count);
        foreach (var talent in new[] { Talent.WeaponSparks, Talent.PotentWounds, Talent.VenomFocus })
            Assert.True(hero.Learn(talent));
        Assert.Equal(4, Play(hero, battle, action).Next.Mana);
        var paid = Equipped(DistillVenom, Support.BloodPrice);
        var inBlood = Play(paid, Fight(paid, foe), action);
        Assert.DoesNotContain(inBlood.Events, e => e.Kind == EventKind.WoundSpent);
        Assert.Equal(10, Assert.Single(inBlood.Events, e => e.Kind == EventKind.Ailment).Amount);
        Assert.Equal(2, inBlood.Next.Enemies[0].Effects.Active.Count);
        var discounted = Equipped(DistillVenom, Support.Thrift);
        var cheap = Play(discounted, Fight(discounted, foe), action);
        Assert.Equal(2, Assert.Single(cheap.Events, e => e.Kind == EventKind.WoundSpent).Amount);
    }

    [Fact]
    public void OnlyTheFirstStrikeOnTheChosenTargetBypassesBlockAndPursuitUsesTheRemainingDoses()
    {
        var hero = Equipped(DistillVenom, Support.Fan, Support.Echo);
        Assert.True(hero.ActiveSet.Shape(DistillVenom, Facet.Pursuit));
        foreach (int count in new[] { 0, 1, 2, 3, Effects.PoisonCap })
        {
            var state = Fight(hero, Poisoned(2), Poisoned(count));
            var action = Command.Attack(DistillVenom, 1);
            var turn = WithoutCrit(hero, state, action);
            var hits = turn.Events.Where(e => e.Kind == EventKind.Strike).Select(e => e.Amount).ToArray();
            int power = SkillPlan.Build(hero, hero.Stats(), DistillVenom).Hit;
            int hot = DamageCalculation.Round(power * 1.25);
            int blocked = DamageCalculation.Round(hot * .35);
            int selected = count is 0 or 2 ? power : hot;
            Assert.Equal([blocked, blocked, count < 2 ? DamageCalculation.Round(selected * .35) : selected,
                DamageCalculation.Round(selected * .35)], hits);
            Assert.Equal(2, turn.Next.Enemies[0].Effects.Active.Count);
            Assert.Equal(count < 2 ? count : count - 2, turn.Next.Enemies[1].Effects.Active.Count);
            Assert.Equal(count < 2 ? 0 : 1, turn.Events.Count(e => e.Kind == EventKind.WoundSpent));
        }
    }

    [Fact]
    public void EqualRemainingDamageSpendsTheOlderDoseFirstAndAPartialPaymentIsImpossible()
    {
        var effects = new Effects();
        effects.Apply(Poison, 4, 3);
        Assert.Empty(effects.TakeDoses(2, requireAll: true));
        effects.Apply(Bleed, 1, 3);
        effects.Apply(Poison, 1, 1);
        effects.Apply(Poison, 6, 2);
        Assert.Equal([new Effect(Poison, 1, 1), new Effect(Poison, 4, 3)], effects.TakeDoses(2, requireAll: true));
        Assert.Equal([new Effect(Bleed, 1, 3), new Effect(Poison, 6, 2)], effects.Active);
    }
}
