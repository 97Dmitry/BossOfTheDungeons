using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Persistence;
using BossOfTheDungeons.Tests.Simulation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class BattlePracticeTests
{
    [Fact]
    public void ReplayingTheFirstRoomAfterOpeningTheAtlasStillShowsTheGates()
    {
        var run = AtlasCheckpoint.Open();
        var review = new BattleReview(run, run.Encounters[0]);
        var trial = Assert.IsType<BattlePractice>(review.Practice(0));
        Assert.Equal(Region.Atlas, Scenery.At(null, run, null));
        Assert.Equal(Region.Gates, Scenery.At(trial.Battle.Room, run, null));
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void PractisingTheSecondActionKeepsTheOriginalRecordingAndCursor(int width, int height)
    {
        using var file = new SaveFile();
        using var session = CampaignSession.Open();
        var store = file.Store;
        store.Write(Launch.Parse(["--demo"])!.Begin(session).Run!);
        string path = Path.ChangeExtension(store.Location, ".botd");
        BattleRecordingFile.Export(store.Location, path, 1);
        File.Delete(store.Location);
        byte[] bytes = File.ReadAllBytes(path);
        using var client = new GameClient(Launch.Parse(["--watch-battle", path])!);
        var game = client.Solo!;
        var input = new Controls();
        var size = Stage.Fit(width, height);
        void Press(Keys key) => input.Read(client, size, new KeyboardState(key), default, true, default);
        void Click(Rectangle button)
        {
            var p = button.Center;
            var mouse = new MouseState(p.X * width / Stage.Width, p.Y * height / Stage.Height,
                0, ButtonState.Pressed, 0, 0, 0, 0);
            input.Read(client, size, default, mouse, true, default);
            input.Read(client, size, default, default, true, default);
        }

        Press(Keys.Down);
        var rows = game.Choices;
        var second = rows[2].Replay!;
        Assert.True(game.CanPractice);
        Assert.False(game.CanContinueBattle);
        Click(MenuPainter.Practice);
        Assert.Equal(Screen.Battle, game.Screen);
        Assert.Null(game.Run);
        Assert.Equal(1, game.Practice!.Start);
        Assert.Equal(second.Command, game.Action);
        Assert.Equal(second.Before.Mana, game.Practice.Battle.Mana);
        Assert.NotNull(game.Preview);
        Press(Keys.Enter);
        Assert.Equal(Screen.PracticeResult, game.Screen);
        Assert.Equal(second.Result.Events, game.LastTurn!.Result.Events);
        Assert.True(game.Practice.Battle.Won);
        Assert.Contains("совпали", game.Choices[0].Detail);

        Click(BattlePainter.Undo);
        Assert.Equal(Screen.Battle, game.Screen);
        Assert.Equal(0, game.Practice.Count);
        Press(Keys.Enter);
        Click(BattlePainter.Retry);
        Assert.Equal(0, game.Practice.Count);
        Assert.Equal(second.Before.Mana, game.Practice.Battle.Mana);
        Press(Keys.Escape);
        Assert.Null(game.Practice);
        Assert.Equal(Screen.Review, game.Screen);
        Assert.Same(rows, game.Choices);
        Assert.Equal(2, game.Selected);
        Press(Keys.T);
        Press(Keys.Enter);
        Press(Keys.Escape);
        Assert.Equal(Screen.Review, game.Screen);
        Assert.Equal(2, game.Selected);
        Assert.True(client.Flush());
        Assert.False(File.Exists(store.Location));
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }

    [Fact]
    public void ContinuingAnUnfinishedRecordingStartsAfterBothEnemyReplies()
    {
        using var session = CampaignSession.Open();
        var run = Launch.Parse(["--demo"])!.Begin(session).Run!;
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.FireBall))));
        var game = Journey.WatchBattle(BattleRecording.Capture(new SavedRun(run)));
        var input = new Controls();
        var bounds = Stage.Fit(1280, 720);
        void Pad(Buttons key = 0, float right = 0, float left = 0) => input.Read(game, bounds, default, default, true,
            new GamePadState(Vector2.Zero, Vector2.Zero, left, right, key));
        Assert.True(game.CanContinueBattle);
        Assert.False(MenuPainter.Practice.Intersects(MenuPainter.ContinueBattle));
        Assert.False(MenuPainter.ContinueBattle.Intersects(MenuPainter.Replay(game)));
        Pad();
        Pad(right: 1);
        Assert.Equal(Screen.Battle, game.Screen);
        Assert.Equal("Тихий ход", game.Title);
        Assert.Equal("RT   Доиграть", input.Hints("G   Доиграть"));
        Assert.Equal("LB   Отменить", input.Hints("U   Отменить"));
        Assert.Equal(1, game.Practice!.Start);
        Assert.Equal(49, game.Practice.Battle.Life);
        Assert.Equal([24, 30], game.Practice.Battle.Enemies.Select(e => e.Health));
        Pad(Buttons.DPadRight);
        Assert.Equal(1, game.Target);
        Pad(Buttons.Y);
        Assert.Equal(Screen.Inspect, game.Screen);
        Pad(Buttons.B);
        Assert.Equal(1, game.Target);
        Pad(Buttons.A);
        Assert.Equal(1, game.Practice.Count);
        Pad(Buttons.Back);
        Assert.Equal(Screen.Log, game.Screen);
        Assert.Equal(Command.Attack(SkillId.Basic, 1), Assert.Single(game.Choices).Replay!.Command);
        Pad(Buttons.B);
        Pad(Buttons.LeftShoulder);
        Assert.Equal(0, game.Practice.Count);
        Assert.Equal(49, game.Practice.Battle.Life);
        Pad(Buttons.B);
        Assert.True(game.CanPractice);
        Pad(Buttons.Y);
        Assert.Equal(0, game.Practice!.Start);
        Assert.Equal(Command.Attack(SkillId.FireBall), game.Action);
        Pad(Buttons.A);
        Assert.Equal(49, game.Practice.Battle.Life);
        Pad(left: 1);
        Assert.Equal(60, game.Practice.Battle.Life);
        Assert.Equal(0, game.Practice.Count);
    }

    [Fact]
    public void TheContinueButtonStartsAfterTheGuardWithoutTurningOnAnimations()
    {
        var run = Campaign.Start("Кир", CharacterClassEnum.Mage, 11);
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        using var file = new SaveFile();
        file.Store.Write(run);
        string path = Path.ChangeExtension(file.Store.Location, ".botd");
        BattleRecordingFile.Export(file.Store.Location, path);
        using var client = new GameClient(Launch.Parse(["--watch-battle", path, "--still"])!);
        var game = client.Solo!;
        var input = new Controls();
        var bounds = Stage.Fit(1920, 1080);
        var p = MenuPainter.ContinueBattle.Center;
        var mouse = new MouseState(p.X * bounds.Width / Stage.Width, p.Y * bounds.Height / Stage.Height,
            0, ButtonState.Pressed, 0, 0, 0, 0);
        Assert.Equal(Playback.None, input.Read(client, bounds, default, mouse, true, default));
        Assert.True(client.Still);
        Assert.True(game.Practice!.Battle.Guarded);
        int charges = game.Practice.Battle.Flasks;
        game.Select(game.Choices.Count - 1);
        Assert.Equal(Command.Flask, game.Action);
        game.Confirm();
        Assert.Equal(charges - 1, game.Practice.Battle.Flasks);
        input.Read(client, bounds, new KeyboardState(Keys.U), default, true, default);
        Assert.Equal(charges, game.Practice.Battle.Flasks);
        Assert.Equal(Command.Flask, game.Action);
        Assert.Equal(0, game.Practice.Count);
        game.Back();
        Assert.Equal(1, game.Selected);
        input.Read(client, bounds, new KeyboardState(Keys.G), default, true, default);
        Assert.True(game.Practice!.Battle.Guarded);
    }

    [Fact]
    public void APracticeFromTheOpeningUsesTheSelectedTargetAndNeverChangesTheSave()
    {
        using var file = new SaveFile();
        using var session = CampaignSession.Open();
        var store = file.Store;
        var run = Launch.Parse(["--demo"])!.Begin(session).Run!;
        store.Write(run);
        byte[] bytes = File.ReadAllBytes(store.Location);
        using var client = new GameClient(Launch.Parse(["--review", store.Location, "--still"])!);
        var game = client.Solo!;
        game.Confirm();
        Assert.Equal("До первого хода", Assert.Single(game.Choices).Name);
        Assert.True(game.CanPractice);
        Assert.False(game.CanContinueBattle);
        var initial = game.Run!.Battle;
        game.StartPractice();
        game.Aim(1);
        game.Confirm();
        Assert.Equal(Command.Attack(SkillId.Basic, 1), game.LastTurn!.Command);
        Assert.NotNull(game.Practice);
        game.Back();
        Assert.Same(initial, game.Run.Battle);
        Assert.Equal(run.History.Count, game.Run.History.Count);
        game.Back();
        Assert.Equal("Разбор боёв", game.Title);
        Assert.True(client.Flush());
        Assert.Equal(bytes, File.ReadAllBytes(store.Location));
    }

    [Fact]
    public void TheComparedGuardBecomesTheFirstChoiceAndTheOriginalTurnStaysReplayable()
    {
        using var session = CampaignSession.Open();
        var run = Launch.Parse(["--demo"])!.Begin(session).Run!;
        var game = Journey.WatchBattle(BattleRecording.Capture(new SavedRun(run), 1));
        game.Adjust(1);
        var selected = game.Choices[game.Selected];
        game.StartPractice();
        Assert.Equal(Command.Guard, game.Action);
        Assert.Equal(0, game.Practice!.Count);
        game.Confirm();
        Assert.Equal(Command.Guard, game.LastTurn!.Command);
        game.Back();
        Assert.Same(selected, game.Choices[game.Selected]);
        Assert.Equal(Command.Attack(SkillId.FireBall), selected.Replay!.Command);
    }

    [Fact]
    public void ADeadlyOpeningAndAPartyVoteCannotStartSoloPractice()
    {
        var (run, order) = PrayerReplayTests.BeforeDeadlyOpening();
        Assert.True(run.Play(order));
        var party = PartyReplayTests.Fight(3);
        foreach (var source in new[] { new SavedRun(run), new SavedRun(PartyHistory.Journal(party)) })
        {
            var game = Journey.WatchBattle(BattleRecording.Capture(source));
            Assert.False(game.CanPractice);
            Assert.False(game.CanContinueBattle);
            game.StartPractice();
            game.StartPractice(continueBattle: true);
            Assert.Equal(Screen.Review, game.Screen);
            Assert.Null(game.Practice);
        }
    }
}
