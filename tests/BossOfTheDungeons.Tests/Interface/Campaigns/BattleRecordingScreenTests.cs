using BossOfTheDungeons.Tests.Persistence;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class BattleRecordingScreenTests
{
    [Fact]
    public void FirstFireballShowsBothEnemiesHealthAfterBurning()
    {
        using var session = CampaignSession.Open();
        var run = BossOfTheDungeons.Desktop.Launch.Parse(["--demo"])!.Begin(session).Run!;
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.FireBall))));
        var recording = BattleRecording.Capture(new SavedRun(run));
        var terminal = new ScriptedTerminal("q") { Width = 120, Height = 36 };

        ConsoleGame.Watch(recording, new Menu(terminal));

        var frame = terminal.Frames[0];
        Assert.Contains("Жизнь 60 → 49", frame);
        Assert.Contains("Кровяная гадюка · 24", frame);
        Assert.Contains("Костяной пёс · 30", frame);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void ComparingTheFirstTwoTurnsLeavesTheOriginalMovesInPlace(int width, int height)
    {
        var saved = ExampleSave.Open("respite.json").ReadForReview()!;
        var recording = BattleRecording.Capture(saved, 2);
        var history = recording.SoloHistory.ToArray();
        var terminal = new ScriptedTerminal("", "1", "0", "0", "s", "", "1", "0", "0", "0")
        { Width = width, Height = height };

        ConsoleGame.Watch(recording, new Menu(terminal));

        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Последний бой · №2 · завершён", terminal.Frames[0]);
        Assert.Contains("[ ]", terminal.Frames[0]);
        Assert.Contains("Было: Защита", terminal.Frames[2]);
        Assert.Contains("Вариант: Удар", terminal.Frames[2]);
        Assert.Contains("Было: Разлом", terminal.Frames[7]);
        Assert.Contains("Вариант: Удар", terminal.Frames[7]);
        Assert.Equal(history, recording.SoloHistory);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void TheFirstPartyFrameShowsTheFieldEvenBeforeAnyoneActs(int width, int height)
    {
        var party = PartyReplayTests.Fight(3);
        var recording = BattleRecording.Capture(new SavedRun(PartyHistory.Journal(party)));
        var terminal = new ScriptedTerminal("w", "", "0", "0") { Width = width, Height = height };

        ConsoleGame.Watch(recording, new Menu(terminal));

        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Последний бой · №1 · не завершён", terminal.Frames[0]);
        Assert.Contains("До первого хода", terminal.Frames[0]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[1]);
        Assert.Contains("Запись · Герой", terminal.Frames[2]);
        Assert.Contains("Такт 1", terminal.Frames[2]);
        Assert.Contains("Поле", terminal.Frames[2]);
    }

    [Fact]
    public void RevivalAppearsOnceUnderTheRescuerAndTheForecastShowsThePriceBeforeTheVote()
    {
        var saved = ExampleSave.Open("revival.json").ReadForReview()!;
        var recording = BattleRecording.Capture(saved);
        var history = recording.Party!.History.ToArray();
        var terminal = new ScriptedTerminal("w", "w", "w", "f", "0", "", "0", "0");

        ConsoleGame.Watch(recording, new Menu(terminal));

        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("1 · Искра жизни → 3", terminal.Frames[3]);
        Assert.Contains("Искра жизни · −1", terminal.Frames[4]);
        Assert.Contains("Герой 1 → Герой 3", terminal.Frames[4]);
        Assert.Contains("Цена · один ход и Искра.", terminal.Frames[4]);
        Assert.Contains("Запись · Герой 1", terminal.Frames[6]);
        Assert.DoesNotContain("Предложение", terminal.Frames[3]);
        Assert.Equal(history, recording.Party.History);
    }
}
