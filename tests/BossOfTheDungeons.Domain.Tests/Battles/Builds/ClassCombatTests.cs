using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class ClassCombatTests
{
    [Fact]
    public void EachClassStartsWithDistinctSkillsAndLevelingTeachesNoNewSkills()
    {
        var starts = new HashSet<SkillId>();
        var resources = new HashSet<string>();
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var run = Campaign.Start("Ворон", kind, 17);
            var hero = run.Hero;
            Assert.Equal(2, hero.Skills.Count);
            Assert.True(resources.Add(Rhythm.For(kind).Resource));
            Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
            foreach (var skill in hero.Skills)
            {
                Assert.True(starts.Add(skill));
                Assert.True(hero.Knows(skill));
                Assert.NotNull(new Combat(hero, run.Battle!, run.Seed).Preview(Command.Attack(skill)));
            }
            var veteran = Hero(kind);
            veteran.GainExperience(10000);
            Assert.All(Skill.Ordinary, id => Assert.Equal(hero.Profile.StartsWith(id), veteran.Knows(id)));
        }
        Assert.Equal(16, starts.Count);
        Assert.Equal(8, resources.Count);
        Assert.Equal(16, Enum.GetValues<Support>().Length);
    }

    [Fact]
    public void RangerTracksTheSelectedEnemyAcrossSkillsFlaskAndGuard()
    {
        var hero = Hero(CharacterClassEnum.Ranger);
        var battle = Fight(hero, Foe(EnemyKind.Revenant, strength: 2), Foe(EnemyKind.Revenant, strength: 2));
        battle.Life--;
        battle = Play(hero, battle, Command.Attack(SkillId.Pin, 1)).Next;
        Assert.Equal(1, battle.LastTarget);
        Assert.Equal(1, battle.Charge);
        battle = Play(hero, battle, Command.Flask).Next;
        battle = Play(hero, battle, Command.Guard).Next;
        Assert.Equal(1, battle.LastTarget);
        var same = Play(hero, battle, Command.Attack(SkillId.Volley, 1));
        var changed = Play(hero, battle, Command.Attack(SkillId.Volley));
        Assert.Equal(2, same.Next.Charge);
        Assert.Equal(1, changed.Next.Charge);
        Assert.True(same.DamageTo(1) > changed.DamageTo(1));
        Assert.Equal(1, battle.LastTarget);
    }

    [Theory]
    [InlineData(CharacterClassEnum.ShadowMage, SkillId.Hex, SkillId.Nightfall)]
    [InlineData(CharacterClassEnum.Rogue, SkillId.Hook, SkillId.Sweep)]
    [InlineData(CharacterClassEnum.Thief, SkillId.Smoke, SkillId.Filch)]
    [InlineData(CharacterClassEnum.Paladin, SkillId.Smite, SkillId.Sanctuary)]
    public void KeepingTheOpeningAilmentBoostsFollowUpDamageBarrierOrMana(CharacterClassEnum kind, SkillId opener, SkillId next)
    {
        var hero = Hero(kind);
        var battle = Fight(hero, Foe(strength: 1));
        var setup = Play(hero, battle, Command.Attack(opener)).Next;
        var cleansed = setup.Copy();
        cleansed.Enemies[0].Effects.Cleanse();
        var withAilment = Play(hero, setup, Command.Attack(next));
        var control = Play(hero, cleansed, Command.Attack(next));
        if (kind == CharacterClassEnum.Paladin)
            Assert.True(withAilment.Next.Barrier > control.Next.Barrier);
        else if (kind == CharacterClassEnum.Thief)
            Assert.True(withAilment.Next.Mana > control.Next.Mana);
        else
            Assert.True(withAilment.Events.First(e => e.Kind == EventKind.Strike).Amount >
                control.Events.First(e => e.Kind == EventKind.Strike).Amount);
    }

    [Fact]
    public void FortifyGrantsASingleBarrierPerCastAndBreachBypassesBlock()
    {
        var hero = Hero();
        hero.GainExperience(1000);
        const SkillId skill = SkillId.Sunder;
        var fight = Fight(hero, Foe(blocking: true), Foe(blocking: true));
        var plain = Play(hero, fight, Command.Attack(skill));
        Assert.True(hero.Link(Support.Fortify, skill));
        Assert.True(hero.Link(Support.Breach, skill));
        var enhanced = Play(hero, fight, Command.Attack(skill));
        Assert.Equal(hero.Stats().Life / 10, enhanced.Next.Barrier);
        Assert.Equal(plain.Next.Mana - 2, enhanced.Next.Mana);
        Assert.True(enhanced.DamageTo(0) > 2 * plain.DamageTo(0));
        Assert.False(hero.Link(Support.Contagion, skill));
    }

    [Fact]
    public void ConfluenceRequiresDistinctEffectsAndContagionReadsBeforeTheHit()
    {
        var hero = Hero(CharacterClassEnum.Mage);
        hero.GainExperience(1000);
        const SkillId skill = SkillId.FireBall;
        Assert.True(hero.Link(Support.Contagion, skill));
        Assert.True(hero.Link(Support.Confluence, skill));
        var battle = Fight(hero, Foe());
        var fresh = Play(hero, battle, Command.Attack(skill));
        Assert.False(fresh.Next.Enemies[0].Effects.Has(Status.Poison));
        var effects = battle.Enemies[0].Effects;
        effects.Apply(Status.Poison, 1, 3);
        effects.Apply(Status.Poison, 1, 3);
        int hit() => Play(hero, battle, Command.Attack(skill)).Events.First(e => e.Kind == EventKind.Strike).Amount;
        Assert.Equal(fresh.Events.First(e => e.Kind == EventKind.Strike).Amount, hit());
        effects.Apply(Status.Bleed, 1, 3);
        var combo = Play(hero, battle, Command.Attack(skill));
        Assert.Equal(3, combo.Next.Enemies[0].Effects.Active.Count(e => e.Kind == Status.Poison));
        Assert.True(hit() > fresh.DamageTo(0));
    }

    [Fact]
    public void ChangingSkillsDoesNotReplaceTheClassPower()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var hero = Hero(kind);
            hero.GainExperience(1000);
            hero.Study(SkillId.Drain);
            Assert.True(hero.SetSkill(0, SkillId.Drain));
            var fight = Fight(hero, Foe());
            fight.Charge = Rhythm.For(kind).Limit;
            var one = Play(hero, fight, Command.Empower(SkillId.Drain)).Next;
            Assert.Equal(1, one.BuffTurns);
            Assert.Equal(0, one.Charge);
            var two = Play(hero, one, Command.Guard).Next;
            Assert.Equal(0, two.BuffTurns);
            Assert.Equal(0, two.Charge);
        }
    }
}
