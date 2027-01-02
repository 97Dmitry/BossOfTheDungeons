using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;
using Point = Microsoft.Xna.Framework.Point;
using Rectangle = Microsoft.Xna.Framework.Rectangle;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public class ClientTests
{
    private static readonly Rectangle ScreenBounds = Stage.Fit(1440, 810);

    private static MouseState Mouse(Point p, bool down = false) => new(p.X, p.Y, 0,
        down ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released,
        ButtonState.Released, ButtonState.Released, ButtonState.Released);

    [Fact]
    public void MovingToApplyDoesNotChangeClassAndHoldingApplyDoesNotEnterARoom()
    {
        using var session = CampaignSession.Open();
        var game = new Journey(session, 37);
        var input = new Controls();
        input.Read(game, ScreenBounds, default, Mouse(Stage.Option(2).Center, true), true);
        input.Read(game, ScreenBounds, default, Mouse(Stage.Option(3).Center), true);
        Assert.Equal(2, game.Selected);
        Assert.Null(game.Run);
        input.Read(game, ScreenBounds, default, Mouse(Stage.Accept.Center, true), true);
        input.Read(game, ScreenBounds, default, Mouse(Stage.Accept.Center, true), true);
        Assert.Equal(CharacterClassEnum.Mage, game.Run!.Hero.Class);
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.Empty(game.Run.History);
    }

    [Fact]
    public void RepeatedFramesAndFocusChangesCannotCommitATurnTwice()
    {
        using var session = CampaignSession.Open();
        var game = Launch.Parse(["--demo"])!.Begin(session);
        var input = new Controls();
        var enter = new KeyboardState(Keys.Enter);
        var count = game.Run!.History.Count;
        input.Read(game, ScreenBounds, enter, default, false);
        input.Read(game, ScreenBounds, enter, default, true);
        input.Read(game, ScreenBounds, default, Mouse(Stage.Target(1, 2).Center, true), true);
        Assert.Equal(1, game.Target);
        Assert.Equal(count, game.Run.History.Count);
        input.Read(game, ScreenBounds, enter, default, true);
        input.Read(game, ScreenBounds, enter, default, true);
        Assert.Equal(count + 1, game.Run.History.Count);
        Assert.Equal(49, game.Run.Battle!.Life);
    }

    [Fact]
    public void CrossingOtherIconsOnTheWayToApplyDoesNotConsumeTheFlask()
    {
        using var session = CampaignSession.Open();
        var game = Launch.Parse(["--demo"])!.Begin(session);
        var input = new Controls();
        game.Select(0);
        int count = game.Choices.Count;
        input.Read(game, ScreenBounds, default, Mouse(Stage.Skill(1, count).Center, true), true);
        for (int i = 2; i < count; i++)
            input.Read(game, ScreenBounds, default, Mouse(Stage.Skill(i, count).Center), true);
        Assert.Equal(Command.Attack(SkillId.FireBall), game.Action);
        Assert.Contains("Поджог", game.Choices[game.Selected].Hint);
        int flasks = game.Run!.Battle!.Flasks;
        input.Read(game, ScreenBounds, default, Mouse(Stage.Apply.Center, true), true);
        Assert.Equal(flasks, game.Run.Battle!.Flasks);
        Assert.Equal([24, 30], game.Run.Battle.Enemies.Select(e => e.Health));
        game.Confirm();
        game.Empower();
        Assert.Equal(ActionKind.Empower, game.Action!.Value.Kind);
        Assert.Contains("Мана 3", game.Choices[game.Selected].Hint);
        Assert.Equal(4, game.Run.Battle.Mana);
        Assert.Equal(5, game.Preview!.Next.Mana);
    }

    [Fact]
    public void ALinkedFireballDoesNotPromiseSuppressedBurn()
    {
        using var session = CampaignSession.Open();
        Assert.True(session.Start("Искра", CharacterClassEnum.Mage, 37));
        Assert.Equal(DecisionStatus.Accepted, session.Play(new Decision.Unlink(Support.Thrift)).Status);
        Assert.Equal(DecisionStatus.Accepted, session.Play(new Decision.Link(Support.Brutality, SkillId.FireBall)).Status);
        Assert.Equal(DecisionStatus.Accepted, session.Play(new Decision.Enter(Route.Shelter)).Status);
        var game = new Journey(session, 37);
        game.Select(1);
        Assert.NotNull(game.Preview);
        Assert.DoesNotContain("Поджог", game.Choices[game.Selected].Hint);
    }

    [Fact]
    public void TheTerminalCanUseAShortcutOpenedInMonoGameAndKeepTheRootForLater()
    {
        var directory = Directory.CreateTempSubdirectory("botd-talents-");
        try
        {
            var store = new SaveStore(Path.Combine(directory.FullName, "game.sqlite"));
            var camp = EchoCheckpoint.Before(17);
            Assert.True(camp.Play(new Decision.Refund()));
            foreach (var id in new[] { Talent.Might, Talent.Edge, Talent.Crusher })
                Assert.True(camp.Play(new Decision.Learn(id)));
            store.Write(camp);

            void LearnInWindow(Talent id)
            {
                using var session = CampaignSession.Open(store);
                var game = new Journey(session, -1);
                game.Select(game.Choices.ToList().FindIndex(c => c.Name == "Таланты"));
                game.Confirm();
                game.Select(game.Choices.ToList().FindIndex(c => c.Order == new Decision.Learn(id)));
                game.Confirm();
                if (game.Screen == Screen.Confirmation)
                {
                    game.Select(1);
                    game.Confirm();
                }
                Assert.True(game.Run!.Hero.Has(id));
            }

            LearnInWindow(Talent.Meteor);
            var terminal = new ScriptedTerminal("1", "3", "g", "Зубчатая", "enter", "enter", "q");
            Assert.Equal(0, new Game(new Menu(terminal), store, null).Run());
            var after = store.Read()!;
            Assert.True(after.Hero.Has(Talent.SawEdge));
            Assert.False(after.Hero.Has(Talent.Temper));

            LearnInWindow(Talent.Temper);
            var final = store.Read()!;
            Assert.Equal(camp.AttemptId, final.AttemptId);
            Assert.True(final.Hero.Has(Talent.SawEdge));
            Assert.True(final.Hero.Has(Talent.Temper));
            Assert.Equal(camp.Hero.Points - 3, final.Hero.Points);
            Assert.Equal(camp.History.Count + 3, final.History.Count);
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConsoleAndDesktopCanTakeTurnsInTheSameSqliteBattle(bool castInWindow)
    {
        var directory = Directory.CreateTempSubdirectory("botd-shared-");
        try
        {
            var store = new SaveStore(Path.Combine(directory.FullName, "game.sqlite"));
            var start = new ScriptedTerminal("1", "3", "Искра", "3", "1", "1", "0", "4", "e",
                "1", "2", "2", "2", "1", "1", "", "q");
            Assert.Equal(0, new Game(new Menu(start), store, 37).Run());
            var original = store.Read()!;
            Assert.Equal(2, original.DisplayDepth);

            void Desktop(bool cast)
            {
                using var session = CampaignSession.Open(store);
                var game = new Journey(session, -1);
                Assert.Equal(Screen.Battle, game.Screen);
                Assert.Equal(original.AttemptId, game.Run!.AttemptId);
                if (cast)
                {
                    game.Select(1);
                    Assert.Equal([29, 35], game.Preview!.Next.Enemies.Select(e => e.Health));
                    game.Confirm();
                }
                Assert.Equal(49, game.Run.Battle!.Life);
                Assert.Equal([24, 30], game.Run.Battle.Enemies.Select(e => e.Health));
            }

            if (castInWindow) Desktop(true);
            var next = new ScriptedTerminal(castInWindow ? ["1", "q"] : ["1", "2", "q"]);
            Assert.Equal(0, new Game(new Menu(next), store, null).Run());
            Assert.Contains("49/78", next.Frames[^1]);
            if (!castInWindow) Desktop(false);
            var final = store.Read()!;
            Assert.Equal(original.AttemptId, final.AttemptId);
            Assert.Equal(original.History.Count + 1, final.History.Count);
            Assert.Equal(7, final.Battle!.Mana);
        }
        finally { directory.Delete(recursive: true); }
    }
}
