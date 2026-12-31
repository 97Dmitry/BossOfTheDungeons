using System.Diagnostics;
using System.Text;
using Microsoft.Data.Sqlite;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class SaveStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("botd-");
    private SaveStore Store => new(Path.Combine(_directory.FullName, "run.sqlite"));
    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public void OnlyOneSessionMayOpenTheSamePathEvenBeforeTheFirstSave()
    {
        var store = Store;
        var same = new SaveStore(Path.Combine(_directory.FullName, ".", "run.sqlite") + Path.DirectorySeparatorChar);
        var other = new SaveStore(Path.Combine(_directory.FullName, "other.sqlite"));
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
    public void SavingTwiceInANewDirectoryCreatesOneSqliteFileAndOneDecision()
    {
        var store = new SaveStore(Path.Combine(_directory.FullName, "мои походы", "run.sqlite"));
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
        Assert.Equal("delete", store.Sql("PRAGMA journal_mode"));
        Assert.Equal("ok", store.Sql("PRAGMA integrity_check"));
        Assert.Null(store.Sql("PRAGMA foreign_key_check"));
        Assert.Equal("2", store.Sql("PRAGMA user_version"));
        Assert.Equal("424F5444", store.Sql("SELECT printf('%08X', application_id) FROM pragma_application_id")); // BOTD
        var file = Assert.Single(_directory.EnumerateFiles("*", SearchOption.AllDirectories));
        Assert.Equal(store.Location, file.FullName);
        using var stream = file.OpenRead();
        Span<byte> header = stackalloc byte[16];
        stream.ReadExactly(header);
        Assert.True(header.SequenceEqual("SQLite format 3\0"u8));
    }

    [Fact]
    public void RepeatedCheckpointsAppendOnlyNewDecisionsOfTheSameRun()
    {
        var store = Store;
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        store.Write(run);
        store.Sql("""
            CREATE TRIGGER preserve_history BEFORE DELETE ON decision
            BEGIN SELECT RAISE(ABORT, 'unexpected rewrite'); END;
            CREATE TRIGGER preserve_payload BEFORE UPDATE ON decision
            BEGIN SELECT RAISE(ABORT, 'unexpected rewrite'); END
            """);
        using (store.OpenSession())
        {
            run = store.Read()!;
            Assert.True(run.Play(new Decision.Act(Command.Guard)));
            store.Write(run);
            store.Write(run);
        }
        Assert.Equal("2", store.Sql("SELECT count(*) FROM decision WHERE revision IS NULL"));
        Assert.Equal(run.History, store.Read()!.History);
    }

    [Fact]
    public void CancellingALobbyDiscardsItsPreparedDatabaseWithoutPublishingASave()
    {
        var store = Store;
        using (store.OpenSession())
        {
            store.PrepareNetwork();
            store.PrepareNetwork();
            var staging = Assert.Single(_directory.EnumerateFiles(".botd-*.sqlite"));
            Assert.True(staging.Length > 0);
            Assert.False(Path.Exists(store.Location));
            Assert.Null(store.ReadNetwork());
        }
        Assert.Empty(_directory.EnumerateFileSystemInfos());
    }

    [Fact]
    public void AnUnexpectedDatabaseCannotReplaceASlotObservedAsEmpty()
    {
        var waiting = Store;
        var other = new SaveStore(Path.Combine(_directory.FullName, "other.sqlite"));
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        other.Write(run);
        using (waiting.OpenSession())
        {
            Assert.Null(waiting.Read());
            waiting.PrepareNetwork();
            File.Move(other.Location, waiting.Location);
            Assert.Throws<IOException>(() => waiting.Write(Campaign.Start("Ива", CharacterClassEnum.Mage, 8)));
        }
        Assert.Equal(run.AttemptId, waiting.Read()!.AttemptId);
    }

    [Fact]
    public void PathsAndNamesAreBoundAsDataAndAClosedSaveIsPortable()
    {
        const string name = "О'Брайен";
        var store = new SaveStore(Path.Combine(_directory.FullName, "Ива; #1% ' run.sqlite"));
        var run = Campaign.Start(name, CharacterClassEnum.Mage, 7);
        store.Write(run);
        Assert.Equal(name, store.Sql("SELECT name FROM hero WHERE name = $1", name));
        File.Move(store.Location, Store.Location);
        Assert.Equal(run.AttemptId, Store.Read()!.AttemptId);
        Assert.Equal(name, Store.Read()!.Hero.Name);
    }

    [Fact]
    public void ASecondSqliteWriterIsBlockedUntilTheGameClosesItsSession()
    {
        var store = Store;
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        const string change = "UPDATE hero SET name = 'Ива'";
        using (store.OpenSession())
        {
            store.Write(run);
            var busy = Assert.Throws<SqliteException>(() => store.Sql(change));
            Assert.Contains(busy.SqliteErrorCode, new[] { 5, 6 }); // SQLITE_BUSY or SQLITE_LOCKED
            Assert.Equal(run.Hero.Name, store.Read()!.Hero.Name);
        }
        store.Sql(change);
        Assert.Equal("Ива", store.Read()!.Hero.Name);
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
        Assert.Equal("sqlite", observed.GetTagItem("db.system.name"));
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
    public void AForeignSqliteDatabaseCannotBeAdoptedAsAGameSlot()
    {
        var store = Store;
        File.Create(store.Location).Dispose();
        store.Sql("CREATE TABLE notes (body TEXT NOT NULL); INSERT INTO notes VALUES ('Ива')");
        var original = store.Checkpoint();
        Assert.Throws<InvalidDataException>(store.Read);
        Assert.Throws<InvalidDataException>(store.CheckIntegrity);
        Assert.Throws<InvalidDataException>(() => store.Write(Campaign.Start("Лис", CharacterClassEnum.Mage, 7)));
        Assert.Equal(original, store.Checkpoint());
        Assert.Equal("Ива", store.Sql("SELECT body FROM notes"));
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
        store.Sql("""
            CREATE TRIGGER reject_hero BEFORE INSERT ON hero
            WHEN NEW.name = 'Ива' BEGIN SELECT RAISE(ABORT, 'rejected'); END
            """);
        var original = store.Checkpoint();
        Assert.Throws<IOException>(() => store.Write(Campaign.Start("Ива", CharacterClassEnum.Warrior, 5)));
        Assert.Equal(original, store.Checkpoint());
        Assert.Equal(first.History, store.Read()!.History);
    }

    [Theory]
    [InlineData("PRAGMA user_version = 99")]
    [InlineData("PRAGMA application_id = 123")]
    public void AnUnknownSchemaIsRefusedWithoutModifyingIt(string change)
    {
        var store = Store;
        store.Write(Campaign.Start("Лис", CharacterClassEnum.Mage, 7));
        store.Sql(change);
        string before = store.Checkpoint();
        Assert.Throws<InvalidDataException>(store.Read);
        Assert.Throws<InvalidDataException>(() => store.Write(Campaign.Start("Ива", CharacterClassEnum.Shadow, 9)));
        Assert.Equal(before, store.Checkpoint());
        Assert.Equal("Лис", store.Sql("SELECT name FROM hero"));
    }

    [Fact]
    public void UnsupportedChronicleDoesNotBlockTheJournalOrGetOverwrittenByRetry()
    {
        var store = Store;
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        store.Write(run);
        store.WriteChronicle(RunBook.Empty.Record(run));
        string valid = Projection.Encode(store.ReadChronicle().Write);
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
    [InlineData("\"Version\":2,", "\"Version\":1,")]
    [InlineData("\"Gates\":\"None\"", "\"Gates\":\"Unknown\"")]
    [InlineData("\"Mines\":\"None\"", "\"Mines\":\"Keep\"")]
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
