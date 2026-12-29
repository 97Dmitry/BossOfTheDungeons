using BossOfTheDungeons.Tests.Persistence;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class ArchiveScreenTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("botd-archive-");
    private SaveStore Store => new(Path.Combine(_folder.FullName, "run.json"));
    public void Dispose() => _folder.Delete(true);

    private List<string> Play(int width, int height, params string[] keys)
    {
        var terminal = new ScriptedTerminal(keys) { Width = width, Height = height };
        Assert.Equal(0, new Game(new Menu(terminal), Store, 37).Run());
        Assert.Equal(0, terminal.Remaining);
        Assert.All(terminal.Frames, f =>
        {
            string[] lines = f.Split('\n');
            Assert.Equal(height, lines.Length);
            Assert.All(lines, line => Assert.True(line.Length < width));
        });
        return terminal.Frames;
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void EmptyAndLongRowsDisplayWithoutWritingAndCancelRestoresSelection(int width, int height)
    {
        var frames = Play(width, height, "5", "1", "0", "2", "0", "4", "1", "0", "q");
        Assert.Contains("Записей пока нет", frames[2]);
        Assert.Contains("Записей пока нет", frames[4]);
        Assert.Contains("Энциклопедия", frames[6]);
        Assert.Empty(_folder.EnumerateFiles());
        var first = Campaign.Start(new string('Ж', Character.NameLimit), CharacterClassEnum.ShadowMage, int.MinValue);
        var second = Campaign.Start("Лис", CharacterClassEnum.Ranger, 6);
        Store.WriteChronicle(RunBook.Empty.Record(first).Record(second));
        var before = File.ReadAllBytes(Store.ChroniclePath);
        var list = Play(width, height, "5", "1", "s", "", "1", "0", "6", "1", "q");
        Assert.Equal(list[3], list[5]);
        Assert.Equal(before, File.ReadAllBytes(Store.ChroniclePath));
        Assert.False(File.Exists(Store.FilePath));
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 24)]
    public void RetryAfterHandoffMarksTheExistingAttemptWithoutAnotherTurn(int width, int height)
    {
        var run = PartyCampaign.Start([new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37);
        var journal = NetworkJournal.Start(NetworkJournalJson.Instance, run);
        Store.WriteChronicle(RunBook.Empty.Record(run));
        Store.CreateNetwork(journal.Relinquish(journal.PrepareTransfer(1, Guid.NewGuid()).Transfer!));
        var archive = new RunArchive(Store);
        archive.Retry();
        Assert.Null(archive.Error);
        var attempt = Assert.Single(archive.Book.Attempts);
        Assert.Equal((run.AttemptId, 0, CampaignState.Camp), (attempt.Id, attempt.Decisions, attempt.State));
        var terminal = new ScriptedTerminal("1", "q") { Width = width, Height = height };
        ArchiveScreen.Open(new Menu(terminal), archive, () => { });
        Assert.Contains("Передано", terminal.Frames[^1]);
    }

    [Fact]
    public void RecordCanStartANewHeroWithTheSamePresetClassAndSeed()
    {
        var run = ModeReplayTests.Won();
        Store.Write(run);
        Store.WriteChronicle(RunBook.Empty.Record(run));
        var frames = Play(120, 36, "6", "2", "1", "2", "2", "", "Дозор", "q");
        Assert.Contains("Без фляги", frames[2]);
        Assert.Contains($"{run.ElapsedTicks} т.", frames[2]);
        Assert.Contains("78000", frames[2]);
        Assert.Contains("Заменить поход", frames[4]);
        var next = Store.Read()!;
        Assert.NotEqual(run.AttemptId, next.AttemptId);
        Assert.Equal((run.Rules, run.Seed, run.Hero.Class), (next.Rules, next.Seed, next.Hero.Class));
        Assert.Empty(next.History);
        var book = Store.ReadChronicle();
        Assert.Equal([next.AttemptId, run.AttemptId], book.Attempts.Select(a => a.Id));
        Assert.Equal(run.AttemptId, Assert.Single(book.Records).Id);
        Assert.Empty(next.Hero.Trophies);
    }

    [Fact]
    public void CampAndReviewRevealOnlyPlayedEncountersAndReturnToTheSameTurn()
    {
        var start = Play(120, 36, "1", "1", "Ива", "r", "0", "e", "4", "q");
        // A long temporary directory can wrap the path across centred lines.
        static string WithoutSpacing(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
        Assert.Contains(WithoutSpacing(Store.ChroniclePath), WithoutSpacing(start[0]));
        Assert.Contains("Энциклопедия", start[4]);
        var run = Store.Read()!;
        var book = Store.ReadChronicle();
        var before = File.ReadAllBytes(Store.ChroniclePath);
        var old = File.ReadAllBytes(Store.FilePath);
        Assert.Equal(run.History.Count, Assert.Single(book.Attempts).Decisions);
        var terminal = new ScriptedTerminal("1", "r", "1", "0", "0", "q") { Width = 120, Height = 36 };
        Chronicle.ReadOnly(run, new Menu(terminal));
        Assert.Contains("Энциклопедия", terminal.Frames[2]);
        Assert.Contains(run.Battle!.Enemies[0].Name, terminal.Frames[3]);
        Assert.Equal(terminal.Frames[1], terminal.Frames[^1]);
        Assert.Equal(before, File.ReadAllBytes(Store.ChroniclePath));
        Assert.Equal(old, File.ReadAllBytes(Store.FilePath));
    }

    [Fact]
    public void ResetRequiresConsentAndReopeningTheJournalDoesNotUndoIt()
    {
        Play(100, 25, "1", "1", "Ива", "e", "q");
        var old = File.ReadAllBytes(Store.FilePath);
        var saved = File.ReadAllBytes(Store.ChroniclePath);
        Play(100, 25, "6", "6", "1", "q");
        Assert.Equal(saved, File.ReadAllBytes(Store.ChroniclePath));
        Play(100, 25, "6", "6", "2", "q");
        Play(100, 25, "1", "q");
        Assert.Empty(Store.ReadChronicle().Attempts);
        Assert.Equal(old, File.ReadAllBytes(Store.FilePath));
        Play(100, 25, "6", "5", "0", "q");
        Assert.Equal(Store.Read()!.AttemptId, Assert.Single(Store.ReadChronicle().Attempts).Id);
        Assert.Equal(old, File.ReadAllBytes(Store.FilePath));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("""{"Version":99,"Attempts":[],"Records":[],"Achievements":[],"Knowledge":null}""")]
    public void DamagedChronicleDoesNotBlockTheJournalOrGetOverwritten(string content)
    {
        File.WriteAllText(Store.ChroniclePath, content);
        var frames = Play(100, 25, "1", "1", "Ива", "e", "q");
        Assert.Contains("Ошибка хроники", frames[^1]);
        Assert.Equal(CampaignState.Fighting, Store.Read()!.State);
        Play(100, 25, "6", "5", "0", "6", "1", "q");
        Assert.Equal(content, File.ReadAllText(Store.ChroniclePath));
        Play(100, 25, "6", "6", "2", "5", "0", "q");
        Assert.Single(Store.ReadChronicle().Attempts);
    }

    [Fact]
    public void FailureBetweenWritesCanBeRetriedFromDiskWithoutReplayingATurn()
    {
        var destination = Directory.CreateDirectory(Store.ChroniclePath);
        var frames = Play(100, 25, "1", "1", "Ива", "e", "4", "q");
        Assert.Contains("Ошибка хроники", frames[^1]);
        var journal = File.ReadAllBytes(Store.FilePath);
        destination.Delete();
        Play(100, 25, "6", "5", "0", "q");
        Assert.Equal(2, Assert.Single(Store.ReadChronicle().Attempts).Decisions);
        Assert.Equal(journal, File.ReadAllBytes(Store.FilePath));
        Assert.Empty(new SaveStore(Path.Combine(_folder.FullName, "other.json")).ReadChronicle().Attempts);
    }

    [Fact]
    public void AFailedJournalWriteLeavesTheWholeChronicleUntouched()
    {
        Store.WriteChronicle(RunBook.Empty);
        var before = File.ReadAllBytes(Store.ChroniclePath);
        Directory.CreateDirectory(Store.FilePath);
        var terminal = new ScriptedTerminal("1", "1", "2", "1", "Ива", "q");
        Assert.Equal(1, new Game(new Menu(terminal), Store, 37).Run());
        Assert.Contains("Не сохранено", terminal.Frames[^1]);
        Assert.Equal(before, File.ReadAllBytes(Store.ChroniclePath));
        Assert.Single(_folder.EnumerateFiles());
    }
}
