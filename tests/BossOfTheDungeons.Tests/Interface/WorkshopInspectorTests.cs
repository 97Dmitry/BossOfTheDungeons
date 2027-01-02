using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Infrastructure.Workshop;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class WorkshopInspectorTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("botd-editor-");
    private string FileName => Path.Combine(_folder.FullName, "Проверка зала.json");
    public void Dispose() => _folder.Delete(true);

    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(75, 24, false)]
    [InlineData(76, 16, true)]
    [InlineData(120, 36, false)]
    public void AuthorCanInsertAHallAndCustomizeOnlyItsRosterAndTheChosenPrize(int width, int height, bool ascii)
    {
        var session = ModFile.Edit(FileName, 37);
        var terminal = new ScriptedTerminal(
            "4", "1", "1", "1", "У моста", "2", "Над рекой два огня!", "3", "#",
            "4", "3", "5", "1", "0", // Mines, drought.
            "6", "2", "5", "8", "3", "9", "0", "m", // Insert a hall and copy the reward.
            "1", "2", "1", "Новая пещера", "9", // Copy the encounter of the new hall.
            "1", "1", "2", "2", "37", "3", "11", "0", "2", "3", "8",
            "m", "5", "-19", "f", "q")
        {
            Width = width,
            Height = height,
            Ascii = ascii
        };
        WorkshopScreen.Open(session, new Menu(terminal));
        Assert.Equal(0, terminal.Remaining);
        Assert.False(session.Editor!.Dirty);
        Assert.Equal(-19, session.Seed);
        var pack = ModFile.Read(FileName);
        Assert.Equal(pack.Checksum, session.Pack.Checksum);
        Assert.Equal("У моста", pack.Start.Name);
        Assert.Equal("Над рекой два огня!", pack.Start.Description);
        Assert.Equal("#", pack.Start.Symbol);
        Assert.Equal(9, pack.Start.Depth);
        Assert.Contains(Hazard.Drought, pack.Start.Hazards);
        Assert.Equal(EnemyKind.Guard, Assert.Single(pack.Start.Enemies).Kind);
        Assert.Equal(9, pack.Start.Exits[1].Reward.Shards);
        var next = pack.Find(pack.Start.Exits[1].Target!);
        Assert.Equal("Новая пещера", next.Name);
        Assert.Equal(3, Assert.Single(next.Exits).Reward.Shards);
        Assert.Equal(2, next.Enemies.Length);
        Assert.Equal(EnemyKind.Bear, next.Enemies[0].Kind);
        Assert.Equal(37, next.Enemies[0].Life);
        Assert.Equal(11, next.Enemies[0].Strength);
        Assert.Equal(8, next.Enemies[1].Strength);
        Assert.All(terminal.Frames, frame =>
        {
            Assert.DoesNotContain('\u001b', frame);
            Assert.All(frame.Split('\n'), line => Assert.True(line.Length < width));
        });
    }

    [Fact]
    public void EditingTheEncounterAndPrizeLabelsKeepsTheOriginalHallAndDoorLinks()
    {
        var session = ModFile.Edit(FileName, 37);
        var before = session.Editor!.Source;
        var terminal = new ScriptedTerminal(
            "2", "1", "3", "Страж переправы", "4", "Ключ от ворот у него на шее.", "5", "K", "0", "m",
            "3", "2", "5", "Кусок руды", "6", "В трещине блестят три осколка.", "7", "#", "0", "f", "q")
        { Width = 42, Height = 16, Ascii = true };
        WorkshopScreen.Open(session, new Menu(terminal), edit: true);

        Assert.Equal(0, terminal.Remaining);
        Assert.Contains(terminal.Frames, frame => frame.Contains("[K] Страж переправы") &&
            frame.Contains("Ключ от ворот у него на шее."));
        Assert.Contains(terminal.Frames, frame => frame.Contains("[#] Кусок руды") &&
            frame.Contains("В трещине блестят три осколка."));
        var after = ModFile.Open(FileName, 37);
        var hall = Assert.Single(after.Editor!.Source.Halls);
        Assert.Equal(before.Halls[0].Encounter, hall.Encounter);
        Assert.Equal(before.Halls[0].Exits[1].Reward, hall.Exits[1].Reward);
        var encounter = after.Pack.Start.EncounterInfo;
        Assert.Equal(("K", "Страж переправы", "Ключ от ворот у него на шее."),
            (encounter.Symbol, encounter.Name, encounter.Description));
        var prize = after.Pack.Start.Exits[1].RewardInfo;
        Assert.Equal(("#", "Кусок руды", "В трещине блестят три осколка."),
            (prize.Symbol, prize.Name, prize.Description));
    }

    [Fact]
    public void ADisconnectedDraftIsBlockedUntilTheAuthorLinksItBack()
    {
        var session = ModFile.Edit(FileName, 37);
        var terminal = new ScriptedTerminal(
            "1", "2", "e", "enter", "f", "enter", "m", // Add an unreachable hall.
            "1", "1", "6", "2", "4", "2", "f", "q");
        WorkshopScreen.Open(session, new Menu(terminal), edit: true);
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains(terminal.Frames, x => x.Contains("Маршрут не готов"));
        Assert.Contains(terminal.Frames, x => x.Contains("недостижим"));
        Assert.Null(session.Run);
        Assert.Null(session.Editor!.Error);
        var pack = ModFile.Read(FileName);
        Assert.Equal(pack.Halls[1].Id, pack.Start.Exits[1].Target);
    }

    [Fact]
    public void UndoRedoAndTestAnUnsavedPrizeThenWriteTheVersionUsedByTheJournal()
    {
        var session = ModFile.Edit(FileName, 37);
        string original = session.Pack.Checksum;
        var terminal = new ScriptedTerminal("3", "2", "3", "12", "x", "r",
            "e", "1", "1", "1", "1", "2", "2", "f", "q");
        WorkshopScreen.Open(session, new Menu(terminal), edit: true);
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains(terminal.Frames, x => x.Contains("Маршрут пройден") && x.Contains("+12 оск."));
        Assert.NotEqual(original, session.Pack.Checksum);
        var replay = session.Recording!.Restore(ModFile.Read(FileName));
        Assert.Equal(12, replay.LastReward!.Shards);
        Assert.True(replay.Finished);
    }

    [Fact]
    public void DeletedObjectsDisappearFromTheDocumentAndReferencesFollowRenames()
    {
        var session = ModFile.Edit(FileName, 37);
        var terminal = new ScriptedTerminal(
            "1", "1", "9", "6", "patrol", // Copy, rename and modify a roster.
            "2", "4", "2", "m", // Add and remove an enemy.
            "2", "1", "7", "2", "m", // Remove the unused old encounter.
            "1", "1", "6", "3", "8", "8", "cache", "0", // New exit, new reward and identifier.
            "9", "cache-door", "3", "@", "m", "f", "q");
        WorkshopScreen.Open(session, new Menu(terminal), edit: true);
        Assert.Equal(0, terminal.Remaining);
        var source = ModFile.Open(FileName, 37).Editor!.Source;
        var hall = Assert.Single(source.Halls);
        Assert.Equal("patrol", hall.Encounter);
        Assert.Single(Assert.Single(source.Encounters).Enemies);
        Assert.Equal("cache", hall.Exits[2].Reward);
        Assert.Equal("cache-door", hall.Exits[2].Id);
        Assert.Equal("@", hall.Exits[2].Symbol);
    }

    [Fact]
    public void CancellingQuitKeepsTheDraftAndSavingACopyPreservesTheOriginal()
    {
        var session = ModFile.Edit(FileName, 37);
        string original = session.Pack.Checksum;
        var terminal = new ScriptedTerminal("3", "1", "1", "0", "q", "1", "10", "enter", "q", "3");
        WorkshopScreen.Open(session, new Menu(terminal), edit: true);
        Assert.Equal(0, terminal.Remaining);
        Assert.False(session.Editor!.Dirty);
        Assert.Equal(original, ModFile.Read(FileName).Checksum);
        Assert.Equal(0, ModFile.Read(session.CopyPath!).Start.Exits[0].Reward.Gold);
    }

    [Fact]
    public void ChangedFileRefreshesTheActiveMapBeforeTheNextSelection()
    {
        ModFile.CreateExample(FileName);
        var clock = new Clock();
        var session = ModFile.Open(FileName, 37, clock);
        var terminal = new UpdatingTerminal("Схема залов", () =>
        {
            File.WriteAllText(FileName, File.ReadAllText(FileName).Replace("Развилка", "Башня"));
            clock.Tick();
        }, "2", "1", "q");
        WorkshopScreen.Open(session, new Menu(terminal));
        Assert.Contains("Выходы · Башня", terminal.Screen.Frames[^1]);
        Assert.Equal(0, terminal.Screen.Remaining);
    }

    [Fact]
    public void ExternalEditKeepsDirtyFieldsAvailableForRecovery()
    {
        ModFile.CreateExample(FileName);
        var clock = new Clock();
        var session = ModFile.Open(FileName, 37, clock);
        var terminal = new UpdatingTerminal("Схема залов", () =>
        {
            File.WriteAllText(FileName, File.ReadAllText(FileName).Replace("Развилка", "Башня"));
            clock.Tick();
        }, "4", "1", "Черновой набор", "0", "1", "10", "enter", "11", "2", "q");
        WorkshopScreen.Open(session, new Menu(terminal), edit: true);
        Assert.Contains(terminal.Screen.Frames, x => x.Contains("Конфликт версий"));
        Assert.Equal("Черновой набор", ModFile.Read(session.CopyPath!).Name);
        Assert.Equal("Башня", session.Pack.Start.Name);
        Assert.Equal(0, terminal.Screen.Remaining);
    }

    private sealed class Clock : TimeProvider
    {
        private long _time;
        public override long GetTimestamp() => _time;
        public void Tick() => _time += TimestampFrequency;
    }

    private sealed class UpdatingTerminal(string title, Action update, params string[] script) : ITerminal
    {
        private bool _changed;
        public ScriptedTerminal Screen { get; } = new(script);

        public Input Read(Page page, int selected, int scroll, bool editing) => Screen.Read(page, selected, scroll, editing);

        public Input ReadUntil(Page page, int selected, int scroll, bool editing, Func<bool>? interrupted)
        {
            if (!_changed && page.Title.StartsWith(title, StringComparison.Ordinal))
            {
                _changed = true;
                update();
                if (interrupted?.Invoke() == true) return new(Key.Ignore);
            }
            return Read(page, selected, scroll, editing);
        }
    }

    [Theory]
    [InlineData(42, 16, true)]
    [InlineData(75, 24, false)]
    public void TheAuthorCanPutALessonOnTheFirstDoorWithoutEditingJson(int width, int height, bool ascii)
    {
        var session = ModFile.Edit(FileName, 37);
        var terminal = new ScriptedTerminal(
            "t", "1", "3", "2", "1", "1", "Заклёпка", "2", "bolt", "4", "2", "7", "1", "0", "m", "f", "q")
        { Width = width, Height = height, Ascii = ascii };
        WorkshopScreen.Open(session, new Menu(terminal), edit: true);

        Assert.Equal(0, terminal.Remaining);
        Assert.Null(session.Editor!.Error);
        Assert.False(session.Editor.Dirty);
        var pack = ModFile.Read(FileName);
        Assert.Equal(3, pack.Budget);
        var node = pack.Start.Exits[0].Talent!;
        Assert.Equal(("bolt", "Заклёпка", 2), (node.Id, node.Name, node.Cost));
        Assert.Null(pack.Start.Exits[1].Talent);
        Assert.Contains(terminal.Frames, frame => frame.Contains("Заклёпка") && frame.Contains("bolt"));
        Assert.All(terminal.Frames, frame => Assert.All(frame.Split('\n'), line => Assert.True(line.Length < width)));
    }
}
