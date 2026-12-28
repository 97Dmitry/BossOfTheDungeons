using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class GrimoireScreenTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void LearnTrophyAndChangeFacetInOneSet(int width, int height)
    {
        var run = EchoCheckpoint.Before(17);
        var hero = run.Hero;
        var id = hero.Trophies.Order().First();
        var (first, second) = Facets.For(id);
        int saved = 0;
        var term = new ScriptedTerminal("4", "1", "у", "1", "f", "1", "e", "2", "f", "0", "0")
        { Width = width, Height = height };
        new SkillScreen(new Session(run, new Menu(term), () => saved++)).Open();
        Assert.Equal(0, term.Remaining);
        Assert.Equal(4, saved);
        Assert.Equal(id, hero.Skills[3]);
        Assert.Equal(second, hero.ActiveSet.FacetOf(id));
        Assert.Equal(first, hero.ReserveSet!.FacetOf(id));
        Assert.Contains("трофей", term.Frames[1]);
        Assert.Contains("E грань", term.Frames[2]);
        Assert.Contains(Facets.Describe(first).Name, term.Frames[3]);
        Assert.Contains(Facets.Describe(second).Name, term.Frames[3]);
        Assert.Contains("смена: 4", term.Frames[9]);
        Assert.Contains(Facets.Describe(second).Name, term.Frames[9]);
    }

    [Fact]
    public void HeroCannotClaimUnknownTechniquesAndCanSeeTheirSource()
    {
        var run = EchoCheckpoint.Before(1);
        var term = new ScriptedTerminal("r", "w", "", "0", "0");
        int saved = 0;
        new SkillScreen(new Session(run, new Menu(term), () => saved++)).Open();
        Assert.Contains("Звонарь", term.Frames[2]);
        Assert.Contains("Трофей", term.Frames[2]);
        Assert.Equal(0, saved);
        Assert.Empty(run.Hero.Trophies);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void ShopOffersOtherClassesSkillsAndOnlyChargesAfterConfirmation(int width, int height)
    {
        var run = Campaign.Start("Ива", CharacterClassEnum.Warrior, 37);
        var panel = run.Hero.Skills.ToArray();
        var term = new ScriptedTerminal("7", "3", "1", "3", "2", "3", "2", "0", "0")
        { Width = width, Height = height };
        int saved = 0;
        new GearScreen(new Session(run, new Menu(term), () => saved++)).Shop();
        Assert.Equal(0, term.Remaining);
        Assert.Contains("Огненный шар", term.Frames[2]);
        Assert.Equal(term.Frames[2], term.Frames[4]);
        Assert.Equal(1, saved);
        Assert.Equal(new Decision.BuySkill(SkillId.FireBall), Assert.Single(run.History));
        Assert.Equal(2, run.Hero.Gold);
        Assert.True(run.Hero.Knows(SkillId.FireBall));
        Assert.Equal(panel, run.Hero.Skills);
    }

    [Fact]
    public void EveryActiveSkillHasAnEmblemAndTwoDifferentPassives()
    {
        foreach (var id in Enum.GetValues<SkillId>().Where(id => id != SkillId.Basic))
        {
            var (a, b) = Facets.For(id);
            Assert.NotEqual(Facet.None, a);
            Assert.NotEqual(Facet.None, b);
            Assert.NotEqual(a, b);
            Assert.True(SkillScene.Portrait(id).Image.Width > 0);
        }
    }
}
