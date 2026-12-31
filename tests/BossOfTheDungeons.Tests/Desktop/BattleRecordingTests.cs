using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Persistence;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class BattleRecordingTests
{
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void ComparingAnotherSkillKeepsTheRecordedTurnForReplayAndEscapeClosesTheWindow(int width, int height)
    {
        using var file = new SaveFile();
        using var session = CampaignSession.Open();
        var store = file.Store;
        store.Write(Launch.Parse(["--demo"])!.Begin(session).Run!);
        string path = Path.ChangeExtension(store.Location, ".botd");
        BattleRecordingFile.Export(store.Location, path, 1);
        File.Delete(store.Location);
        var bytes = File.ReadAllBytes(path);
        using var client = new GameClient(Launch.Parse(["--watch-battle", path])!);
        var game = Assert.IsType<Journey>(client.Solo);
        Assert.Null(game.Run);
        Assert.Equal(Screen.Review, game.Screen);
        Assert.Equal(3, game.Choices.Count);
        Assert.Equal("До первого хода", game.Choices[0].Name);
        Assert.Equal(1, game.Selected);
        var first = game.Choices[game.Selected];
        Assert.Equal(Command.Attack(SkillId.FireBall), first.Replay!.Command);
        Assert.Contains("Прогноз", first.Detail);

        var controls = new Controls();
        Playback Press(Keys key) => controls.Read(client, Stage.Fit(width, height), new KeyboardState(key), default, true, default);
        Press(Keys.Right);
        Assert.NotEqual(first.Detail, game.Choices[game.Selected].Detail);
        Assert.Same(first.Replay, game.Choices[game.Selected].Replay);
        Assert.Equal(Playback.Replay, Press(Keys.R));
        Assert.Equal(Playback.Replay, Press(Keys.Enter));
        var point = Stage.Accept.Center;
        var mouse = new MouseState(point.X * width / Stage.Width, point.Y * height / Stage.Height,
            0, ButtonState.Pressed, 0, 0, 0, 0);
        Assert.Equal(Playback.Replay, controls.Read(client, Stage.Fit(width, height), default, mouse, true, default));
        var film = new TurnFilm(first.Replay, game.ReviewHero!.Class);
        Assert.Equal(CharacterClassEnum.Mage, film.Class);
        Assert.True(film.Visible(TurnFilm.Hero));
        Press(Keys.Down);
        Assert.Equal(2, game.Selected);
        Press(Keys.D0);
        Assert.Equal(0, game.Selected);
        Assert.Equal(Playback.None, Press(Keys.R));
        Assert.Equal(Playback.None, Press(Keys.Enter));
        Assert.Equal(1, game.Selected);
        Press(Keys.F8);
        Assert.Equal(Playback.None, Press(Keys.R));
        Assert.Equal(Playback.None, Press(Keys.Enter));
        Assert.Equal(2, game.Selected);
        game.NewRun();
        Assert.Equal(Screen.Review, game.Screen);
        Press(Keys.Escape);
        client.Poll();
        Assert.True(client.Exiting);
        Assert.True(client.Flush());
        Assert.False(File.Exists(store.Location));
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }

    [Fact]
    public void LeavingBeforeTheSecondFightShowsOnlyTheOpeningAndEscapeClosesTheWindow()
    {
        using var file = new SaveFile();
        using var session = CampaignSession.Open();
        var store = file.Store;
        store.Write(Launch.Parse(["--demo"])!.Begin(session).Run!);
        var path = Path.ChangeExtension(store.Location, ".botd");
        BattleRecordingFile.Export(store.Location, path);
        using var client = new GameClient(Launch.Parse(["--watch-battle", path])!);
        var game = Assert.IsType<Journey>(client.Solo);
        Assert.Equal("Последний бой · №2", game.Title);
        Assert.Equal("Тихий ход · Бой не завершён", game.RecordingLabel);
        var opening = Assert.Single(game.Choices);
        Assert.Equal("До первого хода", opening.Name);
        Assert.Equal(0, game.Selected);
        Assert.Null(opening.Replay);
        Assert.False(game.CanReplayTurn);
        Assert.Equal("Выйти", game.AcceptLabel);
        var input = new Controls();
        var size = Stage.Fit(1280, 720);
        Assert.Equal(Playback.None, input.Read(client, size, new KeyboardState(Keys.R), default, true, default));
        input.Read(client, size, new KeyboardState(Keys.Escape), default, true, default);
        client.Poll();
        Assert.True(client.Exiting);
    }

    [Fact]
    public void ADeadlyAmbushEndsOnTheOpeningWithoutInventingAHeroTurn()
    {
        var (run, order) = PrayerReplayTests.BeforeDeadlyOpening();
        Assert.True(run.Play(order));
        var game = Journey.WatchBattle(BattleRecording.Capture(new SavedRun(run)));
        var entry = Assert.Single(game.Choices);
        Assert.Null(entry.Replay);
        Assert.Contains("Бой завершился до первого решения", entry.Detail);
        Assert.DoesNotContain("не завершён", game.RecordingLabel);
        game.Confirm();
        Assert.True(game.Exiting);
    }

    [Fact]
    public void AnUnfinishedPartyRecordingShowsTheTurnOrderWithoutAnyVotes()
    {
        var party = PartyReplayTests.Fight(3);
        var recording = BattleRecording.Capture(new SavedRun(PartyHistory.Journal(party)));
        var game = Journey.WatchBattle(recording);
        var entry = Assert.Single(game.Choices);
        Assert.Equal(0, game.Selected);
        Assert.Equal("До первого хода", entry.Name);
        Assert.Contains($"Ход героя {party.Battle!.ActiveSeat + 1}", entry.Detail);
        game.Confirm();
        Assert.Equal("Итог", game.Choices[0].Name);
        game.Back();
        Assert.Same(entry, Assert.Single(game.Choices));
        game.Back();
        Assert.True(game.Exiting);
    }

    [Fact]
    public void CoverForecastShowsHowMuchBarrierTheOtherHeroGains()
    {
        var saved = ExampleSave.Open("party.json").ReadForReview()!;
        var recording = BattleRecording.Capture(saved);
        var cursor = new PartyReviewCursor(recording.Party!);
        var battle = cursor.Through(recording.PartyPositions[1]).Battle!;
        var cover = Command.Attack(SkillId.Cover, 1);
        var after = battle.Preview(new PartyCommand(0, cover))!.Next;
        var game = Journey.WatchBattle(recording);
        game.Confirm();
        var forecast = game.Choices[0];
        Assert.Equal("Прогноз", forecast.Name);
        Assert.Contains($"Герой 2 · Барьер {battle.Members[1].Barrier} → {after.Members[1].Barrier}", forecast.Detail);
    }

    [Fact]
    public void FinalTurnShowsHealthAndManaBeforeTheVictoryRewards()
    {
        var saved = ExampleSave.Open("party.json").ReadForReview()!;
        var recording = BattleRecording.Capture(saved);
        var result = recording.Party!.LastBattle!;
        Assert.True(result.Won);
        var game = Journey.WatchBattle(recording);
        game.Select(game.Choices.Count - 1);
        game.Confirm();
        int first = game.Choices.Count - result.Members.Count;
        for (int i = 0; i < result.Members.Count; i++)
        {
            var member = result.Members[i];
            string expected = member.Life == 0 ? "Герой пал." :
                $"Здоровье {member.Life} · Барьер {member.Barrier} · Мана {member.Mana}.";
            Assert.Contains(expected, game.Choices[first + i].Detail);
        }
    }

    [Fact]
    public void BlankNumberExportsOnlyTheLastPartyBattleAndGroupsTheResurrectionVotes()
    {
        using var file = new SaveFile();
        var store = file.Store;
        store.CreateNetwork(NetworkJournalJson.Instance.Decode(ExampleSave.Open("revival.json").Journal!));
        var saved = File.ReadAllBytes(store.Location);
        var path = Path.ChangeExtension(store.Location, ".botd");
        using var client = new GameClient(Launch.Parse(["--save", store.Location])!);
        Pick(client, "Разбор боя");
        Pick(client, "Записать бой");
        Assert.Equal(store.Location, client.Page.Initial);
        client.Page.Submit(client.Page.Initial);
        client.Page.Submit("0");
        Assert.NotNull(client.Notice);
        client.Page.Submit("");
        client.Page.Submit(path);
        var game = Assert.IsType<Journey>(client.Solo);
        Assert.Null(game.Run);
        // В последнем зале шесть ударов до воскрешения и ещё два после него.
        Assert.Equal(10, game.Choices.Count);
        Assert.Equal(1, game.Selected);
        Assert.Equal("До первого хода", game.Choices[0].Name);
        game.Confirm();
        Assert.Equal("Прогноз", game.Choices[0].Name);
        game.Back();
        game.Select(7);
        Assert.Contains("Искра жизни", game.Choices[7].Name);
        game.Confirm();
        Assert.Contains("здоровья", game.Choices[0].Detail);
        game.Back();
        Assert.Equal(7, game.Selected);
        game.Back();
        client.Poll();
        Assert.False(client.Exiting);
        Assert.Null(client.Solo);
        Assert.Equal("Разбор боя", client.Page.Title);
        Pick(client, "Открыть запись");
        client.Page.Submit(path);
        Assert.Equal(game.Choices.Select(row => row.Name), client.Solo!.Choices.Select(row => row.Name));
        Assert.Equal(saved, File.ReadAllBytes(store.Location));
    }

    [Fact]
    public void AnOccupiedDestinationCanBeCorrectedWithoutLosingTheEncounterNumber()
    {
        using var file = new SaveFile();
        using var session = CampaignSession.Open();
        var store = file.Store;
        store.Write(Launch.Parse(["--demo"])!.Begin(session).Run!);
        var path = Path.ChangeExtension(store.Location, ".botd");
        File.WriteAllText(path, "Первая запись");
        using var client = new GameClient(Launch.Parse(["--no-save"])!);
        Pick(client, "Разбор боя");
        Pick(client, "Записать бой");
        client.Page.Submit(store.Location);
        client.Page.Submit("1");
        client.Page.Submit(path);
        Assert.Null(client.Solo);
        Assert.NotNull(client.Notice);
        Assert.Equal("Первая запись", File.ReadAllText(path));
        client.Page.Submit(Path.ChangeExtension(path, "другой.botd"));
        Assert.Equal(Route.Treasury, client.Solo!.Choices[1].Replay!.Before.Room.Route);

        client.Solo.Back();
        client.Poll();
        Pick(client, "Открыть поход");
        client.Page.Submit(store.Location);
        Assert.Contains(client.Solo!.Choices, row => row.Name.Contains("Тихий ход"));
    }

    private static void Pick(GameClient client, string label)
    {
        int index = client.Page.Rows.ToList().FindIndex(row => row.Name == label);
        Assert.True(index >= 0, label);
        client.Page.Select(index);
        client.Page.Confirm();
    }
}
