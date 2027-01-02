namespace BossOfTheDungeons.Tests.Interface;

public sealed class TalentNavigationTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void FollowEitherEdgeAndReturnToTheActualPredecessorWithoutInvesting(int width, int height)
    {
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, 37);
        var terminal = new ScriptedTerminal("1", "e", "f", "e", "c", "f", "x", "c", "q")
        { Width = width, Height = height };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        var frames = terminal.Frames;
        Assert.Contains("Клёпаная сталь", frames[2]);
        Assert.Contains("Исключит: Убежище", frames[3]);
        Assert.Contains("Исключит: Ответный выпад", frames[4]);
        Assert.Equal(frames[3], frames[5]);
        Assert.Contains("Исключит: Крепостная стена", frames[6]);
        Assert.Contains("Исключит: Щитовик", frames[7]);
        Assert.Equal(frames[6], frames[8]);
        Assert.Empty(run.History);
        Assert.Equal(1, run.Hero.Points);
    }

    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(75, 24, false)]
    [InlineData(76, 16, true)]
    [InlineData(120, 36, false)]
    public void ClassShortcutAndBothNeighboursPreserveTheSelectedTalentOnReturn(int width, int height, bool ascii)
    {
        var run = Campaign.Start("Весна", CharacterClassEnum.Warrior, 37);
        var terminal = new ScriptedTerminal("е", "5", "т", "с", "ь", "t", "c", "c", "q")
        { Width = width, Height = height, Ascii = ascii };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        var frames = terminal.Frames;
        Assert.Contains("T класс", frames[0]);
        Assert.Contains("Сила и удары", frames[1]);
        Assert.Contains("N/M", frames[1]);
        Assert.Contains("Путь за 4 очк.", frames[2]);
        Assert.Matches(@"Дробитель\s+или\s+Тяжёлая\s+рука", frames[2]);
        Assert.Contains("Физический урон", frames[3]);
        Assert.Equal(frames[2], frames[4]);
        Assert.Contains("Двуручное оружие", frames[5]);
        Assert.Contains("Сила и удары", frames[6]);
        Assert.Equal(frames[5], frames[7]);
        Assert.Equal(frames[2], frames[8]);
        Assert.Empty(run.History);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void AfterTheShortcutPurchaseTheCursorMovesToTheForkInsteadOfTheSkippedRoot(int width, int height)
    {
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, 37);
        run.Hero.GainExperience(10000);
        foreach (var id in new[] { Talent.Vigor, Talent.Plates, Talent.Shelter, Talent.Bastion })
            Assert.True(run.Play(new Decision.Learn(id)));
        var terminal = new ScriptedTerminal("1", "5", "f", "x", "c", "c", "e", "enter", "q")
        { Width = width, Height = height };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        var frames = terminal.Frames;
        Assert.Contains("Бой со щитом", frames[3]);
        Assert.Contains("Сразу к узлу 2", frames[3]);
        Assert.Equal(frames[2], frames[4]);
        Assert.Equal(frames[3], frames[5]);
        Assert.Equal(frames[2], frames[6]);
        Assert.Contains("Лечение и фляги", frames[7]);
        Assert.Contains("Исключит: Жажда", frames[8]);
        Assert.Equal(5, run.History.Count);
        Assert.True(run.Hero.Has(Talent.Alchemy));
        Assert.False(run.Hero.Has(Talent.Blood));
    }

    [Fact]
    public void BothMeteorRoutesNeedFourPoints()
    {
        var hero = Campaign.Start("Тарра", CharacterClassEnum.Warrior, 37).Hero;
        var panel = new Panel();
        TalentScreen.Map(panel, hero, Talent.Meteor);
        Assert.Contains(panel, line => line.Text == "1──2──[3│·]──[4│·]");
        Assert.Contains(panel, line => line.Text == "1──2──[·│3]──[4│·]");
        Assert.Contains(panel, line => line.Text.Contains("Физический урон"));
        Assert.Contains(panel, line => line.Text.Contains("Двуручное оружие"));
    }

    [Fact]
    public void JunctionListsBothNeighbouringKeystonesAlongsideItsOwnRootBeforeAnyIsLearned()
    {
        var run = Campaign.Start("Весна", CharacterClassEnum.Warrior, 37);
        run.Hero.GainExperience(1000);
        foreach (var id in new[] { Talent.Vigor, Talent.Plates, Talent.Shelter })
            Assert.True(run.Play(new Decision.Learn(id)));
        var terminal = new ScriptedTerminal("1", "m", "2", "q") { Width = 120, Height = 36 };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        string frame = terminal.Frames[^1];
        Assert.Contains("Путь за 2 очк.", frame);
        Assert.Contains("Крепостная стена", frame);
        Assert.Contains("Ответный выпад", frame);
        Assert.Contains("Крепкие руки", frame);
        Assert.Equal(3, run.History.Count);
    }

    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(120, 36, false)]
    public void SearchOpensTheLockedTalentWithoutBuyingIt(int width, int height, bool ascii)
    {
        var run = Campaign.Start("Весна", CharacterClassEnum.Ranger, 37);
        var terminal = new ScriptedTerminal("g", "  КЛЕПАНАЯ  ", "enter", "п", "Метеор", "enter", "c", "q")
        { Width = width, Height = height, Ascii = ascii };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        var frames = terminal.Frames;
        Assert.Contains("G поиск", frames[0]);
        Assert.Contains("Клёпаная сталь", frames[2]);
        Assert.Contains("Путь за 2 очк.", frames[3]);
        Assert.Contains("Сила и удары", frames[6]);
        Assert.Equal(frames[3], frames[7]);
        Assert.Empty(run.History);
    }

    [Fact]
    public void MapMarksOnlyTheNeighbourWhereAFirstPointCanStillBeSaved()
    {
        var hero = Campaign.Start("Весна", CharacterClassEnum.Mage, 37).Hero;
        hero.GainExperience(1000);
        foreach (var id in new[] { Talent.Vigor, Talent.Plates, Talent.Shelter, Talent.Bastion, Talent.Blood })
            Assert.True(hero.Learn(id));
        var panel = new Panel();
        TalentScreen.Map(panel, hero, Talent.Bastion);
        Assert.Contains(panel, line => line.Text == "N ← Лечение и фляги");
        Assert.Contains(panel, line => line.Text == "M → Бой со щитом · с узла 2");
        Assert.Contains(panel, line => line.Text == "Слева группа уже начата.");
        Assert.Contains(panel, line => line.Text == "Справа можно начать с узла 2.");

        Assert.True(hero.Learn(Talent.Alchemy));
        Assert.True(hero.Learn(Talent.Rivets));
        panel = new Panel();
        TalentScreen.Map(panel, hero, Talent.Bastion);
        Assert.Contains(panel, line => line.Text == "Справа группа уже начата.");
    }

    [Fact]
    public void EmptyAndUnmatchedSearchReturnToTheSameBranch()
    {
        var run = Campaign.Start("Тарра", CharacterClassEnum.Shadow, 7);
        var terminal = new ScriptedTerminal("2", "5", "g", "", "g", "парус", "enter", "q")
        { Width = 42, Height = 16, Ascii = true };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        var frames = terminal.Frames;
        Assert.Equal(frames[2], frames[4]);
        Assert.Contains("ничего не найдено", frames[6]);
        Assert.Equal(frames[2], frames[7]);
        Assert.Empty(run.History);
    }

    [Fact]
    public void SearchNormalizesYoAndWhitespaceAndListsTheWholeGroupInMapOrder()
    {
        Assert.Empty(TalentSearch.Find("    "));
        Assert.Equal([Talent.Plates], TalentSearch.Find("  КЛЕПАНАЯ сталь "));
        Assert.Equal([Talent.Might, Talent.Edge, Talent.Crusher, Talent.Heavy, Talent.Meteor, Talent.Shatter],
            TalentSearch.Find("Сила  и   уда"));
    }
}
