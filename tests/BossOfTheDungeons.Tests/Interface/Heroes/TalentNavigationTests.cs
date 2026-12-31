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
}
