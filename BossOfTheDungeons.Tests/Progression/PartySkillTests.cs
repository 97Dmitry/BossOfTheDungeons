using BossOfTheDungeons.Shopping;

namespace BossOfTheDungeons.Tests.Progression;

public class PartySkillTests
{
    [Fact]
    public void SoloHeroesCannotObtainPartySkillsOrChallenge()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 8);
        var hero = run.Hero;
        hero.GainExperience(10000);
        Assert.False(hero.InParty);
        Assert.Equal(Skill.Ordinary, Skill.OrdinaryFor(hero));
        foreach (var id in new[] { SkillId.Bandage, SkillId.Cover, SkillId.Shout })
        {
            Assert.DoesNotContain(id, Skill.OrdinaryFor(hero));
            Assert.DoesNotContain(id, Grimoire.All);
            Assert.False(run.Play(new Decision.BuySkill(id)));
            Assert.False(run.Play(new Decision.SetSkill(0, id)));
            Assert.False(hero.Knows(id));
        }
        Assert.DoesNotContain(Aura.Challenge, Auras.For(hero.InParty));
        Assert.False(run.Play(new Decision.Attune(Aura.Challenge)));
        Assert.Equal(Aura.None, hero.ActiveSet.Aura);
        Assert.Equal(32, hero.Gold);
        Assert.Empty(run.History);
    }

    [Theory]
    [InlineData(SkillId.Shout, 2)]
    [InlineData(SkillId.Bandage, 4)]
    [InlineData(SkillId.Cover, 3)]
    public void EveryPartyClassPaysFullPriceAndUsesASlotWithoutHitsOrLinks(SkillId id, int mana)
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var run = Campaign.Start("Лис", kind, 8);
            var hero = run.Hero;
            hero.InParty = true;
            hero.GainExperience(10000);
            Assert.Contains(id, Skill.OrdinaryFor(hero));
            Assert.False(run.Play(new Decision.SetSkill(0, id)));
            hero.Gold = Shop.SkillPrice - 1;
            Assert.False(run.Play(new Decision.BuySkill(id)));
            hero.Gold = Shop.SkillPrice * 2;
            Assert.True(run.Play(new Decision.BuySkill(id)));
            Assert.False(run.Play(new Decision.BuySkill(id)));
            Assert.Equal(Shop.SkillPrice, hero.Gold);
            Assert.True(run.Play(new Decision.SetSkill(0, id)));
            Assert.Equal(id, hero.Skills[0]);
            Assert.False(run.Play(new Decision.SetSkill(1, id)));
            var plan = SkillPlan.Build(hero, hero.Stats(), id);
            Assert.Equal(mana, plan.Cost);
            Assert.Equal(0, plan.Hit);
            Assert.Equal(0, plan.Hits);
            Assert.Equal(0, plan.LifeCost);
            Assert.Null(plan.Effect);
            foreach (var support in Enum.GetValues<Support>())
            {
                Assert.False(Skill.Compatible(support, id, [], hero.Level));
                Assert.False(run.Play(new Decision.Link(support, id)));
            }
            Assert.False(run.Play(new Decision.Shape(id, Facet.Grace)));
            Assert.Empty(hero.Links);
            Assert.Equal(2, run.History.Count);
        }
    }

    [Fact]
    public void ChallengeUsesNormalAuraUnlockAndReservesManaOnlyInItsSet()
    {
        var run = Campaign.Start("Яр", CharacterClassEnum.Warrior, 5);
        var hero = run.Hero;
        hero.InParty = true;
        Assert.Contains(Aura.Challenge, Auras.For(hero.InParty));
        Assert.False(run.Play(new Decision.Attune(Aura.Challenge)));
        hero.GainExperience(10000);
        var before = hero.Stats();
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.Attune(Aura.Challenge)));
        Assert.Equal(3, hero.Stats().ReservedMana);
        Assert.Equal(before.Mana - 3, hero.Stats().Mana);
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.Equal(before, hero.Stats());
        Assert.Equal(Aura.Challenge, hero.ReserveSet!.Aura);
    }
}
