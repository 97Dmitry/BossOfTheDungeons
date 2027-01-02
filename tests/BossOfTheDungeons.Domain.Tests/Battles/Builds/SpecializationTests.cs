using static BossOfTheDungeons.Domain.Heroes.Discipline;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class SpecializationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirePotCarriesTheSealAndPyreUnlessItsBurnBecomesPoison(bool convert)
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Thief);
        Wear(hero, Uniques.Get(UniqueId.AshSeal));
        hero.GuardiansDefeated = 3;
        Assert.True(hero.Specialize(Ascendancy.Arsonist, 12));
        Assert.True(hero.Train(SmokeBlast));
        Assert.True(hero.Train(Gleam));
        Assert.True(hero.Train(FirePot));
        foreach (var id in Talents.ShortestPath(Talent.Pyre, hero.Learned)) Assert.True(hero.Learn(id));
        if (convert)
            foreach (var id in Talents.ShortestPath(Talent.BurnToPoison, hero.Learned)) Assert.True(hero.Learn(id));
        var attack = Command.Attack(SkillId.Basic);
        var hit = Play(hero, Fight(hero, Foe(life: 2000), Foe(life: 2000)), attack);
        var effect = Assert.Single(hit.Events, e => e.Source == FirePot);
        Assert.Equal(convert ? Status.Poison : null, effect.Status);
        var target = hit.Next.Enemies[0];
        var wound = Assert.Single(target.Effects.Active, e => e.Kind == (convert ? Status.Poison : Status.Burn));
        Assert.Equal(effect.Amount, wound.Power);
        Assert.Equal(!convert, wound.Explosive);
        Assert.Equal(DamageType.ChaosDamage, wound.Type);
        target.Health = 1;
        var kill = Preview(hero, hit.Next, attack);
        Assert.Equal(!convert, kill.Events.Any(e => e.Kind == EventKind.Explosion && e.Subject == 1));
    }

    [Fact]
    public void TheFirstFireballHitGetsTheSlagBonusOnlyOnceAcrossTheWholeVolley()
    {
        var hero = Hero(CharacterClassEnum.Mage);
        hero.GainExperience(10000);
        hero.GuardiansDefeated = 4;
        Assert.True(hero.Specialize(Ascendancy.Elementalist, 16));
        Assert.True(hero.Link(Support.Echo, SkillId.FireBall));
        Assert.True(hero.Train(Kindle));
        Assert.True(hero.Train(Prism));
        var trained = hero.PreviewLearning(HotSplinters)!;
        var before = Fight(hero, Foe(life: 5000), Foe(life: 5000));
        var cast = Command.Attack(SkillId.FireBall);
        var plain = Preview(hero, before, cast);
        var result = Preview(trained, before, cast);
        var extra = Assert.Single(result.Events, e => e.Source == HotSplinters);
        Assert.Equal(0, extra.Subject);
        Assert.Equal(4, result.Events.Count(e => e.Kind == EventKind.Strike));
        Assert.Equal(plain.DamageTo(0) + extra.Amount, result.DamageTo(0));
        Assert.Equal(plain.DamageTo(1), result.DamageTo(1));
        Assert.Equal(result.Events, Preview(trained, before, cast).Events);
        Assert.False(hero.Has(HotSplinters));
        Assert.All(before.Enemies, enemy => Assert.Equal(5000, enemy.Health));
    }

    [Fact]
    public void AnAmbushCreditsOnlyTheHitPointsThatTheOrdinaryShotWouldHaveLeft()
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        hero.GuardiansDefeated = 4;
        Assert.True(hero.Specialize(Ascendancy.Assassin, 16));
        Assert.True(hero.Train(AmbushPoison));
        Assert.True(hero.Train(Retreat));
        var cast = Command.Attack(SkillId.Basic);
        int original = Preview(hero, Fight(hero, Foe()), cast).DamageTo(0);
        Assert.True(hero.Train(WindowKnife));
        var enough = Preview(hero, Fight(hero, Foe(life: original)), cast);
        Assert.DoesNotContain(enough.Events, e => e.Source == WindowKnife);
        var close = Preview(hero, Fight(hero, Foe(life: original + 1)), cast);
        Assert.Equal(1, Assert.Single(close.Events, e => e.Source == WindowKnife).Amount);
        Assert.Equal(original + 1, close.DamageTo(0));
        Assert.Single(close.Events, e => e.Kind == EventKind.Death);
    }

    [Fact]
    public void PoisonFromTheFirstKnifeCanTriggerTheNextTalentButOnlyOnTheSecondHit()
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        hero.GuardiansDefeated = 4;
        Assert.True(hero.Specialize(Ascendancy.Assassin, 16));
        foreach (var id in new[] { Incision, Bounty, NotchedKnife, BlackDrop })
            Assert.True(hero.Train(id));
        var before = Fight(hero, Foe(life: 3000));
        before.Enemies[0].Effects.Apply(Status.Bleed, 5, 3);
        var events = Preview(hero, before, Command.Attack(SkillId.DoubleStrike)).Events.ToList();
        var dose = Assert.Single(events, e => e.Source == NotchedKnife);
        var drop = Assert.Single(events, e => e.Source == BlackDrop);
        Assert.True(events.FindIndex(e => e.Kind == EventKind.Strike) < events.IndexOf(dose));
        Assert.True(events.IndexOf(dose) < events.IndexOf(drop));
        Assert.True(events.IndexOf(drop) < events.FindLastIndex(e => e.Kind == EventKind.Strike));
        Assert.False(before.Enemies[0].Effects.Has(Status.Poison));
    }
}
