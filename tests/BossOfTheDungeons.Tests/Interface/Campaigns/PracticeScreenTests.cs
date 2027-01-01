using BossOfTheDungeons.Tests.Persistence;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class PracticeScreenTests
{
    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(75, 24, false)]
    [InlineData(76, 16, false)]
    [InlineData(120, 36, false)]
    public void TryingAnotherTargetAndUndoingReturnsToTheSameRecordedAction(int width, int height, bool ascii)
    {
        using var session = CampaignSession.Open();
        var run = BossOfTheDungeons.Desktop.Launch.Parse(["--demo"])!.Begin(session).Run!;
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.FireBall))));
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.FireBall))));
        var recording = BattleRecording.Capture(new SavedRun(run));
        var commands = recording.SoloHistory.ToArray();
        var terminal = new ScriptedTerminal("s", "t", "d", "1", "u", "0", "q")
        { Width = width, Height = height, Ascii = ascii };

        ConsoleGame.Watch(recording, new Menu(terminal));

        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("T проба хода", terminal.Frames[1]);
        Assert.Contains("Проба хода", terminal.Frames[2]);
        Assert.Contains("49/", terminal.Frames[2]);
        Assert.Contains("ПРОГНОЗ", terminal.Frames[2]);
        Assert.NotEqual(terminal.Frames[2], terminal.Frames[3]);
        Assert.Contains("49/", terminal.Frames[5]);
        Assert.Equal(terminal.Frames[1], terminal.Frames[^1]);
        Assert.Equal(commands, recording.SoloHistory);
        Assert.Equal(49, recording.Solo!.Turns[1].Before.Life);
        Assert.All(terminal.Frames, frame =>
            Assert.All(frame.Split('\n'), line => Assert.True(line.Length < width)));
    }

    [Fact]
    public void TheFirstMoveAndTheEndOfAnUnfinishedRecordingStartAtDifferentHealth()
    {
        using var session = CampaignSession.Open();
        var run = BossOfTheDungeons.Desktop.Launch.Parse(["--demo"])!.Begin(session).Run!;
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.FireBall))));
        var recording = BattleRecording.Capture(new SavedRun(run));
        var terminal = new ScriptedTerminal("t", "0", "g", "c", "0", "0", "q");

        ConsoleGame.Watch(recording, new Menu(terminal));

        Assert.Contains("G доиграть", terminal.Frames[0]);
        Assert.Contains("60/", terminal.Frames[1]);
        Assert.Contains("49/", terminal.Frames[3]);
        Assert.Contains("Сравнение", terminal.Frames[4]);
        Assert.Equal(terminal.Frames[3], terminal.Frames[5]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[6]);
        Assert.False(recording.Complete);
        Assert.Single(recording.Solo!.Turns);
    }

    [Fact]
    public void APracticeVictoryCanBeUndoneOrRetriedWithoutFinishingTheRecording()
    {
        using var session = CampaignSession.Open();
        var run = BossOfTheDungeons.Desktop.Launch.Parse(["--demo"])!.Begin(session).Run!;
        using var file = new SaveFile();
        file.Store.Write(run);
        string path = Path.ChangeExtension(file.Store.Location, ".botd");
        BattleRecordingFile.Export(file.Store.Location, path);
        var saved = File.ReadAllBytes(file.Store.Location);
        var bytes = File.ReadAllBytes(path);
        var recording = BattleRecordingFile.Read(path);
        var terminal = new ScriptedTerminal("t", "2", "2", "f", "2", "u", "", "t", "0", "q")
        { Width = 120, Height = 36 };

        ConsoleGame.Watch(recording, new Menu(terminal));

        Assert.DoesNotContain("G доиграть", terminal.Frames[0]);
        Assert.Contains("Итог пробы", terminal.Frames[5]);
        Assert.Contains("Победа", terminal.Frames[5]);
        Assert.Contains("Проба хода", terminal.Frames[6]);
        Assert.Equal(terminal.Frames[5], terminal.Frames[7]);
        Assert.Equal(terminal.Frames[1], terminal.Frames[8]);
        Assert.Equal(terminal.Frames[0], terminal.Frames[9]);
        Assert.False(recording.Complete);
        Assert.Empty(recording.Solo!.Turns);
        Assert.Equal(60, run.Battle!.Life);
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(saved, File.ReadAllBytes(file.Store.Location));
    }

    [Fact]
    public void DisablingTheRecordedSurgeCostsFourManaAndRetrySelectsTheSurgeAgain()
    {
        using var session = CampaignSession.Open();
        var run = BossOfTheDungeons.Desktop.Launch.Parse(["--demo"])!.Begin(session).Run!;
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.FireBall))));
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.FireBall))));
        Assert.True(run.Play(new Decision.Act(Command.Empower(SkillId.FireBall, 1))));
        var recording = BattleRecording.Capture(new SavedRun(run));
        var terminal = new ScriptedTerminal("w", "t", "f", "", "t", "u", "", "0", "q")
        { Width = 120, Height = 36 };

        ConsoleGame.Watch(recording, new Menu(terminal));

        Assert.DoesNotContain("G доиграть", terminal.Frames[1]);
        Assert.Contains("мана −4", terminal.Frames[4]);
        Assert.Equal(terminal.Frames[2], terminal.Frames[5]);
        Assert.Equal(terminal.Frames[5], terminal.Frames[6]);
        Assert.Contains("здоровье и запасы совпали", terminal.Frames[7]);
        Assert.Equal(terminal.Frames[1], terminal.Frames[8]);
        Assert.Equal(5, recording.Solo!.Final.Mana);
    }

    [Fact]
    public void PracticingWithAFlaskAndGuardInReadOnlyReviewLeavesTheSavedFightUntouched()
    {
        using var session = CampaignSession.Open();
        var run = BossOfTheDungeons.Desktop.Launch.Parse(["--demo"])!.Begin(session).Run!;
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.FireBall))));
        using var file = new SaveFile();
        file.Store.Write(run);
        var bytes = File.ReadAllBytes(file.Store.Location);
        var reviewed = file.Store.ReadForReview()!.Solo!;
        var history = reviewed.History.ToArray();
        int guard = reviewed.Hero.Skills.Count + 2;
        var terminal = new ScriptedTerminal("", "g", (guard + 1).ToString(), guard.ToString(), "t", "0", "0", "q")
        { Width = 120, Height = 36 };

        Chronicle.ReadOnly(reviewed, new Menu(terminal));

        Assert.Contains("Фляга", terminal.Frames[3]);
        Assert.Contains("Защита", terminal.Frames[4]);
        Assert.Equal(terminal.Frames[2], terminal.Frames[5]);
        Assert.Equal(terminal.Frames[1], terminal.Frames[6]);
        Assert.Equal(history, reviewed.History);
        Assert.Equal(49, reviewed.Battle!.Life);
        Assert.Equal(bytes, File.ReadAllBytes(file.Store.Location));
    }

    [Fact]
    public void TheLiveBattleLogCannotBeUsedToTryTheNextMove()
    {
        using var session = CampaignSession.Open();
        var run = BossOfTheDungeons.Desktop.Launch.Parse(["--demo"])!.Begin(session).Run!;
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.FireBall))));
        var terminal = new ScriptedTerminal("t", "g", "0");

        Chronicle.OpenCurrent(run, new Menu(terminal));

        Assert.DoesNotContain("T проба хода", terminal.Frames[0]);
        Assert.DoesNotContain("G доиграть", terminal.Frames[0]);
        Assert.All(terminal.Frames, frame => Assert.Equal(terminal.Frames[0], frame));
    }

    [Fact]
    public void ADeadlyOpeningAndAPartyRecordingIgnoreBothPracticeKeys()
    {
        var (run, order) = PrayerReplayTests.BeforeDeadlyOpening();
        Assert.True(run.Play(order));
        var ambush = BattleRecording.Capture(new SavedRun(run));
        var party = BattleRecording.Capture(ExampleSave.Open("party.json").ReadForReview()!);
        foreach (var recording in new[] { ambush, party })
        {
            var terminal = new ScriptedTerminal("t", "g", "q");
            ConsoleGame.Watch(recording, new Menu(terminal));
            Assert.DoesNotContain("T проба хода", terminal.Frames[0]);
            Assert.All(terminal.Frames, frame => Assert.Equal(terminal.Frames[0], frame));
        }
    }
}
