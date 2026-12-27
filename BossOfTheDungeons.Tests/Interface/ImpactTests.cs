using BossOfTheDungeons.GUI;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class ImpactTests
{
    [Theory]
    [InlineData(ActionKind.Attack)]
    [InlineData(ActionKind.Guard)]
    [InlineData(ActionKind.Flask)]
    public void MotionUsesOnlySettledValuesAndNeverObscuresForecast(ActionKind kind)
    {
        var hero = Hero();
        var before = Fight(hero, Foe());
        before.Life -= 15;
        var command = kind switch
        {
            ActionKind.Guard => Command.Guard,
            ActionKind.Flask => Command.Flask,
            _ => Command.Attack(SkillId.Basic, 0)
        };
        var result = Play(hero, before, command);
        var view = new BattleView(hero, result.Next, 17, 0, new PlayedTurn(before, command, result));
        var page = view.Build();
        string Render(Page p, int phase) => Layout.Render(p, 0, 0, 80, 24, false, phase: phase).Text;
        var animated = page with { PlayImpact = true };
        var still = Render(page, 0);
        Assert.Equal(still, Render(page, 5));
        Assert.Equal(still, Render(animated, BattleImpact.Frame(500)));
        string frame = Render(animated, BattleImpact.Frame(4 * BattleImpact.FrameTime));
        Assert.NotEqual(still, frame);
        Assert.Equal(still.Split('\n').Take(6), frame.Split('\n').Take(6));
        Assert.Equal(still.Split('\n').Skip(14), frame.Split('\n').Skip(14));
        if (kind == ActionKind.Attack)
            Assert.Contains($"−{before.Enemies[0].Health - result.Next.Enemies[0].Health}", frame);
    }

    [Fact]
    public void OnlyFirstReadFollowingANewMovePlaysTheImpact()
    {
        var run = Campaign.Start("Яр", CharacterClassEnum.Warrior, 37);
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        var terminal = new RecordingTerminal();
        new BattleScreen(new Session(run, new Menu(terminal), () => { })).Open();
        Assert.Equal([false, true, false, false], terminal.Impacts);
        Assert.Equal(2, run.History.Count);
    }

    private sealed class RecordingTerminal : ITerminal
    {
        public List<bool> Impacts { get; } = [];

        public Input Read(Page page, int selected, int scroll, bool editing = false)
        {
            Impacts.Add(page.PlayImpact);
            return new Input(Impacts.Count switch { 1 => Key.Pick, 2 => Key.Down, 3 => Key.Up, _ => Key.Quit });
        }
    }
}
