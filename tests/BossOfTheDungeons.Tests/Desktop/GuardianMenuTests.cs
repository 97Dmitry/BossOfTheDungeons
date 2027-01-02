using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class GuardianMenuTests
{
    private static Campaign Guardian()
    {
        var run = Campaign.Start("Игнат", CharacterClassEnum.Warrior, 37);
        run.Hero.GuardiansDefeated = 4;
        run.Hero.Gold = 85;
        Assert.True(run.Hero.Specialize(Ascendancy.Guardian, Dungeon.CampaignDepth));
        return run;
    }

    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(75, 24, false)]
    [InlineData(76, 16, true)]
    [InlineData(120, 36, false)]
    public void TheTerminalPagesThroughThreeBranchesAndCancellingCostsNothing(int width, int height, bool ascii)
    {
        var run = Guardian();
        var terminal = new ScriptedTerminal("right", "right", "right", "1", "0", "0")
        { Width = width, Height = height, Ascii = ascii };
        PathScreen.Open(new Session(run, new Menu(terminal), () => Assert.Fail("Просмотр не меняет поход.")));
        for (int i = 0; i < 3; i++)
            Assert.Contains($"{i + 1}/3", terminal.Frames[i]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[3]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[5]);
        Assert.Equal(4, run.Hero.PathPoints);
        Assert.Empty(run.History);
    }

    [Fact]
    public void TheGalleryShowsEveryTalentBeforeCommittingToThePath()
    {
        var hero = Character.Create("Игнат", CharacterClassEnum.Warrior);
        var page = Growth.Path(hero).Rows.Single(c => c.Order == new Decision.Specialize(Ascendancy.Guardian));
        foreach (var id in PathTalents.For(Ascendancy.Guardian))
        {
            page = page.Adjust!(1);
            Assert.Contains(PathTalents.Describe(id).Name, page.Detail);
            Assert.Contains(PathTalents.Describe(id).Effect, page.Detail);
            Assert.NotNull(page.Confirmation);
        }
        Assert.Equal(Ascendancy.None, hero.Path);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void PointingAtAnUpgradeOrChangingBranchesCannotSpendTheFirstPoint(int width, int height)
    {
        var run = Campaign.Start("Игнат", CharacterClassEnum.Warrior, 105);
        foreach (var action in EchoCheckpoint.Through(5).TakeWhile(d => d is not Decision.Specialize))
            Assert.True(run.Play(action));
        Assert.True(run.Play(new Decision.Specialize(Ascendancy.Guardian)));
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, -1);
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == "Путь героя"));
        game.Confirm();
        Assert.True(DisciplineMap.Visible(game));
        var input = new Controls();
        var screen = Stage.Fit(width, height);
        var ids = PathTalents.For(Ascendancy.Guardian);
        for (int i = 0; i < ids.Length; i++)
        {
            var centre = DisciplineMap.Tile(i).Center;
            var click = new MouseState(centre.X * width / Stage.Width, centre.Y * height / Stage.Height,
                0, ButtonState.Pressed, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
            input.Read(game, screen, default, click, true);
            Assert.Equal(new Decision.Train(ids[i]), game.Choices[game.Selected].Order);
            input.Read(game, screen, default, default, true);
        }
        input.Read(game, screen, new KeyboardState(Keys.Right), default, true);
        Assert.Equal(new Decision.Train(Discipline.ShieldHook), game.Choices[game.Selected].Order);
        input.Read(game, screen, new KeyboardState(Keys.R), default, true);
        Assert.IsType<Decision.RefundPath>(game.Choices[game.Selected].Order);
        Assert.Empty(run.Hero.Disciplines);
        Assert.Equal(1, run.Hero.PathPoints);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(120, 36)]
    public void TheFourthChoiceNamesTheLostTalentAndTheRefundShowsEverythingThatWillBeRemoved(int width, int height)
    {
        var run = Guardian();
        var hero = run.Hero;
        foreach (var id in new[] { Discipline.Shelter, Discipline.Mirror, Discipline.Intercept })
            Assert.True(run.Play(new Decision.Train(id)));
        var fork = Growth.Path(hero).Rows.Single(c => c.Order == new Decision.Train(Discipline.StandFirm));
        Assert.Contains("Передышка", fork.Detail);
        Assert.Contains("Передышка", fork.Confirmation);
        Assert.Contains("Гул бастиона", fork.Detail);

        var terminal = new ScriptedTerminal("right", "4", "2", "5", "r", "0", "0") { Width = width, Height = height };
        PathScreen.Open(new Session(run, new Menu(terminal), () => { }));
        Assert.Contains("Передышка", terminal.Frames[2]);
        Assert.Contains("Устоять", terminal.Frames[4]);
        Assert.Contains("40 золота", terminal.Frames[5]);
        Assert.True(hero.Has(Discipline.StandFirm));
        Assert.False(hero.Has(Discipline.Relief));
        var options = Growth.Path(hero).Rows;
        Assert.Contains("Устоять", options.Single(c => c.Order == new Decision.Train(Discipline.Relief)).Blocked);
        var refund = options.Single(c => c.Order is Decision.RefundPath);
        Assert.Equal(refund.Detail, refund.Confirmation);
        foreach (var id in hero.Disciplines)
            Assert.Contains(PathTalents.Describe(id).Name, refund.Detail);
        Assert.Contains("45 золота", refund.Detail);
        Assert.Contains("снаряжение", refund.Detail);
        Assert.Equal(85, hero.Gold);
        Assert.Equal(0, hero.PathPoints);
    }
}
