namespace BossOfTheDungeons.Tests.Interface;

public sealed class FacetScreenTests
{
    [Theory]
    [InlineData(42, 16, false)]
    [InlineData(75, 24, true)]
    [InlineData(76, 16, false)]
    [InlineData(120, 36, false)]
    public void TheMageCanCompareOneTargetAndSpendingBurnBeforeChoosingEither(int width, int height, bool ascii)
    {
        var run = Campaign.Start("Ива", CharacterClassEnum.Mage, 37);
        run.Hero.GainExperience(1000);
        var terminal = new ScriptedTerminal("e", "down", "down", "down", "0", "0")
        { Width = width, Height = height, Ascii = ascii };
        new SkillScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Просмотр не меняет набор."))).Open();
        string bolt = terminal.Frames[3];
        Assert.Contains("Огненная стрела", bolt);
        Assert.Contains("Все враги", bolt);
        Assert.Contains("Одна цель", bolt);
        Assert.Contains("2 м.", bolt);
        string burst = terminal.Frames[4];
        Assert.Contains("Взрыв", burst);
        Assert.Contains("4 м.", burst);
        Assert.Contains("Расход", burst);
        Assert.Contains("поджог", burst);
        Assert.Equal(Facet.None, run.Hero.ActiveSet.FacetOf(SkillId.FireBall));
        Assert.Empty(run.History);
    }

    [Fact]
    public void RemovingFanReopensCleaveAndTheFifthRowRemovesTheFacet()
    {
        var run = Campaign.Start("Лев", CharacterClassEnum.Warrior, 37);
        run.Hero.GainExperience(10000);
        Assert.True(run.Play(new Decision.Link(Support.Fan, SkillId.SteelStrike)));
        var terminal = new ScriptedTerminal("e", "3", "0", "1", "1", "0", "e", "3", "e", "5", "0")
        { Width = 42, Height = 16 };
        int saves = 0;
        new SkillScreen(new Session(run, new Menu(terminal), () => saves++)).Open();
        Assert.Contains("Снимите «Веер»", terminal.Frames[2]);
        Assert.Equal(3, saves);
        Assert.Equal(new Decision.Unlink(Support.Fan), run.History[1]);
        Assert.Equal(new Decision.Shape(SkillId.SteelStrike, Facet.Cleave), run.History[2]);
        Assert.Equal(new Decision.Shape(SkillId.SteelStrike, Facet.None), run.History[3]);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void ReplacingTheFireballNamesTheLinksAndFacetAndLeavesTheBookAndReserveAlone(int width, int height)
    {
        var run = Campaign.Start("Ива", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        hero.GainExperience(10000);
        hero.Study(SkillId.Web);
        Assert.True(run.Play(new Decision.Link(Support.Echo, SkillId.FireBall)));
        Assert.True(run.Play(new Decision.Shape(SkillId.FireBall, Facet.Detonation)));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        var terminal = new ScriptedTerminal("r", "1", "0", "r", "1", "2", "0") { Width = width, Height = height };
        int saves = 0;
        new SkillScreen(new Session(run, new Menu(terminal), () => saves++)).Open();
        string warning = terminal.Frames[2];
        Assert.Contains("Взрыв", warning);
        Assert.Contains("Эхо", warning);
        Assert.Contains("Бережливость", warning);
        Assert.Contains("Набор II", warning);
        Assert.Equal(warning, terminal.Frames[5]);
        Assert.Equal(1, saves);
        Assert.Equal(SkillId.Web, hero.Skills[0]);
        Assert.Empty(hero.Supports(SkillId.FireBall));
        Assert.Equal(Facet.None, hero.ActiveSet.FacetOf(SkillId.FireBall));
        Assert.Equal(Facet.Detonation, hero.ReserveSet!.FacetOf(SkillId.FireBall));
        Assert.Equal(2, hero.ReserveSet.Supports(SkillId.FireBall).Length);
        Assert.True(hero.Knows(SkillId.FireBall));
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void TheReserveShowsTheWoundItSpendsWithoutChangingTheActiveSet(int width, int height)
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Shadow, 37);
        var hero = run.Hero;
        hero.GainExperience(10000);
        Assert.True(run.Play(new Decision.Shape(SkillId.DoubleStrike, Facet.VenomBurst)));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.Shape(SkillId.DoubleStrike, Facet.Crosscut)));
        var terminal = new ScriptedTerminal("0") { Width = width, Height = height };
        SkillSets.Open(new Session(run, new Menu(terminal), () => Assert.Fail("Просмотр не меняет набор.")));
        var frame = Assert.Single(terminal.Frames);
        Assert.Contains("Последний удар по соседу", frame);
        Assert.Contains("одна доза яда", frame);
        Assert.Contains("Выжать яд", frame);
        Assert.Equal(Facet.Crosscut, hero.ActiveSet.FacetOf(SkillId.DoubleStrike));
        Assert.Equal(3, run.History.Count);
    }
}
