using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class BattlePracticeTests
{
    private static BattleRecording Fireball()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "BossOfTheDungeons.sln")))
            root = root.Parent;
        Assert.NotNull(root);
        return BattleRecordingFile.Read(Path.Combine(root.FullName, "examples", "fireball.botd"));
    }

    [Fact]
    public void TheMageCanFinishTheHoundWithoutEmpoweringTheRecordedFireball()
    {
        var review = Fireball().Solo!;
        var practice = Assert.IsType<BattlePractice>(review.Practice(2));
        Assert.Equal(4, practice.Battle.Mana);
        Assert.Equal(5, practice.Battle.Enemies[1].Health);

        Assert.True(practice.Play(Command.Attack(SkillId.FireBall, 1)));

        Assert.True(practice.Battle.Won);
        Assert.Equal(1, practice.Battle.Mana);
        Assert.Equal(Command.Empower(SkillId.FireBall, 1), review.Turns[^1].Command);
        Assert.True(review.Final.Won);
        Assert.Equal(5, review.Final.Mana);
        Assert.Contains("Мана 5 · Заряд 0", PracticeText.Original(practice));
        Assert.Contains("Мана 1 · Заряд 6", PracticeText.Attempt(practice));
        Assert.Equal("В пробе · мана −4 · заряд +6", PracticeText.Difference(practice));
    }

    [Fact]
    public void WinningFromAnUnfinishedRecordingLeavesTheSaveAndTheRecordingAtTheSameDecision()
    {
        var original = Fireball();
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, original.Solo!.Seed);
        foreach (var order in original.SoloHistory.SkipLast(1)) Assert.True(run.Play(order));
        using var file = new SaveFile();
        var save = file.Store.Location;
        var path = Path.ChangeExtension(save, ".botd");
        file.Store.Write(run);
        BattleRecordingFile.Export(save, path);
        var database = File.ReadAllBytes(save);
        var recording = File.ReadAllBytes(path);
        var review = BattleRecordingFile.Read(path).Solo!;
        var practice = Assert.IsType<BattlePractice>(review.Practice(review.Turns.Count));

        Assert.True(practice.Play(Command.Attack(SkillId.FireBall, 1)));

        Assert.True(practice.Finished);
        Assert.True(practice.Battle.Won);
        Assert.False(review.Final.Over);
        Assert.Contains("Бой не завершён", PracticeText.Original(practice));
        Assert.Contains("Исход в походе неизвестен", PracticeText.Difference(practice));
        Assert.Equal(5, review.Final.Enemies[1].Health);
        Assert.Equal(recording, File.ReadAllBytes(path));
        Assert.Equal(database, File.ReadAllBytes(save));
        var resumed = file.Store.Read()!;
        Assert.Equal(run.History, resumed.History);
        Assert.True(resumed.Play(original.SoloHistory[^1]));
        Assert.Equal(original.Solo.Turns[^1].Result.Events, resumed.LastAction!.Result.Events);
    }

    [Fact]
    public void OnlyTheFirstOfTwoVisitsToTheFoundryReturnsTheHeroAfterTheFatalBlow()
    {
        var run = AtlasCheckpoint.AfterThreeCrowns();
        var trial = new Decision.Trial(District.Foundry);
        Assert.True(run.Play(new Decision.BuyPrayer(Prayer.Return)));
        Assert.True(run.Play(trial.WithPrayer(Prayer.Return)));
        while (run.Battle is { } battle)
        {
            int target = battle.Provoker ?? Enumerable.Range(0, battle.Enemies.Count).MaxBy(i => battle.Enemies[i].Health);
            Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic, target))));
        }
        Assert.True(run.LastReturned);
        int first = run.Encounters.Count;
        Assert.True(run.Play(trial));
        using var file = new SaveFile();
        file.Store.Write(run);
        var save = file.Store.Location;
        var firstPath = Path.ChangeExtension(save, "first.botd");
        var secondPath = Path.ChangeExtension(save, "second.botd");
        BattleRecordingFile.Export(save, firstPath, first);
        BattleRecordingFile.Export(save, secondPath, first + 1);
        var past = BattleRecordingFile.Read(firstPath).Solo!;
        var current = BattleRecordingFile.Read(secondPath).Solo!;
        Assert.Equal(past.Opening.Room.Depth, current.Opening.Room.Depth);
        var withPrayer = Assert.IsType<BattlePractice>(past.Practice(past.Turns.Count - 1));
        var withoutPrayer = Assert.IsType<BattlePractice>(current.Practice(0));

        Assert.True(withPrayer.Play(past.Turns[^1].Command));
        foreach (var turn in past.Turns) Assert.True(withoutPrayer.Play(turn.Command));

        Assert.True(withPrayer.Returned);
        Assert.Equal(Prayer.Return, withPrayer.LastAction!.Result.Events[^1].Prayer);
        Assert.True(withoutPrayer.Finished);
        Assert.Equal(0, withoutPrayer.Battle.Life);
        Assert.False(withoutPrayer.Returned);
        Assert.DoesNotContain(withoutPrayer.LastAction!.Result.Events, e => e.Kind == EventKind.Prayer);
        var saved = file.Store.Read()!;
        Assert.Equal(1, saved.Returns);
        Assert.Equal(CampaignState.Fighting, saved.State);
        Assert.Equal(run.History, saved.History);
    }
}
