using System.Diagnostics;
using System.Text;
using BossOfTheDungeons.Infrastructure.Persistence.PGlite;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class SaveStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("botd-");
    private SaveStore Store => new(Path.Combine(_directory.FullName, "run.pglite"));
    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public void OnlyOneSessionMayOpenTheSamePathEvenBeforeTheFirstSave()
    {
        var store = Store;
        var same = new SaveStore(Path.Combine(_directory.FullName, ".", "run.pglite") + Path.DirectorySeparatorChar);
        var other = new SaveStore(Path.Combine(_directory.FullName, "other.pglite"));
        using (store.OpenSession())
        {
            using var independent = other.OpenSession();
            var error = Assert.Throws<IOException>(() => same.OpenSession());
            Assert.Contains("--no-save", error.Message);
            Assert.Throws<IOException>(() => store.OpenSession());
            Assert.Throws<IOException>(() => same.Write(Campaign.Start("Лис", CharacterClassEnum.Mage, 7)));
        }
        using var resumed = same.OpenSession();
        Assert.Null(same.ReadForReview());
        Assert.Empty(same.ReadChronicle().Attempts);
        Assert.Empty(_directory.EnumerateFileSystemInfos());
    }

    [Fact]
    public void MissingFolderAndReplacementOfAnExistingSaveAreSupported()
    {
        var store = new SaveStore(Path.Combine(_directory.FullName, "мои походы", "run.pglite"));
        Assert.Null(store.Read());
        var run = Campaign.Start("Ворон", CharacterClassEnum.Shadow, 72);
        using (store.OpenSession())
        {
            store.Write(run);
            Assert.Equal(CampaignState.Camp, store.Read()!.State);
            Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
            store.Write(run);
            store.Write(run);
        }
        Assert.Equal(CampaignState.Fighting, store.Read()!.State);
        Assert.Equal("1", store.Sql("SELECT count(*) FROM decision"));
        Assert.Equal("Ворон", store.Sql("SELECT name FROM hero WHERE seat=0"));
        Assert.Equal("on", store.Sql("SHOW fsync"));
        Assert.Empty(_directory.EnumerateFiles("*.json", SearchOption.AllDirectories));
        Assert.Single(_directory.EnumerateDirectories("run.pglite", SearchOption.AllDirectories));
    }

    [Fact]
    public void CancellingALobbyDiscardsItsPreparedDatabaseWithoutPublishingASave()
    {
        var store = Store;
        using (store.OpenSession())
        {
            store.PrepareNetwork();
            store.PrepareNetwork();
            var staging = Assert.Single(_directory.EnumerateDirectories());
            Assert.True(File.Exists(Path.Combine(staging.FullName, "PG_VERSION")));
            Assert.False(File.Exists(Path.Combine(staging.FullName, SaveDatabase.Marker)));
            Assert.False(Path.Exists(store.Location));
            Assert.Null(store.ReadNetwork());
        }
        Assert.Empty(_directory.EnumerateFileSystemInfos());
    }

    [Fact]
    public void AnUnexpectedDatabaseCannotReplaceASlotObservedAsEmpty()
    {
        var waiting = Store;
        var other = new SaveStore(Path.Combine(_directory.FullName, "other.pglite"));
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        other.Write(run);
        using (waiting.OpenSession())
        {
            Assert.Null(waiting.Read());
            waiting.PrepareNetwork();
            Directory.Move(other.Location, waiting.Location);
            Assert.Throws<IOException>(() => waiting.Write(Campaign.Start("Ива", CharacterClassEnum.Mage, 8)));
        }
        Assert.Equal(run.AttemptId, waiting.Read()!.AttemptId);
    }

    [Fact]
    public void SuccessfulCommitsFlushTheWriteAheadLogAndFailedStatementsDoNotPublishData()
    {
        using var db = new PGliteConnection(_directory.FullName);
        db.ExecuteScript("CREATE TABLE sample (id int PRIMARY KEY, label text NOT NULL)");
        var initial = db.WalFlushes;
        const string label = "Ива ' $1;\n👑";
        db.Scalar("INSERT INTO sample VALUES (1, $1)", label);
        Assert.True(db.WalFlushes > initial);
        var duplicate = Assert.Throws<PGliteException>(() => db.Scalar("INSERT INTO sample VALUES (1, 'duplicate')"));
        Assert.Equal("23505", duplicate.SqlState);
        Assert.Equal(label, db.Scalar("SELECT label FROM sample"));
        db.Close();
    }

    [Fact]
    public void WorkerExclusivelyOwnsTheClusterUntilItHasClosed()
    {
        using var owner = new PGliteConnection(_directory.FullName);
        owner.ExecuteScript("CREATE TABLE sample (id int)");
        using (var competing = new PGliteConnection(_directory.FullName))
            Assert.Throws<IOException>(() => competing.Scalar("DROP TABLE sample"));
        owner.Close();

        using var next = new PGliteConnection(_directory.FullName);
        Assert.Equal("0", next.Scalar("SELECT count(*) FROM sample"));
    }

    [Fact]
    public void InspectionValidatesBothProjectionsAndDoesNotAdvanceTheCampaign()
    {
        var store = Store;
        Assert.Throws<InvalidDataException>(() => SaveInspection.Check(store));
        Assert.False(Path.Exists(store.Location));
        using (var session = CampaignSession.Open(store))
        {
            Assert.True(session.Start("Лис", CharacterClassEnum.Mage, 7));
            Assert.Equal(DecisionStatus.Accepted, session.Play(new Decision.Enter(Route.Treasury)).Status);
            Assert.Null(session.SaveError);
            Assert.Null(session.Archive!.Error);
        }
        Assert.Equal(new SaveInspection(1, 1, null, 1, 0), SaveInspection.Check(store));
        store.Sql("UPDATE chronicle SET version=99");
        Assert.Throws<InvalidDataException>(() => SaveInspection.Check(store));
        Assert.Single(store.Read()!.History);
    }

    [Fact]
    public void StorageSpansReportFailureWithoutContentsOrPaths()
    {
        using var root = new Activity("inspection").Start();
        using var listener = new ActivityListener();
        Activity? observed = null;
        listener.ShouldListenTo = source => source.Name == StorageDiagnostics.Name;
        listener.Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
            ActivitySamplingResult.AllData;
        listener.ActivityStopped = span =>
        {
            if (span.Parent == root) observed = span;
        };
        ActivitySource.AddActivityListener(listener);
        File.WriteAllText(Store.Location, "Private data");
        Assert.Throws<InvalidDataException>(Store.Read);
        Assert.NotNull(observed);
        Assert.Equal(ActivityStatusCode.Error, observed.Status);
        Assert.Equal("Read", observed.OperationName);
        Assert.Equal("postgresql", observed.GetTagItem("db.system.name"));
        Assert.Equal(nameof(InvalidDataException), observed.GetTagItem("error.type"));
        Assert.Equal(["db.system.name", "db.operation.name", "error.type"], observed.TagObjects.Select(tag => tag.Key));
    }

    [Fact]
    public void MissingHistoryOrRosterRowsCannotSilentlyChangeTheRun()
    {
        var store = Store;
        var party = PartyReplayTests.Fight(3);
        store.WriteParty(party);
        store.Sql("DELETE FROM hero WHERE seat=1");
        Assert.Throws<InvalidDataException>(store.ReadParty);
        store.WriteParty(party);
        store.Sql("DELETE FROM decision WHERE position=2");
        Assert.Throws<InvalidDataException>(store.ReadParty);
        Assert.Throws<InvalidDataException>(store.ReadForReview);
    }

    [Fact]
    public void AForeignDirectoryCannotBeInitialized()
    {
        var store = Store;
        Directory.CreateDirectory(store.Location);
        Assert.Throws<IOException>(() => store.Write(Campaign.Start("Лис", CharacterClassEnum.Mage, 7)));
        Assert.Empty(Directory.GetFileSystemEntries(store.Location));
    }

    [Fact]
    public void ExistingJsonIsNeitherReadNorConverted()
    {
        var store = new SaveStore(Path.Combine(_directory.FullName, "unrelated.json"));
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        using (var file = File.Create(store.Location)) Replay.Write(file, run);
        var original = File.ReadAllBytes(store.Location);
        Assert.Throws<InvalidDataException>(store.Read);
        Assert.Throws<InvalidDataException>(store.ReadForReview);
        Assert.Throws<InvalidDataException>(() => store.Write(run));
        Assert.Null(Store.Read());
        Assert.Equal(original, File.ReadAllBytes(store.Location));
        Assert.Single(_directory.EnumerateFileSystemInfos());
    }

    [Fact]
    public void ReplacingTheRunRollsBackRosterAndHistoryWhenAnInsertFails()
    {
        var store = Store;
        var first = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        Assert.True(first.Play(new Decision.Enter(Route.Treasury)));
        store.Write(first);
        var original = store.Checkpoint();
        store.Sql("ALTER TABLE hero ADD CONSTRAINT force_failure CHECK (name <> 'Ива')");
        var error = Assert.Throws<PGliteException>(() => store.Write(Campaign.Start("Ива", CharacterClassEnum.Warrior, 5)));
        Assert.Equal("23514", error.SqlState);
        Assert.Equal(original, store.Checkpoint());
        Assert.Equal(first.History, store.Read()!.History);
    }

    [Fact]
    public void AnUnknownSchemaIsRefusedWithoutModifyingIt()
    {
        var store = Store;
        store.Write(Campaign.Start("Лис", CharacterClassEnum.Mage, 7));
        store.Sql("UPDATE storage_format SET edition = 99");
        Assert.Throws<InvalidDataException>(store.Read);
        Assert.Throws<InvalidDataException>(() => store.Write(Campaign.Start("Ива", CharacterClassEnum.Shadow, 9)));
        using var db = new PGliteConnection(store.Location);
        Assert.Equal("99", db.Scalar("SELECT edition FROM storage_format"));
        Assert.Equal("Лис", db.Scalar("SELECT name FROM hero"));
    }

    [Fact]
    public void UnsupportedChronicleDoesNotBlockTheJournalOrGetOverwrittenByRetry()
    {
        var store = Store;
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        store.Write(run);
        store.WriteChronicle(RunBook.Empty.Record(run));
        string valid = store.Sql("SELECT document::text FROM run_book")!;
        Assert.DoesNotContain("Actions", valid);
        Assert.DoesNotContain(store.Location, valid);
        store.Sql("UPDATE chronicle SET version=99");
        using var lease = store.OpenSession();
        Assert.Throws<InvalidDataException>(store.ReadChronicle);
        var archive = new RunArchive(store);
        archive.Retry();
        Assert.NotNull(archive.Error);
        Assert.Throws<InvalidDataException>(store.ReadChronicle);
        Assert.Equal(run.AttemptId, store.Read()!.AttemptId);
        archive.Clear();
        Assert.Null(archive.Error);
        Assert.Empty(store.ReadChronicle().Attempts);
    }

    [Theory]
    [InlineData("\"Version\":1,", "\"Version\":2,")]
    [InlineData("\"Seed\":7,", "")]
    [InlineData("\"Attempts\":[", "\"Attempts\":[null,")]
    [InlineData("\"Enemies\":[]", "\"Enemies\":[\"Unknown\"]")]
    [InlineData("\"Skills\":[]", "\"Skills\":null")]
    [InlineData("\"Achievements\":[]", "\"Achievements\":[],\"Achievements\":[]")]
    public void InvalidChronicleProjectionsAreRejected(string part, string replacement)
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        string valid = Projection.Encode(RunBook.Empty.Record(run).Write);
        Assert.Contains(part, valid);
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(valid.Replace(part, replacement)));
        Assert.Throws<InvalidDataException>(() => RunBookJson.Read(input));
    }

    [Fact]
    public void OversizedPayloadIsRejectedBeforeWriting()
    {
        var error = Assert.Throws<InvalidDataException>(() =>
            Projection.Encode(stream => stream.SetLength(Projection.MaxBytes + 1)));
        Assert.Contains("велик", error.Message);
    }
}
