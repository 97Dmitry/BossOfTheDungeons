namespace BossOfTheDungeons.Tests.Interface;

public sealed class ClassSelectionTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void ClassChoiceShowsTheWholeSeedEvenForTheLongestValue(int width, int height)
    {
        var frame = Layout.Render(TitleScreen.Classes(int.MinValue), 0, 0, width, height, false);
        Assert.Contains("Сид: -2147483648", frame.Text.Split('\n')[0]);
    }

    [Theory]
    [InlineData(42, 16, 2)]
    [InlineData(75, 18, 2)]
    [InlineData(76, 16, 4)]
    [InlineData(80, 24, 4)]
    [InlineData(120, 36, 4)]
    public void ClassGridShowsEveryNameAndTheSelectedOpening(int width, int height, int columns)
    {
        var classes = Enum.GetValues<CharacterClassEnum>();
        var page = TitleScreen.Classes(37);
        Assert.Equal(8, page.Options.Count);
        foreach (var kind in classes)
        {
            var frame = Layout.Render(page, (int)kind, 0, width, height, false);
            Assert.All(classes, c => Assert.Contains($"{(int)c + 1} {Archetypes.For(c).Name}", frame.Text));
            var profile = Archetypes.For(kind);
            Assert.Contains(profile.Style, frame.Text);
            Assert.Contains(Skill.Get(profile.First).Name, frame.Text);
            Assert.Contains(Skill.Get(profile.Second).Name, frame.Text);
            Assert.Contains(Rhythm.For(kind).Resource, frame.Text);
            string details = string.Join('\n', page.Details((int)kind).Select(line => line.Text));
            Assert.Contains(profile.Opening, details);
            Assert.All(Talents.Paths(kind), path => Assert.Contains(Talents.Describe(path).Name, details));
            var terminal = new ScriptedTerminal($"{(int)kind + 1}") { Width = width, Height = height };
            Assert.Equal((int)kind, new Menu(terminal).Choose(page));
        }
        var arrows = new ScriptedTerminal("ы", "в", "") { Width = width, Height = height };
        Assert.Equal(columns + 1, new Menu(arrows).Choose(page));
    }

    [Fact]
    public void EveryClassAndEveryActiveSkillHasDistinctArt()
    {
        var heroes = Enum.GetValues<CharacterClassEnum>().Select(Sprites.Hero).ToArray();
        Assert.Equal(8, heroes.Distinct().Count());
        Assert.All(heroes, hero =>
        {
            Assert.InRange(hero.Width, 1, 15);
            Assert.InRange(hero.Height, 1, 7);
        });
        var emblems = Enum.GetValues<SkillId>().Where(id => id != SkillId.Basic)
            .Select(id => SkillScene.Portrait(id).Image).ToArray();
        Assert.Equal(38, emblems.Distinct().Count());
        Assert.All(emblems, image =>
        {
            Assert.InRange(image.Width, 1, 10);
            Assert.InRange(image.Height, 1, 4);
        });
    }
}
