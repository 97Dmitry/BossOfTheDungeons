using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Tests.Desktop;

public class DesktopTests
{
    [Theory]
    [InlineData(1440, 810)]
    [InlineData(1024, 768)]
    [InlineData(2560, 1080)]
    [InlineData(421, 809)]
    public void LetterboxCannotConfirmAnAction(int width, int height)
    {
        var box = Stage.Fit(width, height);
        Assert.True(new Rectangle(0, 0, width, height).Contains(box));
        Assert.Null(Stage.Map(box, new Point(box.Left - 1, box.Top)));
        Assert.Null(Stage.Map(box, new Point(box.Left, box.Top - 1)));
        Assert.Null(Stage.Map(box, new Point(box.Right, box.Bottom)));
        var center = Stage.Map(box, box.Center);
        Assert.True(center.HasValue);
        Assert.InRange(center.Value.X, Stage.Width / 2 - 2, Stage.Width / 2);
        Assert.InRange(center.Value.Y, Stage.Height / 2 - 2, Stage.Height / 2);
        Assert.Null(Stage.Map(Stage.Fit(0, 0), Point.Zero));
    }

    [Fact]
    public void DemoUsesTheRealCampaignAndCannotReplaceASave()
    {
        Assert.Null(Launch.Parse(["--demo", "--save", "test.sqlite"]));
        Assert.Null(Launch.Parse(["--save", "test.sqlite", "--demo"]));
        Assert.Null(Launch.Parse(["--seed", "37", "--demo"]));
        Assert.Null(Launch.Parse(["--no-save", "--save", "test.sqlite"]));
        Assert.Null(Launch.Parse(["--capture", "test.sqlite"]));
        Assert.Null(Launch.Parse(["--seed", "oops"]));
        var settings = Assert.IsType<Launch>(Launch.Parse(["--demo", "--still"]));
        Assert.False(settings.Save);
        using var session = CampaignSession.Open();
        var game = settings.Begin(session);
        Assert.Equal(Screen.Battle, game.Screen);
        Assert.Equal(2, game.Run!.DisplayDepth);
        Assert.Equal(37, game.Run.Seed);
        Assert.Equal(Command.Attack(SkillId.FireBall), game.Action);
        Assert.Equal([29, 35], game.Preview!.Next.Enemies.Select(e => e.Health));
        game.Confirm();
        Assert.Equal([24, 30], game.Run.Battle!.Enemies.Select(e => e.Health));
    }
}
