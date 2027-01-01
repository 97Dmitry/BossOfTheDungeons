using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Persistence;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class PartyPracticeTests
{
    [Fact]
    public void TheHostWaitsForThePartnerBeforeEnemyCardsCanSelectAnAttack()
    {
        var battle = BattleRecordingFile.Read(BattleExamples.PathTo("brace"));
        var waiting = new PartyRoom(battle, 1, new PartyBoard()).HostView();
        var enemy = RoomPainter.Card(0, 1).Center;
        Assert.Equal("Ждём отряд", RoomPainter.TurnLabel(waiting, waiting.Battle!));
        Assert.Equal(-1, RoomPainter.CardChoice(waiting, enemy));

        var game = Journey.WatchBattle(battle);
        game.StartPractice();
        var view = game.PartyPractice!.View;
        Assert.Equal("Ваш ход", RoomPainter.TurnLabel(view, view.Battle!));
        Assert.Equal("hit:basic:0", view.Choices[RoomPainter.CardChoice(view, enemy)].Id);
        game.Confirm();
        var offer = game.PartyPractice.View;
        Assert.Equal("Ваш голос", RoomPainter.TurnLabel(offer, offer.Battle!));
        Assert.Equal(-1, RoomPainter.CardChoice(offer, enemy));
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void ThePartnerCardSelectsDefenceButOnlyThePartnersVoteSpendsMana(int width, int height)
    {
        var source = PartyReplayTests.Fight(3);
        int actor = source.Battle!.ActiveSeat!.Value;
        int partner = (actor + 1) % 3;
        var game = Journey.WatchBattle(BattleRecording.Capture(new SavedRun(PartyHistory.Journal(source))));
        var input = new Controls();
        var bounds = Stage.Fit(width, height);
        void Click(Rectangle target)
        {
            var point = target.Center;
            var mouse = new MouseState(point.X * width / Stage.Width, point.Y * height / Stage.Height,
                0, ButtonState.Pressed, 0, 0, 0, 0);
            input.Read(game, bounds, default, mouse, true);
            input.Read(game, bounds, default, default, true);
        }

        Assert.False(game.CanContinueBattle);
        Click(MenuPainter.Practice);
        var local = Assert.IsType<LocalPartyPractice>(game.PartyPractice);
        Assert.Null(game.Practice);
        Assert.Equal(actor, local.View.Seat);
        var motion = new PartyMotion();
        motion.Update(local.View, 0, false);
        Click(RoomPainter.Card(~partner, 3));
        Assert.Equal($"brace:{partner}", local.View.Choices[game.Selected].Id);
        Click(RoomPainter.Preview);
        Assert.Equal(Screen.PartyNotes, game.Screen);
        Assert.Contains(game.Choices, choice => choice.Detail.Contains("сохраняет очередь"));
        Click(RoomPainter.CloseReport);
        Assert.Null(local.Practice.Run.Pending);
        int before = local.View.Battle!.Heroes[partner].Mana;
        Click(RoomPainter.Accept);
        Assert.Equal(partner, local.View.Seat);
        Assert.NotNull(local.View.Battle!.Brace);
        Assert.Equal(before, local.View.Battle.Heroes[partner].Mana);
        Click(RoomPainter.Option(1));
        Click(RoomPainter.Accept);
        Assert.Equal(actor, local.View.Seat);
        Assert.Equal(0, local.Practice.Count);
        Assert.Equal(before, local.View.Battle!.Heroes[partner].Mana);
        Click(RoomPainter.Accept);
        motion.Update(local.View, 0, false);
        Assert.Null(motion.Film);
        Assert.Equal(partner, local.View.Seat);
        Click(RoomPainter.Accept);
        motion.Update(local.View, 0, false);
        Assert.Equal(Gesture.Brace, motion.Film!.Current.Gesture);
        Assert.Equal(1, local.Practice.Count);
        Assert.Equal(before - BracePlan.ManaCost, local.View.Battle!.Heroes[partner].Mana);
        Click(RoomPainter.Compare);
        Assert.Contains(game.Choices, choice => choice.Detail.Contains("Бой не завершён"));
        Click(RoomPainter.CloseReport);
        Click(BattlePainter.Undo);
        motion.Update(local.View, 0, false);
        Assert.Null(motion.Film);
        Assert.Equal(before, local.View.Battle!.Heroes[partner].Mana);
        Assert.Equal($"brace:{partner}", local.View.Choices[game.Selected].Id);
        Click(RoomPainter.Back);
        Assert.Equal(Screen.Review, game.Screen);
        Assert.Single(game.Choices);
        Assert.Null(game.PartyPractice);
    }

    [Fact]
    public void ContinuingWithTheTriggerKeepsTheRecordedDefenceAndPreventsUndoAcrossIt()
    {
        var recording = BattleRecordingFile.Read(BattleExamples.PathTo("brace"));
        var source = recording.Party!;
        var order = Assert.IsType<PartyDecision.Brace>(source.History[^2]);
        var game = Journey.WatchBattle(recording);
        var input = new Controls();
        void Pad(Buttons key = 0, float left = 0, float right = 0) =>
            input.Read(game, Stage.Fit(1280, 720), default, default, true,
                new GamePadState(Vector2.Zero, Vector2.Zero, left, right, key));
        Pad();
        Assert.True(game.CanContinueBattle);
        Pad(right: 1);
        var trial = game.PartyPractice!.Practice;
        Pad(Buttons.LeftShoulder);
        Assert.Equal(source.History, trial.Run.History);
        Assert.Equal(source.Battle!.ActiveSeat, game.PartyPractice.View.Seat);
        Pad(Buttons.Y);
        Assert.Equal(Screen.PartyNotes, game.Screen);
        Pad(Buttons.B);
        Pad(Buttons.X);
        Assert.Equal("Сравнение с записью", game.Title);
        Pad(Buttons.B);
        Pad(Buttons.Back);
        Assert.Equal("Сведения об отряде", game.Title);
        Pad(Buttons.B);
        Pad(Buttons.A);
        Assert.Equal(1, trial.Count);
        Pad(left: 1);
        Assert.Equal(0, trial.Count);
        Assert.Equal(source.History, trial.Run.History);
        Pad(Buttons.B);
        Pad(Buttons.Y);
        Assert.Equal(order.Seat, game.PartyPractice!.View.Seat);
        Assert.Equal($"brace:{order.Partner}", game.PartyPractice.View.Choices[game.Selected].Id);
    }

    [Fact]
    public void TheRescuedMageGetsControlOnlyAfterTheVipersReply()
    {
        var recording = BattleRecordingFile.Read(BattleExamples.PathTo("spark"));
        var game = Journey.WatchBattle(recording);
        game.Select(game.Choices.Count - 1);
        game.StartPractice();
        var local = game.PartyPractice!;
        var motion = new PartyMotion();
        motion.Update(local.View, 0, false);
        game.Confirm();
        game.Confirm();
        motion.Update(local.View, 0, false);
        Assert.Null(motion.Film);
        Assert.Equal(0, local.View.Battle!.Heroes[2].Life);
        Assert.Equal(-1, RoomPainter.CardChoice(local.View, RoomPainter.Card(~2, 3).Center));
        game.Confirm();
        motion.Update(local.View, 0, false);
        Assert.Equal(2, local.View.Seat);
        Assert.Equal(14, local.View.Battle!.Heroes[2].Life);
        var revival = Assert.Single(motion.Film!.Marks, mark => mark.Event.Kind == EventKind.Revived);
        Assert.Equal(~2, revival.Target);
        Assert.Equal(22, revival.Event.Amount);
    }

    [Fact]
    public void ReplayingTheLastRescueVoteRequiresTheFallenPlayersAnswerAndRestoresTheSparkOnUndo()
    {
        using var file = new SaveFile();
        file.Store.CreateNetwork(NetworkJournalJson.Instance.Decode(ExampleSave.Open("revival.json").Journal!));
        var save = file.Store.Location;
        var bytes = File.ReadAllBytes(save);
        using var client = new GameClient(Launch.Parse(["--review", save, "--still"])!);
        var game = client.Solo!;
        var input = new Controls();
        void Press(Keys key)
        {
            input.Read(client, Stage.Fit(1920, 1080), new KeyboardState(key), default, true, default);
            input.Read(client, Stage.Fit(1920, 1080), default, default, true, default);
        }
        // The SQLite review is newest first. Two attacks follow the last vote.
        game.Select(2);
        var rows = game.Choices;
        Assert.Contains("За предложение", rows[2].Name);
        Press(Keys.T);
        var local = game.PartyPractice!;
        Assert.Equal("revive:2", local.View.Choices[game.Selected].Id);
        Assert.Equal(game.Selected, RoomPainter.CardChoice(local.View, RoomPainter.Card(~2, 3).Center));
        Press(Keys.P);
        Assert.Contains(game.Choices, choice => choice.Detail.Contains("Искра жизни"));
        Press(Keys.Escape);
        Press(Keys.Enter);
        Assert.Equal(0, local.View.Seat);
        Assert.Contains("Огонь", game.Choices[0].Detail);
        Press(Keys.Enter);
        Assert.Equal(2, local.View.Seat);
        int sparks = local.Practice.Run.Heroes[0].Count(Rescue.Spark);
        Assert.Equal(0, local.View.Battle!.Heroes[2].Life);
        Press(Keys.U);
        Assert.Null(local.Practice.Run.Pending);
        Assert.Equal(sparks, local.Practice.Run.Heroes[0].Count(Rescue.Spark));
        Press(Keys.Enter);
        Press(Keys.Enter);
        Press(Keys.Enter);
        Assert.Equal(1, local.Practice.Count);
        Assert.Equal(sparks - 1, local.Practice.Run.Heroes[0].Count(Rescue.Spark));
        Assert.True(local.Practice.Run.Battle!.Members[2].Raised);
        Assert.Equal(0, local.View.Seat);
        Assert.Contains(local.View.Battle!.Events, entry => entry is { Kind: EventKind.Revived, Seat: 2 });
        Press(Keys.U);
        Assert.Equal(0, local.View.Battle!.Heroes[2].Life);
        Assert.Equal(sparks, local.Practice.Run.Heroes[0].Count(Rescue.Spark));
        Press(Keys.Escape);
        Assert.Equal(2, game.Selected);
        Assert.Same(rows, game.Choices);
        Assert.Null(client.Network);
        Assert.True(client.Flush());
        Assert.Equal(bytes, File.ReadAllBytes(save));
    }

    [Fact]
    public void RepeatingTheKillingBlowShowsBothEndingsAndNeverWritesToTheRecording()
    {
        using var file = new SaveFile();
        file.Store.CreateNetwork(NetworkJournalJson.Instance.Decode(ExampleSave.Open("party.json").Journal!));
        var path = Path.ChangeExtension(file.Store.Location, ".botd");
        BattleRecordingFile.Export(file.Store.Location, path);
        var bytes = File.ReadAllBytes(path);
        using var client = new GameClient(Launch.Parse(["--watch-battle", path])!);
        var game = client.Solo!;
        var rows = game.Choices;
        game.Select(rows.Count - 1);
        Assert.False(game.CanContinueBattle);
        game.StartPractice();
        game.Confirm();
        Assert.Equal(Screen.PartyResult, game.Screen);
        Assert.Contains(game.Choices, row => row.Detail.Contains("Запись · Победа"));
        Assert.Contains(game.Choices, row => row.Detail.Contains("Проба · Победа"));
        var result = game.PartyPractice!.View.FinalBattle!;
        Assert.All(result.Enemies, enemy => Assert.Equal(0, enemy.Health));
        game.UndoPractice();
        Assert.Equal(Screen.PartyPractice, game.Screen);
        game.Confirm();
        Assert.Equal(result.Events, game.PartyPractice.View.FinalBattle!.Events);
        game.RetryPractice();
        Assert.Equal(0, game.PartyPractice.Practice.Count);
        game.Confirm();
        game.Confirm();
        Assert.Equal(rows.Count - 1, game.Selected);
        Assert.Same(rows, game.Choices);
        Assert.Null(game.PartyPractice);
        Assert.False(game.Exiting);
        Assert.True(client.Flush());
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }
}
