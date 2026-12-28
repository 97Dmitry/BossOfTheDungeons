using static BossOfTheDungeons.Tests.Battles.TrainingExamples;
using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Units.Talent;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class PersonalTalentTests
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    [InlineData(CharacterClassEnum.ShadowMage)]
    [InlineData(CharacterClassEnum.Rogue)]
    [InlineData(CharacterClassEnum.Thief)]
    [InlineData(CharacterClassEnum.Paladin)]
    [InlineData(CharacterClassEnum.Ranger)]
    public void EveryPersonalPointChangesAnActionOrAStat(CharacterClassEnum kind)
    {
        var missing = new List<Talent>();
        foreach (var branch in Talents.Personal(kind))
            foreach (var node in branch.Nodes)
            {
                var untrained = Veteran(kind);
                var trained = Veteran(kind);
                foreach (var step in Talents.ShortestPath(node, trained.Learned))
                {
                    if (step != node) Assert.True(untrained.Learn(step));
                    Assert.True(trained.Learn(step));
                }
                if (!ChangesFight(untrained, trained)) missing.Add(node);
            }
        Assert.Empty(missing);
    }

    private static Character Mage(Talent choice)
    {
        var hero = Veteran(CharacterClassEnum.Mage);
        foreach (var id in new[] { Spark, HotCore, FireTrail, choice }) Assert.True(hero.Learn(id));
        return hero;
    }

    [Fact]
    public void FireballCanConcentrateOnTheSelectedTargetIncludingOnGuardReaction()
    {
        var hero = Mage(FireLance);
        Assert.False(hero.Learn(Pyre));
        var plan = SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall);
        Assert.False(plan.Area);
        Assert.Equal(4, plan.Duration);
        var baseHero = Veteran(CharacterClassEnum.Mage);
        var original = SkillPlan.Build(baseHero, baseHero.Stats(), SkillId.FireBall);
        Assert.True(plan.Hit > original.Hit * 1.7);
        Assert.True(plan.Power(Status.Burn) > original.Power(Status.Burn));
        Assert.True(hero.Link(Support.OnGuard, SkillId.FireBall));
        var state = Fight(hero, Foe(), Foe());
        var manual = Play(hero, state, Command.Attack(SkillId.FireBall, 1));
        Assert.Equal(0, manual.DamageTo(0));
        Assert.True(manual.DamageTo(1) > 0);
        var reaction = Play(hero, state, Command.Guard);
        Assert.True(reaction.DamageTo(0) > 0);
        Assert.Equal(0, reaction.DamageTo(1));
    }

    [Fact]
    public void PyreMarksOnlyFireballBurnsAndChainsThroughTheDeathQueue()
    {
        var hero = Mage(Pyre);
        var state = Fight(hero, Foe(life: 1000), Foe(life: 1000), Foe(life: 1000));
        var lit = Play(hero, state, Command.Attack(SkillId.FireBall)).Next;
        foreach (var foe in lit.Enemies) Assert.True(foe.Effects.Has(Status.Burn));
        lit.Enemies[0].Health = 1;
        lit.Enemies[1].Health = 105;
        lit.Enemies[2].Health = 235;
        var blast = Play(hero, lit, Command.Attack(SkillId.Basic));
        Assert.True(blast.Next.Won);
        Assert.Equal(3, blast.Events.Count(e => e.Kind == EventKind.Death));
        Assert.Equal(3, blast.Events.Count(e => e.Kind == EventKind.Explosion));
        Assert.All(lit.Enemies, foe => Assert.True(foe.Alive));
        Assert.Equal(blast.Events, Play(hero, lit, Command.Attack(SkillId.Basic)).Events);

        var otherBurn = Fight(hero, Foe(life: 1000), Foe());
        otherBurn.Enemies[0].Health = 1;
        otherBurn.Enemies[0].Effects.Apply(Status.Burn, 5, 2);
        Assert.DoesNotContain(Play(hero, otherBurn, Command.Guard).Events, e => e.Kind == EventKind.Explosion);
    }

    [Fact]
    public void OnlyTheWinningBurnOwnsTheExplosion()
    {
        var hero = Mage(Pyre);
        var lit = Play(hero, Fight(hero, Foe(life: 3000), Foe()), Command.Attack(SkillId.FireBall)).Next;
        var burn = Assert.Single(lit.Enemies[0].Effects.Active);
        Assert.True(burn.Explosive);
        Assert.False(lit.Enemies[0].Effects.Apply(Status.Burn, burn.Power - 1, 5));
        Assert.True(lit.Enemies[0].Effects.Apply(Status.Burn, burn.Power + 1, 1));
        lit.Enemies[0].Health = 1;
        var turn = Play(hero, lit, Command.Guard);
        Assert.Contains(turn.Events, e => e.Kind == EventKind.Death);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Explosion);
    }

    [Fact]
    public void PersonalMarksStackWithTheOriginalEffectButRespectBrutality()
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        foreach (var id in new[] { Fault, LongFault, Quake, RivenEarth }) Assert.True(hero.Learn(id));
        var state = Fight(hero, Foe(life: 3000));
        var attack = Command.Attack(SkillId.Sunder);
        var wounds = Play(hero, state, attack).Next.Enemies[0].Effects;
        Assert.True(wounds.Has(Status.Shock));
        Assert.True(wounds.Has(Status.Bleed));
        Assert.True(wounds.Has(Status.Fracture));
        Assert.True(hero.Link(Support.Brutality, SkillId.Sunder));
        Assert.Empty(Play(hero, state, attack).Next.Enemies[0].Effects.Active);
    }

    [Fact]
    public void PersonalTrainingBelongsToTheHeroAcrossReplacementsAndBothSets()
    {
        var hero = Mage(FireLance);
        SkillPlan Fireball() => SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall);
        Assert.True(hero.SwitchSkills());
        hero.Study(SkillId.Hook);
        Assert.True(hero.SetSkill(0, SkillId.Hook));
        Assert.True(hero.SwitchSkills());
        Assert.False(Fireball().Area);
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.SetSkill(0, SkillId.FireBall));
        Assert.False(Fireball().Area);
        hero.Gold = hero.RefundCost;
        Assert.True(hero.Refund());
        Assert.True(Fireball().Area);
        Assert.True(hero.SwitchSkills());
        Assert.True(Fireball().Area);
    }
}
