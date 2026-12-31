namespace BossOfTheDungeons.Tests.Persistence;

public sealed class StorageIntegrityTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("botd-check-");
    private SaveStore Store => new(Path.Combine(_root.FullName, "run.sqlite"));
    public void Dispose() => _root.Delete(true);

    private SaveStore SaveSolo()
    {
        var store = Store;
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        using (store.OpenSession())
        {
            store.Write(run);
            store.WriteChronicle(RunBook.Empty.Record(run));
        }
        return store;
    }

    [Fact]
    public void InspectionLeavesTheSlotAndChronicleUntouched()
    {
        Assert.Throws<InvalidDataException>(Store.CheckIntegrity);
        Assert.False(Path.Exists(Store.Location));
        var store = SaveSolo();
        string original = store.Checkpoint();
        Assert.Equal(new SaveInspection(1, 1, null, 1, 0), store.CheckIntegrity());
        var run = store.Read()!;
        Assert.Equal(run.AttemptId, Assert.Single(store.ReadChronicle().Attempts).Id);
        Assert.Equal(original, store.Checkpoint());
    }

    [Theory]
    [InlineData("UPDATE campaign SET seed=7.5")]
    [InlineData("UPDATE campaign SET seed=4294967303")]
    [InlineData("UPDATE attempt SET transferred=2")]
    public void SQLiteRefusesLossyNumericConversions(string sql)
    {
        var store = SaveSolo();
        Assert.Equal(19, Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Sql(sql)).SqliteErrorCode);
        Assert.Equal(7, store.Read()!.Seed);
        Assert.False(Assert.Single(store.ReadChronicle().Attempts).Transferred);
    }

    [Theory]
    [InlineData("UPDATE decision SET position = 2")]
    [InlineData("UPDATE campaign SET history_length = 2")]
    [InlineData("UPDATE decision SET payload = '{\"party\":\"act\"}'")]
    [InlineData("UPDATE hero SET seat = 1")]
    [InlineData("UPDATE hero SET attempt = 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee'")]
    public void BrokenLocalRowsAreRejectedByInspectionAndReview(string damage)
    {
        var store = SaveSolo();
        Corrupt(store, damage);
        Assert.Throws<InvalidDataException>(store.Read);
    }

    [Theory]
    [InlineData("PRAGMA ignore_check_constraints=ON; " +
        "INSERT INTO chronicle(slot,version,attempts,records,discoveries) " +
        "SELECT 2,version,attempts,records,discoveries FROM chronicle")]
    [InlineData("DELETE FROM chronicle")]
    [InlineData("UPDATE attempt SET position = 2")]
    public void CheckpointsAndRetriesPreserveDamagedChroniclesUntilExplicitReset(string damage)
    {
        var store = Store;
        var previous = Campaign.Start("Ива", CharacterClassEnum.Mage, 8);
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        using (store.OpenSession())
        {
            store.Write(run);
            store.WriteChronicle(RunBook.Empty.Record(previous));
        }
        store.Sql(damage);
        Assert.Throws<InvalidDataException>(store.CheckIntegrity);
        Assert.Contains("хроники", Assert.Throws<InvalidDataException>(store.ReadChronicle).Message);
        using (var session = CampaignSession.Open(store))
        {
            var archive = Assert.IsType<RunArchive>(session.Archive);
            Assert.NotNull(archive.Error);
            Assert.Equal(DecisionStatus.Accepted, session.Play(new Decision.Enter(Route.Treasury)).Status);
            Assert.Null(session.SaveError);
            Assert.NotNull(archive.Error);
            archive.Retry();
            Assert.NotNull(archive.Error);
        }
        Assert.Equal(previous.AttemptId.ToString(), store.Sql("SELECT id FROM attempt"));
        Assert.Single(store.Read()!.History);
        Assert.Throws<InvalidDataException>(store.ReadChronicle);
        using (store.OpenSession())
        {
            var archive = new RunArchive(store);
            archive.Clear();
            Assert.Null(archive.Error);
            Assert.Empty(store.ReadChronicle().Attempts);
        }
    }

    [Theory]
    [InlineData("hero")]
    [InlineData("decision")]
    public void ExplicitReplacementRemovesOrphansAndRetainsTheChronicle(string table)
    {
        var store = SaveSolo();
        var previous = store.Read()!.AttemptId;
        store.Sql($"PRAGMA foreign_keys=OFF; UPDATE {table} SET attempt='aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee'");
        using (var session = CampaignSession.Open(store))
        {
            Assert.NotNull(session.LoadError);
            Assert.False(session.Start("Ива", CharacterClassEnum.Mage, 8));
            Assert.True(session.Start("Ива", CharacterClassEnum.Mage, 8, replace: true));
            Assert.Null(session.SaveError);
        }
        Assert.Equal("Ива", store.Read()!.Hero.Name);
        Assert.Contains(store.ReadChronicle().Attempts, a => a.Id == previous);
        Assert.Equal(new SaveInspection(1, 0, null, 2, 0), store.CheckIntegrity());
    }

    [Fact]
    public void AHostJournalCanBeInspectedBeforeTheFirstChronicleUpdate()
    {
        var party = PartyReplayTests.Fight(3);
        var journal = PartyHistory.Journal(party);
        Store.CreateNetwork(journal);
        Assert.Equal(new SaveInspection(3, party.History.Count, journal.Revision, 0, 0), Store.CheckIntegrity());
    }

    [Fact]
    public void APartyWithoutAHostJournalCannotBeSavedOrReviewed()
    {
        var store = Store;
        var party = PartyCampaign.Start([new("Лис", CharacterClassEnum.Shadow), new("Ива", CharacterClassEnum.Mage)], 37);
        store.CreateNetwork(NetworkJournal.Start(NetworkJournalJson.Instance, party));
        const string changeKind = "UPDATE campaign SET kind='party', history_length=0";
        Assert.Equal(19, Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Sql(changeKind)).SqliteErrorCode);
        Corrupt(store, "DELETE FROM network_owner; " + changeKind);
        Assert.Throws<InvalidDataException>(store.ReadNetwork);
    }

    [Theory]
    [InlineData("UPDATE network_owner SET revision = 2")]
    [InlineData("UPDATE network_commit SET seat = 0 WHERE revision = 3")]
    [InlineData("DELETE FROM decision WHERE revision = 2")]
    [InlineData("UPDATE decision SET revision = NULL WHERE revision = 2")]
    [InlineData("INSERT INTO network_owner(attempt,format,generation,host,status,transfer,revision,digest) " +
        "SELECT 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',format,generation,host,status,transfer,revision,digest FROM network_owner")]
    [InlineData("DELETE FROM network_owner")]
    [InlineData("UPDATE decision SET position = 4 WHERE revision = 3 AND position = 3")]
    [InlineData("UPDATE decision SET position = 2 WHERE revision = 1")]
    [InlineData("UPDATE network_commit SET revision = 4 WHERE revision = 3; UPDATE decision SET revision = 4 WHERE revision = 3")]
    public void NetworkChecksSeeRowsAndOrdinalsHiddenByTheReplayProjection(string damage)
    {
        var store = Store;
        var party = PartyReplayTests.Fight(2);
        var start = PartyCampaign.Start(party.Roster, party.Seed, party.AttemptId);
        var journal = NetworkJournal.Start(NetworkJournalJson.Instance, start)
            .Append(new(0, Guid.NewGuid(), "buy:Cover", [party.History[0]]))
            .Append(new(0, Guid.NewGuid(), "set:1:Cover", [party.History[1]]))
            .Append(new(1, Guid.NewGuid(), $"yes-{Guid.NewGuid():N}", [.. party.History.Skip(2)]));
        store.CreateNetwork(journal);
        Assert.Equal(new SaveInspection(2, 5, 3, 0, 0), store.CheckIntegrity());
        Corrupt(store, damage);
        Assert.Throws<InvalidDataException>(store.ReadNetwork);
    }

    private static void Corrupt(SaveStore store, string change)
    {
        // Simulate damage that a normal SQLite writer cannot introduce.
        store.Sql("PRAGMA foreign_keys = OFF; PRAGMA ignore_check_constraints = ON; " + change);
        var broken = store.Checkpoint();
        Assert.Throws<InvalidDataException>(store.CheckIntegrity);
        Assert.Throws<InvalidDataException>(store.ReadForReview);
        Assert.Equal(broken, store.Checkpoint());
    }

    [Fact]
    public void InspectionRejectsAnUnexpectedPersistentJournalMode()
    {
        var store = SaveSolo();
        Assert.Equal("wal", store.Sql("PRAGMA journal_mode = WAL"));
        var original = store.Checkpoint();
        Assert.Throws<InvalidDataException>(store.CheckIntegrity);
        Assert.Throws<InvalidDataException>(store.Read);
        Assert.Equal(original, store.Checkpoint());
        Assert.Equal("wal", store.Sql("PRAGMA journal_mode"));
    }

    [Fact]
    public void OversizedChronicleFieldCannotBeHiddenByJsonWhitespace()
    {
        var store = SaveSolo();
        store.Sql("UPDATE attempt SET start = start || $1", new string(' ', Projection.MaxBytes));
        Assert.Throws<InvalidDataException>(store.ReadChronicle);
        Assert.Throws<InvalidDataException>(store.CheckIntegrity);
        Assert.Single(store.Read()!.History);
    }

    [Fact]
    public void OversizedStoredDecisionIsRejectedAndTheSlotCanBeReplacedExplicitly()
    {
        var store = SaveSolo();
        // Whitespace keeps the decision valid, so only the size limit can reject it.
        store.Sql("UPDATE decision SET payload = payload || $1", new string(' ', Projection.MaxBytes));
        var broken = store.Checkpoint();
        Assert.Throws<InvalidDataException>(store.Read);
        Assert.Throws<InvalidDataException>(store.CheckIntegrity);
        Assert.Equal(broken, store.Checkpoint());
        using (var session = CampaignSession.Open(store))
        {
            Assert.NotNull(session.LoadError);
            Assert.False(session.Start("Ива", CharacterClassEnum.Mage, 3));
            Assert.True(session.Start("Ива", CharacterClassEnum.Mage, 3, replace: true));
            Assert.Null(session.SaveError);
        }
        Assert.Equal("Ива", store.Read()!.Hero.Name);
    }
}
