using BossOfTheDungeons.Infrastructure.Persistence.PGlite;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class StorageIntegrityTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("botd-check-");
    private SaveStore Store => new(Path.Combine(_root.FullName, "run.pglite"));
    public void Dispose() => _root.Delete(true);

    [Fact]
    public void InspectionLeavesTheSlotAndChronicleUntouched()
    {
        var store = Store;
        Assert.Throws<InvalidDataException>(store.CheckIntegrity);
        Assert.False(Path.Exists(store.Location));
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 7);
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        using (store.OpenSession())
        {
            store.Write(run);
            store.WriteChronicle(RunBook.Empty.Record(run));
        }

        Assert.Equal(new SaveInspection(1, 1, null, 1, 0), store.CheckIntegrity());
        using (var db = new SaveDatabase(store.Location))
        {
            Assert.Equal(run.AttemptId, db.Journal.Read(Replay.Read)!.AttemptId);
            Assert.Equal(run.AttemptId, Assert.Single(db.Chronicle.Read().Attempts).Id);
            CheckCorruption(db, "UPDATE decision SET position = 2", "decisions");
            CheckCorruption(db, "UPDATE campaign SET history_length = 2", "journal");
            CheckCorruption(db, "UPDATE decision SET payload = '{\"party\":\"act\"}'", "decisions");
            CheckCorruption(db, "UPDATE hero SET seat = 1", "roster");
            CheckCorruption(db, "SET LOCAL synchronous_commit = off", "durability");
        }
    }

    [Theory]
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
        Assert.Contains("хроники", Assert.Throws<InvalidDataException>(store.CheckIntegrity).Message);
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
        using (var db = new SaveDatabase(store.Location))
        {
            Assert.Equal(previous.AttemptId.ToString(), db.Connection.Scalar("SELECT \"Id\" FROM attempt"));
            Assert.Single(db.Journal.Read(Replay.Read)!.History);
            Assert.Throws<InvalidDataException>(db.Chronicle.Read);
        }
        using (store.OpenSession())
        {
            var archive = new RunArchive(store);
            archive.Clear();
            Assert.Null(archive.Error);
            Assert.Empty(store.ReadChronicle().Attempts);
        }
    }

    [Fact]
    public void LocalPartyDoesNotRequireANetworkOwnerOrAnExistingChronicle()
    {
        var party = PartyReplayTests.Fight(3);
        Store.WriteParty(party);
        Assert.Equal(new SaveInspection(3, party.History.Count, null, 0, 0), Store.CheckIntegrity());
    }

    [Fact]
    public void NetworkChecksSeeRowsAndOrdinalsHiddenByTheReplayProjection()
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
        using (var db = new SaveDatabase(store.Location))
        {
            CheckCorruption(db, "UPDATE network_owner SET revision = 2", "journal");
            CheckCorruption(db, "UPDATE network_commit SET seat = 0 WHERE revision = 3", "commits");
            CheckCorruption(db, "DELETE FROM decision WHERE revision = 2", "commits");
            CheckCorruption(db, "UPDATE decision SET revision = NULL WHERE revision = 2", "decisions");
            CheckCorruption(db, "DELETE FROM network_owner", "journal");
            CheckCorruption(db, "UPDATE decision SET position = 4 WHERE revision = 3 AND position = 3", "decisions");
            CheckCorruption(db, """
                INSERT INTO network_commit
                    SELECT attempt, 4, seat, gen_random_uuid(), action_id FROM network_commit WHERE revision = 3;
                UPDATE decision SET revision = 4 WHERE revision = 3;
                DELETE FROM network_commit WHERE revision = 3
                """, "commits");
            // Nothing in the encoded replay includes the original SQL ordinal.
            db.Connection.Scalar("UPDATE decision SET position = 2 WHERE revision = 1");
            Assert.Equal(journal.Digest, db.Journal.Read(NetworkJournalJson.Read)!.Digest);
        }
        Assert.Contains("решений", Assert.Throws<InvalidDataException>(store.CheckIntegrity).Message);
    }

    private static void CheckCorruption(SaveDatabase db, string change, string expected)
    {
        var inspect = SaveDatabase.Script("inspect");
        db.Connection.ExecuteScript($"BEGIN; {change};");
        try { Assert.Equal(expected, db.Connection.Scalar(inspect)); }
        finally { db.Connection.ExecuteScript("ROLLBACK"); }
        Assert.Equal("ok", db.Connection.Scalar(inspect));
    }

    [Fact]
    public void WorkerBoundsBothDirectionsAndContinuesAfterARejectedFrame()
    {
        using var db = new PGliteConnection(_root.FullName);
        string value = string.Concat(Enumerable.Repeat("Кузня 👑\r\n", 12000));
        Assert.Equal(value, db.Scalar("SELECT $1::text", value));
        Assert.Throws<InvalidDataException>(() => db.Scalar("SELECT $1::text", new string('x', 16 * 1024 * 1024)));
        // A control character expands to six bytes in the JSON reply.
        var error = Assert.Throws<PGliteException>(() => db.Scalar("SELECT repeat(chr(1), 3000000)"));
        Assert.Equal("54000", error.SqlState);
        Assert.Equal("42", db.Scalar("SELECT 42"));
        db.Close();
        db.Close();
        Assert.Throws<ObjectDisposedException>(() => db.Scalar("SELECT 1"));
    }
}
