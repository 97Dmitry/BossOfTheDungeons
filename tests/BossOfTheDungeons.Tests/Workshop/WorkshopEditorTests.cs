using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Infrastructure.Workshop;

namespace BossOfTheDungeons.Tests.Workshop;

public sealed class WorkshopEditorTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("botd-draft-");
    private string PathToMod => Path.Combine(_root.FullName, "Свои залы.json");
    public void Dispose() => _root.Delete(true);

    private sealed class Clock : TimeProvider
    {
        public override long TimestampFrequency => 1000;
        private long _time;
        public override long GetTimestamp() => _time;
        public void Advance(long milliseconds = 500) => _time += milliseconds;
    }

    [Fact]
    public void GraphEditsAndRenamesAreAtomicAndUndoableAcrossSave()
    {
        var session = ModFile.Edit(PathToMod, 37);
        var editor = session.Editor!;
        var original = session.Pack;
        Assert.False(editor.CanUndo);
        Assert.NotNull(editor.RemoveHall(0));
        Assert.False(editor.Dirty);
        Assert.Null(editor.AddHall(0, 1));
        string id = editor.Source.Halls[1].Id;
        Assert.Equal(id, editor.Source.Halls[0].Exits[1].Target);
        Assert.Null(editor.Link(0, 0, id));
        Assert.Null(editor.SetHall(1, editor.Source.Halls[1] with { Name = "Шахта", Id = "mine" }));
        Assert.All(editor.Source.Halls[0].Exits, e => Assert.Equal("mine", e.Target));
        Assert.Null(editor.SetHall(0, editor.Source.Halls[0] with { Id = "new-entrance" }));
        Assert.Equal("new-entrance", editor.Source.Start);
        Assert.Null(editor.SetEncounter(0, editor.Source.Encounters[0] with { Id = "drill" }));
        Assert.All(editor.Source.Halls, h => Assert.Equal("drill", h.Encounter));
        Assert.Null(editor.SetReward(1, editor.Source.Rewards[1] with { Id = "ore" }));
        Assert.Equal("ore", editor.Source.Halls[0].Exits[1].Reward);
        Assert.Equal("ore", editor.Source.Halls[1].Exits[0].Reward);
        Assert.Null(session.Save());
        Assert.False(editor.Dirty);
        Assert.Equal("Шахта", session.Pack.Find("mine").Name);
        Assert.Equal(session.Pack.Checksum, ModFile.Read(PathToMod).Checksum);
        Assert.NotEqual(original.Checksum, session.Pack.Checksum);
        Assert.Contains("Шахта", File.ReadAllText(PathToMod));
        Assert.Null(editor.Undo());
        Assert.True(editor.Dirty);
        Assert.Equal("crystals", editor.Source.Halls[1].Exits[0].Reward);
        Assert.Null(editor.Redo());
        Assert.False(editor.Dirty);
        Assert.Null(editor.RemoveHall(1));
        Assert.All(editor.Source.Halls[0].Exits, e => Assert.Null(e.Target));
        Assert.Null(editor.Undo());
        Assert.Null(editor.RemoveHall(0));
        Assert.Equal("mine", editor.Source.Start);
        Assert.False(editor.CanRedo);
        editor.Discard();
        Assert.Equal(2, editor.Source.Halls.Length);
        Assert.False(editor.Dirty);
        Assert.Single(_root.GetFiles());
    }

    [Fact]
    public void SharedLabelsSurviveSavingAndCopiedResourcesCanBeEditedIndependently()
    {
        var session = ModFile.Edit(PathToMod, 37);
        var editor = session.Editor!;
        Assert.Null(editor.AddHall(0, 0));
        var before = editor.Source;
        Assert.Contains("sentry", editor.SetEncounter(0, before.Encounters[0] with { Description = "Смена\u202e" }));
        Assert.Contains("purse", editor.SetReward(0, before.Rewards[0] with { Symbol = " " }));
        Assert.Same(before, editor.Source);
        Assert.Null(editor.SetEncounter(0, before.Encounters[0] with
        {
            Id = "watch",
            Name = "Ночная смена",
            Description = "Часовой проверяет засов.",
            Symbol = "W"
        }));
        Assert.Null(editor.Undo());
        Assert.Same(before, editor.Source);
        Assert.Null(editor.Redo());
        Assert.All(editor.Source.Halls, hall => Assert.Equal("watch", hall.Encounter));
        Assert.Null(editor.SetReward(0, before.Rewards[0] with
        {
            Name = "Выручка",
            Description = "За день собрали полную кружку медяков.",
            Symbol = "C"
        }));
        Assert.Null(session.Save());
        var shared = ModFile.Read(PathToMod);
        Assert.All(shared.Halls, hall =>
        {
            var encounter = hall.EncounterInfo;
            Assert.Equal(("Ночная смена", "Часовой проверяет засов.", "W"),
                (encounter.Name, encounter.Description, encounter.Symbol));
            var reward = hall.Exits[0].RewardInfo;
            Assert.Equal(("Выручка", "За день собрали полную кружку медяков.", "C"),
                (reward.Name, reward.Description, reward.Symbol));
        });

        Assert.Null(editor.AddEncounter(1));
        Assert.Null(editor.AddReward(1, 0));
        Assert.Null(editor.SetEncounter(1, editor.Source.Encounters[1] with { Name = "Смена у ворот" }));
        Assert.Null(editor.SetReward(2, editor.Source.Rewards[2] with { Name = "Плата за ключ" }));
        Assert.Null(session.TryStart());
        var draft = session.Run!.Pack;
        Assert.Equal("Смена у ворот", draft.Halls[1].EncounterInfo.Name);
        Assert.Equal("Плата за ключ", draft.Halls[1].Exits[0].RewardInfo.Name);
        Assert.Equal(shared.Start.EncounterInfo, draft.Start.EncounterInfo);
        Assert.Equal(shared.Start.Exits[0].RewardInfo, draft.Start.Exits[0].RewardInfo);
    }

    [Fact]
    public void InvalidGraphRemainsEditableButCannotStartOrReplaceAGoodFile()
    {
        var session = ModFile.Edit(PathToMod, 37);
        var editor = session.Editor!;
        var bytes = File.ReadAllBytes(PathToMod);
        Assert.Null(editor.AddHall(-1, 0));
        Assert.Contains("недостижим", editor.Error);
        Assert.NotNull(session.TryStart());
        Assert.Null(session.Run);
        Assert.NotNull(session.Save());
        Assert.NotNull(session.SaveCopy());
        Assert.Null(editor.Link(0, 0, editor.Source.Halls[1].Id));
        Assert.Null(editor.Error);
        Assert.Null(editor.Link(1, 0, editor.Source.Start));
        Assert.Contains("Цикл", editor.Error);
        Assert.NotNull(session.Save());
        Assert.Equal(bytes, File.ReadAllBytes(PathToMod));
        Assert.Null(editor.Undo());
        Assert.Null(session.TryStart());
        Assert.Equal(2, session.Run!.Pack.Halls.Length);
        Assert.NotNull(session.Save());
        Assert.NotNull(session.Reload());
        Assert.NotNull(session.TryStart());
        Assert.Single(session.Pack.Halls);
        session.Reset();
        Assert.Null(session.Save());
        Assert.Equal(2, session.Pack.Halls.Length);
    }

    [Fact]
    public void CopiesDetachOneDoorAndOneRosterThenRejectDanglingReferences()
    {
        var session = ModFile.Edit(PathToMod, 37);
        var editor = session.Editor!;
        Assert.Null(editor.AddHall(0, 0));
        Assert.Null(editor.AddEncounter(1));
        Assert.Null(editor.AddReward(1, 0));
        Assert.Null(editor.SetEnemy(1, 0, new("bear", 19, 2)));
        Assert.Null(editor.AddEnemy(1));
        Assert.Null(editor.AddEnemy(1));
        Assert.NotNull(editor.AddEnemy(1));
        Assert.Null(editor.RemoveEnemy(1, 1));
        Assert.NotNull(editor.SetEnemy(1, 0, new("missing", 19, 2)));
        Assert.NotNull(editor.RemoveEnemy(0, 0));
        Assert.NotNull(editor.RemoveExit(1, 0));
        Assert.NotNull(editor.RemoveEncounter(1));
        Assert.NotNull(editor.RemoveReward(2));
        Assert.Null(editor.SetReward(2, editor.Source.Rewards[2] with { HealPercent = 25 }));
        Assert.Null(session.TryStart());
        var pack = session.Run!.Pack;
        Assert.Equal(EnemyKind.Guard, Assert.Single(pack.Start.Enemies).Kind);
        Assert.Equal(0, pack.Start.Exits[0].Reward.HealPercent);
        Assert.Equal(EnemyKind.Bear, pack.Halls[1].Enemies[0].Kind);
        Assert.Equal(25, pack.Halls[1].Exits[0].Reward.HealPercent);
        session.Reset();
        Assert.Null(editor.RemoveHall(1));
        Assert.Null(editor.RemoveEncounter(1));
        Assert.Null(editor.RemoveReward(2));
        Assert.Null(session.Save());
    }

    [Fact]
    public void PollDetectsSameSizeAndTimestampRecoversFromPartialWritesAndPinsLiveAttempt()
    {
        var clock = new Clock();
        ModFile.CreateExample(PathToMod);
        var session = ModFile.Open(PathToMod, 37, clock);
        var first = session.Pack;
        var time = File.GetLastWriteTimeUtc(PathToMod);
        Assert.False(session.Poll());
        var text = File.ReadAllText(PathToMod);
        string changed = text.Replace("\"gold\": 25", "\"gold\": 26");
        File.WriteAllText(PathToMod, changed);
        File.SetLastWriteTimeUtc(PathToMod, time);
        clock.Advance(499);
        Assert.False(session.Poll());
        clock.Advance(1);
        Assert.True(session.Poll());
        var second = session.Pack;
        Assert.NotEqual(first.Checksum, second.Checksum);
        File.WriteAllText(PathToMod, "{");
        clock.Advance();
        Assert.True(session.Poll());
        Assert.True(session.ReadFailed);
        Assert.Same(second, session.Pack);
        clock.Advance();
        Assert.False(session.Poll());
        File.Delete(PathToMod);
        clock.Advance();
        Assert.True(session.Poll());
        Assert.Same(second, session.Pack);
        Assert.Null(session.TryStart());
        File.WriteAllText(PathToMod, text);
        clock.Advance();
        Assert.False(session.Poll());
        var run = session.Run!;
        while (!run.Battle.Over) Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Take("mint"));
        Assert.Equal(26, run.LastReward!.Gold);
        session.Reset();
        Assert.True(session.Poll());
        Assert.False(session.ReadFailed);
        Assert.Equal(first.Checksum, session.Pack.Checksum);
        Assert.Null(session.Recording);
    }

    [Fact]
    public void TwoEditorsCannotSilentlyOverwriteEachOtherEvenBeforeTheNextPoll()
    {
        var a = ModFile.Edit(PathToMod, 37);
        var b = ModFile.Open(PathToMod, 37);
        Assert.Null(a.Editor!.SetPack("one", "Первый", "fork"));
        Assert.Null(b.Editor!.SetPack("two", "Второй", "fork"));
        Assert.Null(a.Save());
        Assert.NotNull(b.Save());
        Assert.True(b.Editor.Conflict);
        Assert.Equal("one", ModFile.Read(PathToMod).Id);
        Assert.Equal("two", b.Editor.Source.Id);
        Assert.Null(b.SaveCopy());
        var copy = b.CopyPath!;
        Assert.Null(b.SaveCopy());
        Assert.NotEqual(copy, b.CopyPath);
        Assert.Equal("two", ModFile.Read(copy).Id);
        Assert.True(b.Editor.Dirty);
        Assert.Null(b.Reload());
        Assert.False(b.Editor.Dirty);
        Assert.False(b.Editor.Conflict);
        Assert.Equal("one", b.Editor.Source.Id);
        Assert.Equal(3, _root.GetFiles().Length);
    }

    [Fact]
    public void RecordingIsExportableOnlyAgainstTheSavedVersionOfTheDraft()
    {
        var session = ModFile.Edit(PathToMod, 37);
        var editor = session.Editor!;
        Assert.Null(editor.SetReward(0, editor.Source.Rewards[0] with { Gold = 111 }));
        Assert.Null(session.TryStart());
        var run = session.Run!;
        while (!run.Battle.Over) Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Take("mint"));
        Assert.Null(session.Recording);
        session.Reset();
        Assert.Null(session.Recording);
        Assert.Null(session.Save());
        Assert.Equal(111, session.Recording!.Restore(ModFile.Read(PathToMod)).LastReward!.Gold);

        Assert.Null(editor.Undo());
        Assert.Null(session.TryStart());
        var discarded = session.Run!;
        while (!discarded.Battle.Over) Assert.True(discarded.Play(Command.Attack(SkillId.Basic)));
        Assert.True(discarded.Take("mint"));
        session.Reset();
        editor.Discard();
        Assert.Null(session.Recording);
    }

    [Fact]
    public async Task ConcurrentCommitsFromOneVersionHaveASingleWinner()
    {
        ModFile.CreateExample(PathToMod);
        var editors = Enumerable.Range(1, 4).Select(i =>
        {
            var session = ModFile.Open(PathToMod, 37);
            Assert.Null(session.Editor!.SetPack($"version-{i}", $"Ворота {i}", "fork"));
            return session;
        }).ToArray();
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var saves = editors.Select(async session => { await start.Task; return session.Save(); }).ToArray();
        start.SetResult();
        var results = await Task.WhenAll(saves);
        Assert.Single(results, error => error == null);
        var winner = Assert.Single(editors, session => !session.Editor!.Dirty);
        Assert.Equal(winner.Pack.Checksum, ModFile.Read(PathToMod).Checksum);
        Assert.Single(_root.GetFiles());
    }

    [Fact]
    public void FailedSaveDoesNotReplaceTheSelectedHallUntilRefresh()
    {
        File.Copy(Path.Combine(Path.GetDirectoryName(ModFileTests.Example)!, "bear.json"), PathToMod);
        var session = ModFile.Open(PathToMod, 37);
        Assert.False(session.Poll());
        var source = session.Editor!.Source;
        File.Copy(ModFileTests.Example, PathToMod, true);
        Assert.NotNull(session.Save());
        Assert.Same(source, session.Editor.Source);
        Assert.True(session.Poll());
        Assert.Single(session.Editor.Source.Halls);
    }

    [Fact]
    public void HistoryIsBoundedAndRejectedChangesDoNotConsumeUndoOrRedo()
    {
        var session = ModFile.Edit(PathToMod, 37);
        var editor = session.Editor!;
        for (int i = 0; i < 111; i++) Assert.Null(editor.SetPack("route", $"Путь {i}", "fork"));
        for (int i = 0; i < 100; i++) Assert.Null(editor.Undo());
        Assert.False(editor.CanUndo);
        Assert.NotNull(editor.SetPack("BAD", "Не принято", "missing"));
        Assert.False(editor.CanUndo);
        Assert.Null(editor.Redo());
        Assert.Equal("Путь 11", editor.Source.Name);
    }
}
