using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class AuraTests
{
    [Fact]
    public void WardShieldsBeforeTheResponseAndInkRestoresOnlyAvailableMana()
    {
        var hero = Hero();
        Wear(hero, Relic.Ink);
        Assert.True(hero.ActiveSet.Attune(Aura.Ward));
        var stats = hero.Stats();
        Assert.Equal(2, stats.ReservedMana);
        var start = Battle.Begin(hero, new Dungeon(1, Route.Altar, [Hazard.Silence], [Foe()])) with { HeroReadiness = Initiative.Threshold };
        Assert.Equal(stats.Mana / 2, start.Mana);
        var drink = Play(hero, start, Command.Flask);
        Assert.Equal(stats.Mana, drink.Next.Mana);
        var guard = Play(hero, drink.Next, Command.Guard);
        Assert.Equal(new BattleEvent(EventKind.Barrier, Amount: stats.Life * 8 / 100), guard.Events[1]);
        Assert.Equal(start.Life, guard.Next.Life);
        Assert.Equal(0, start.Barrier);
    }

    [Fact]
    public void EmberRequiresAnEarlierHitAndDoesNotBypassBrutality()
    {
        var hero = Hero();
        Assert.True(hero.ActiveSet.Attune(Aura.Ember));
        var start = Fight(hero, Foe());
        var attack = Command.Attack(SkillId.SteelStrike);
        var first = Play(hero, start, attack);
        Assert.True(first.Next.Enemies[0].Effects.Has(Status.Bleed));
        Assert.False(first.Next.Enemies[0].Effects.Has(Status.Burn));
        var second = Play(hero, first.Next, Command.Attack(SkillId.Basic));
        Assert.True(second.Next.Enemies[0].Effects.Has(Status.Burn));
        Assert.True(hero.Link(Support.Brutality, SkillId.SteelStrike));
        first.Next.Mana = hero.Stats().Mana;
        var denied = Play(hero, first.Next, attack);
        Assert.False(denied.Next.Enemies[0].Effects.Has(Status.Burn));
    }

    [Fact]
    public void MiasmaImprovesOnlyAilmentsAndTheAuraPreviewCannotChangeTheHero()
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        var normal = hero.Stats();
        var altered = HeroStats.Calculate(hero, hero.Inventory.Equipped.Values, Aura.Miasma);
        Assert.Equal(normal, hero.Stats());
        Assert.Equal(Aura.None, hero.ActiveSet.Aura);
        var attack = Command.Attack(SkillId.DoubleStrike);
        var before = Play(hero, Fight(hero, Foe()), attack);
        Assert.True(hero.ActiveSet.Attune(Aura.Miasma));
        Assert.Equal(altered, hero.Stats());
        Assert.Equal(normal.Mana - 3, altered.Mana);
        var after = Play(hero, Fight(hero, Foe()), attack);
        Assert.Equal(before.Events.Where(e => e.Kind == EventKind.Strike),
            after.Events.Where(e => e.Kind == EventKind.Strike));
        Assert.True(after.Next.Enemies[0].Effects.Damage(default) >
            before.Next.Enemies[0].Effects.Damage(default));
    }

    [Fact]
    public void ResonanceFundsTheReactionAndOnlyActualPaymentsChargeTheMage()
    {
        var hero = Hero(CharacterClassEnum.Mage);
        hero.GainExperience(500);
        Assert.True(hero.Link(Support.OnGuard, SkillId.FireBall));
        var start = Fight(hero, Foe());
        start.Mana = 0;
        var missed = Play(hero, start, Command.Guard);
        Assert.Contains(missed.Events, e => e.Kind == EventKind.ReactionMissed);
        Assert.Equal(0, missed.Next.Charge);
        Assert.True(hero.ActiveSet.Attune(Aura.Resonance));
        var cast = Play(hero, start, Command.Guard);
        Assert.Contains(cast.Events, e => e.Kind == EventKind.Reaction);
        Assert.Equal(0, cast.Next.Mana);
        Assert.Equal(5, cast.Next.Charge);
        Assert.Null(cast.Next.LastAttack);
        Assert.True(hero.Link(Support.Leech, SkillId.FireBall));
        var costly = Play(hero, start, Command.Guard);
        Assert.Contains(costly.Events, e => e.Kind == EventKind.ReactionMissed);
        Assert.Equal(5, costly.Next.Mana);
        Assert.Equal(0, costly.Next.Charge);
    }

    [Fact]
    public void BloodAndInterruptionSurchargeCannotChargeTheMage()
    {
        var hero = Hero(CharacterClassEnum.Mage);
        hero.GainExperience(hero.NextLevel);
        var start = Fight(hero, Foe(EnemyKind.Keeper));
        var interrupt = Command.Interrupt(SkillId.FireBall);
        var regular = Play(hero, start, interrupt).Next;
        Assert.Equal(5, regular.Charge);
        Assert.Equal(start.Mana - 5 - Battle.InterruptCost, regular.Mana);
        Assert.True(hero.Link(Support.BloodPrice, SkillId.FireBall));
        var blood = Play(hero, start, interrupt).Next;
        Assert.Equal(start.Mana - Battle.InterruptCost, blood.Mana);
        Assert.True(blood.Life < start.Life);
        Assert.Equal(0, blood.Charge);
    }
}
