using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Command;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class InteractionTests
{
    [Fact]
    public void ReciprocalElementalTriggersAndCinderResolveOnceEach()
    {
        var mage = Hero(CharacterClassEnum.Mage);
        Assert.True(mage.Specialize(Ascendancy.Elementalist, 4));
        Wear(mage, Relic.Cinder);
        var turn = Play(mage, Fight(mage, Foe()), Attack(SkillId.Storm));
        var statuses = turn.Next.Enemies[0].Effects.Active.Select(e => e.Kind);
        Assert.Equal(new[] { Status.Burn, Status.Shock, Status.Fracture }, statuses);
        Assert.Equal(3, turn.Events.Count(e => e.Kind == EventKind.Afflicted));
        Assert.Single(turn.Events, e => e.Kind == EventKind.Ailment);
        Assert.Equal(-14, mage.Stats().Defense.Chaos);
    }

    [Fact]
    public void BrutalitySuppressesBothNativeAndEquipmentTriggers()
    {
        var hero = Hero();
        Wear(hero, Relic.Salt);
        var battle = Fight(hero, Foe());
        var command = Attack(SkillId.SteelStrike);
        var before = Play(hero, battle, command);
        var target = before.Next.Enemies[0];
        Assert.True(target.Effects.Has(Status.Bleed));
        Assert.True(target.Effects.Has(Status.Poison));
        Assert.True(hero.Link(Support.Brutality, SkillId.SteelStrike));
        var after = Play(hero, battle, command);
        Assert.Empty(after.Next.Enemies[0].Effects.Active);
        Assert.True(after.Events[0].Amount > before.Events[0].Amount);
    }

    [Fact]
    public void EchoAppliesDoublePoisonOnFracturedTargetsOnly()
    {
        var hero = Hero();
        hero.GainExperience(300);
        hero.Study(SkillId.Plague);
        Assert.True(hero.SetSkill(2, SkillId.Plague));
        Assert.True(hero.Link(Support.Echo, SkillId.Plague));
        var fractured = Foe();
        fractured.Effects.Apply(Status.Fracture, 0, 2);
        var result = Play(hero, Fight(hero, fractured, Foe()), Attack(SkillId.Plague));
        int Doses(int i) => result.Next.Enemies[i].Effects.Active.Count(e => e.Kind == Status.Poison);
        Assert.Equal(4, Doses(0));
        Assert.Equal(2, Doses(1));
        Assert.Equal(4, result.Events.Count(e => e.Kind == EventKind.Strike));
    }

    [Fact]
    public void HarvestConsumesAllPendingPoisonWithoutAnExtraTick()
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        Assert.True(hero.Specialize(Ascendancy.Trickster, 4));
        var enemy = Foe(blocking: true);
        enemy.Effects.Apply(Status.Poison, 9, 3);
        enemy.Effects.Apply(Status.Poison, 5, 1);
        enemy.Effects.Apply(Status.Fracture, 0, 2);
        var turn = Play(hero, Fight(hero, enemy), Attack(SkillId.Harvest));
        Assert.Equal(32, Assert.Single(turn.Events, e => e.Kind == EventKind.Harvest).Amount);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Ailment);
        Assert.Equal(8, turn.Next.Barrier);
        Assert.Equal(Status.Fracture, Assert.Single(turn.Next.Enemies[0].Effects.Active).Kind);
    }

    [Fact]
    public void CriticalHitsCannotScalePoisonTwice()
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        Assert.True(hero.Specialize(Ascendancy.Assassin, 4));
        var turn = Play(hero, Fight(hero, Foe()), Attack(SkillId.DoubleStrike));
        Assert.True(turn.Events[0].Critical);
        var doses = turn.Next.Enemies[0].Effects.Active;
        Assert.Equal(2, doses.Count);
        int poison = SkillPlan.Build(hero, hero.Stats(), SkillId.DoubleStrike).Power(Status.Poison);
        Assert.All(doses, effect => Assert.Equal(poison, effect.Power));
    }

    [Fact]
    public void LanceUsesShockForFirstHitOnly()
    {
        var mage = Hero(CharacterClassEnum.Mage);
        mage.GainExperience(120);
        mage.Study(SkillId.Lance);
        Assert.True(mage.SetSkill(0, SkillId.Lance));
        Assert.True(mage.Link(Support.Echo, SkillId.Lance));
        var enemy = Foe();
        enemy.Effects.Apply(Status.Shock, 0, 3);
        var turn = Play(mage, Fight(mage, enemy), Attack(SkillId.Lance));
        var hits = turn.Events.Where(e => e.Kind == EventKind.Strike).ToArray();
        Assert.Equal(2, hits.Length);
        Assert.True(hits[0].Amount > hits[1].Amount);
        Assert.False(turn.Next.Enemies[0].Effects.Has(Status.Shock));
    }

    [Fact]
    public void BloodPriceCannotKillTheCasterOrBePaidFromBarrier()
    {
        var mage = Hero(CharacterClassEnum.Mage);
        mage.GainExperience(50);
        Assert.True(mage.Link(Support.BloodPrice, SkillId.FireBall));
        var battle = Fight(mage, Foe(blocking: true));
        battle.Mana = 0;
        int cost = SkillPlan.Build(mage, mage.Stats(), SkillId.FireBall).LifeCost;
        battle.Life = cost;
        Assert.Null(new Combat(mage, battle, 0).Preview(Attack(SkillId.FireBall)));
        battle.Life++;
        var result = Play(mage, battle, Attack(SkillId.FireBall));
        Assert.Equal(1, result.Next.Life);
        Assert.Equal(battle.Barrier, result.Next.Barrier);
        Assert.Equal(0, result.Next.Mana);
    }

    [Fact]
    public void BarrierPreventsVampiricHealingButNotNewWounds()
    {
        var hero = Hero(CharacterClassEnum.Mage);
        var viper = Foe(EnemyKind.Viper, trait: Trait.Vampiric) with { Health = 250 };
        var turn = Face(hero, Fight(hero, viper), Attack(SkillId.Basic), Move.Poison);
        Assert.True(turn.Next.Wounds.Has(Status.Poison));
        Assert.Equal(hero.Health, turn.Next.Life);
        Assert.True(turn.Next.Barrier < hero.Stats().Barrier);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.EnemyHeal);
    }
}
