namespace BossOfTheDungeons.Tests.Interface;

public sealed class TalentAtlasTests
{
    [Theory]
    [InlineData(42, 16, true, "щ")]
    [InlineData(75, 24, false, "o")]
    [InlineData(76, 16, true, "map")]
    [InlineData(100, 25, false, "map")]
    [InlineData(120, 36, false, "o")]
    public void TheMapShowsAllEightStartingAreasAndReturnsWithoutSpending(int width, int height, bool ascii, string key)
    {
        var run = Campaign.Start("Весна", CharacterClassEnum.Mage, 7);
        var terminal = new ScriptedTerminal(key, "0", "q") { Width = width, Height = height, Ascii = ascii };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        var frames = terminal.Frames;
        Assert.Contains("O карта", frames[0]);
        Assert.Contains("Карта талантов", frames[1]);
        Assert.Contains("Старт", frames[1]);
        Assert.Contains("Урон огнём", frames[1]);
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            Assert.Contains(Archetypes.For(kind).Name, frames[1]);
        if (width >= 100)
            foreach (var area in Talents.Areas) Assert.Contains(area.Name, frames[1]);
        Assert.Equal(frames[0], frames[2]);
        Assert.Empty(run.History);
    }

    [Theory]
    [InlineData(42, 16, true, "м")]
    [InlineData(75, 24, false, "v")]
    [InlineData(76, 16, true, "available")]
    [InlineData(120, 36, false, "v")]
    public void AvailableTalentsShowTheNextPurchaseEvenWhenTheLastPointIsSpent(int width, int height, bool ascii, string key)
    {
        var run = Campaign.Start("Весна", CharacterClassEnum.Mage, 7);
        Assert.True(run.Play(new Decision.Learn(Talent.Vigor)));
        var terminal = new ScriptedTerminal(key, "enter", "q") { Width = width, Height = height, Ascii = ascii };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        var frames = terminal.Frames;
        Assert.Contains("V доступные", frames[0]);
        Assert.Contains("Доступные таланты", frames[1]);
        Assert.Contains("Клёпаная сталь", frames[1]);
        Assert.DoesNotContain("Выносливость", frames[1]);
        Assert.Contains("Нужны очки талантов.", frames[2]);
        Assert.Single(run.History);
    }

    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(75, 24, false)]
    [InlineData(76, 16, true)]
    [InlineData(120, 36, false)]
    public void EachAreaListsItsNineGroupsAndCanOpenTheLastOne(int width, int height, bool ascii)
    {
        var run = Campaign.Start("Весна", CharacterClassEnum.Ranger, 7);
        for (int i = 0; i < Talents.Areas.Length; i++)
        {
            var terminal = new ScriptedTerminal("o", $"{i + 1}", "9", "q")
            { Width = width, Height = height, Ascii = ascii };
            new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
            var frames = terminal.Frames;
            var area = Talents.Areas[i];
            Assert.Contains(area.Name, frames[2]);
            Assert.Contains(ascii ? "+ взят o открыт . закрыт x исключён" : "● взят ◇ открыт · закрыт × исключён", frames[2]);
            foreach (var group in area.Branches) Assert.Contains(group.Name, frames[2]);
            Assert.Contains(area.Branches[^1].Name, frames[3]);
            Assert.All(frames, frame =>
            {
                Assert.DoesNotContain('\u001b', frame);
                Assert.All(frame.Split('\n'), row => Assert.Equal(width - 1, row.Length));
            });
        }
        Assert.Empty(run.History);
    }

    [Theory]
    [InlineData(42, 16, true, "л")]
    [InlineData(75, 24, false, "k")]
    [InlineData(76, 16, true, "links")]
    [InlineData(120, 36, false, "k")]
    public void AKeystoneOffersTheSecondNodeAcrossTheMapAndBackRestoresTheExactCursor(
        int width, int height, bool ascii, string key)
    {
        var run = Campaign.Start("Весна", CharacterClassEnum.Warrior, 7);
        run.Hero.GainExperience(10000);
        foreach (var id in new[] { Talent.Might, Talent.Edge, Talent.Crusher, Talent.Meteor })
            Assert.True(run.Play(new Decision.Learn(id)));
        var crossing = Talents.Neighbours(Talents.Start(run.Hero.Class))[2];
        var terminal = new ScriptedTerminal("t", "5", key, "3", "c", key, "3", "enter", "q")
        { Width = width, Height = height, Ascii = ascii };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        var frames = terminal.Frames;
        Assert.Contains("Переходы", frames[3]);
        Assert.Contains("* поперёк карты", frames[3]);
        Assert.Contains(crossing.Name, frames[3]);
        Assert.Contains("узел 2", frames[3]);
        Assert.Contains("Сразу к узлу 2", frames[4]);
        Assert.Equal(frames[2], frames[5]);
        Assert.True(run.Hero.Has(crossing.Junction));
        Assert.False(run.Hero.Has(crossing.Root));
        Assert.Equal(5, run.History.Count);
    }

    [Theory]
    [InlineData(80, 24, true, "+++x+x")]
    [InlineData(82, 16, false, "●●●×●×")]
    [InlineData(120, 36, false, "●●●×●×")]
    [InlineData(120, 36, true, "+++x+x")]
    public void AFullWidthMapDistinguishesPurchasedAndExcludedNodesInEveryGroup(
        int width, int height, bool ascii, string purchased)
    {
        var run = Campaign.Start("Весна", CharacterClassEnum.Mage, 7);
        run.Hero.GainExperience(1000);
        foreach (var id in new[] { Talent.Vigor, Talent.Plates, Talent.Shelter, Talent.Bastion })
            Assert.True(run.Play(new Decision.Learn(id)));
        var terminal = new ScriptedTerminal("o", "q") { Width = width, Height = height, Ascii = ascii };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        string frame = terminal.Frames[1];
        Assert.Contains("Теневой маг", frame);
        Assert.Contains(purchased, frame);
        var cells = System.Text.RegularExpressions.Regex.Matches(frame, ascii ? @"[+ox.]{6}" : "[●◇·×]{6}");
        Assert.Equal(72, cells.Count);
        Assert.Equal(4, run.History.Count);
    }

    [Fact]
    public void FilteringAClosedSearchKeepsTheQueryAndLetsTheHeroReadThePrice()
    {
        var run = Campaign.Start("Весна", CharacterClassEnum.Warrior, 7);
        var terminal = new ScriptedTerminal("g", "Метеор", "v", "v", "enter", "q") { Width = 42, Height = 16 };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        var frames = terminal.Frames;
        Assert.Contains("нет доступных", frames[3]);
        Assert.Equal(frames[2], frames[4]);
        Assert.Contains("Путь за 4 очк.", frames[5]);
        Assert.Empty(run.History);
    }

    [Fact]
    public void AvailableSearchIncludesTheShortcutAndSkipsTheExcludedAlternative()
    {
        var hero = Campaign.Start("Весна", CharacterClassEnum.Warrior, 7).Hero;
        hero.GainExperience(1000);
        foreach (var id in new[] { Talent.Might, Talent.Edge, Talent.Crusher, Talent.Meteor })
            Assert.True(hero.Learn(id));
        var all = TalentSearch.Find("", hero).ToArray();
        Assert.Contains(Talent.SawEdge, all);
        Assert.Contains(Talent.Temper, all);
        Assert.DoesNotContain(Talent.Meteor, all);
        Assert.DoesNotContain(Talent.Shatter, all);
        Assert.DoesNotContain(Talent.DeepBite, all);
        Assert.Equal([Talent.Temper, Talent.SawEdge], TalentSearch.Find("физический урон", hero));
    }

    [Fact]
    public void TheBleedingCrossroadsOfferPoisonAndHealingWithoutPayingForEitherRoot()
    {
        var run = Campaign.Start("Весна", CharacterClassEnum.Warrior, 7);
        run.Hero.GainExperience(1000);
        foreach (var id in new[] { Talent.Barb, Talent.SaltWound, Talent.RedFangs, Talent.PowderKeg })
            Assert.True(run.Play(new Decision.Learn(id)));
        var terminal = new ScriptedTerminal("map", "1", "1", "links", "3", "o", "1", "1", "k", "4", "enter", "q")
        { Width = 42, Height = 16, Ascii = true };
        new TalentScreen(new Session(run, new Menu(terminal), () => { })).Open();
        var frames = terminal.Frames;
        Assert.Contains("K связи", frames[3]);
        Assert.Contains("Отравление", frames[4]);
        Assert.Contains("Лечение и фляги", frames[4]);
        Assert.Contains("Споры", frames[5]);
        Assert.Contains("Сразу к узлу 2", frames[5]);
        Assert.Contains("Аптекарский двор", frames[6]);
        Assert.Contains("Сразу к узлу 2", frames[10]);
        Assert.True(run.Hero.Has(Talent.Alchemy));
        Assert.False(run.Hero.Has(Talent.Blood));
        Assert.False(run.Hero.Has(Talent.VenomSac));
        Assert.False(run.Hero.Has(Talent.Spores));
        Assert.Equal(5, run.History.Count);
    }
}
