using System.Text.Json.Nodes;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class NetworkJournalTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("botd-host-");
    private SaveStore Store => new(Path.Combine(_folder.FullName, "party.network.sqlite"));
    public void Dispose() => _folder.Delete(true);

    private static PartyCampaign Camp() => PartyCampaign.Start(
        [new("Лис", CharacterClassEnum.Shadow), new("Ива", CharacterClassEnum.Mage)], 37);

    private static NetworkCommit Purchase(int seat, Guid request) => new(seat, request, "buy:Cover",
        [new PartyDecision.Personal(seat, new Decision.BuySkill(SkillId.Cover))]);

    private static NetworkCommit Enter(int proposal = 1) => new(1, Guid.NewGuid(), $"yes-{Guid.NewGuid():N}",
        [new PartyDecision.Propose(0, new Decision.Enter(Route.Treasury)),
            new PartyDecision.Confirm(0, proposal), new PartyDecision.Confirm(1, proposal)]);

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void OnlyTheFinalVoteAdvancesTheRevisionAndTheFileCanBeReviewed(int size)
    {
        var store = Store;
        using var session = store.OpenSession();
        Assert.Null(store.ReadNetwork());
        var local = PartyReplayTests.Fight(size);
        var run = PartyCampaign.Start(local.Roster, local.Seed, local.AttemptId);
        var start = NetworkJournal.Start(NetworkJournalJson.Instance, run);
        Assert.Equal(0, start.Revision);
        store.WriteNetwork(start);
        var journal = store.ReadNetwork()!
            .Append(new(0, Guid.NewGuid(), "buy:Cover", [local.History[0]]))
            .Append(new(0, Guid.NewGuid(), "set:1:Cover", [local.History[1]]));
        var vote = new NetworkCommit(size - 1, Guid.NewGuid(), $"yes-{Guid.NewGuid():N}", [.. local.History.Skip(2)]);
        journal = journal.Append(vote);
        Assert.Equal(3, journal.Revision);
        int seat = local.Battle!.ActiveSeat!.Value;
        var guard = new PartyDecision.Act(seat, Command.Guard);
        Assert.True(local.Play(seat, guard));
        journal = journal.Append(new(seat, Guid.NewGuid(), "guard", [guard]));
        store.WriteNetwork(journal);

        var bytes = store.ReadNetwork()!.Digest;
        var restored = store.ReadNetwork()!;
        Assert.Equal(4, restored.Revision);
        Assert.Equal(1, restored.Generation);
        Assert.Equal(local.AttemptId, restored.AttemptId);
        Assert.Equal(vote.RequestId, restored.Commits[2].RequestId);
        Assert.Equal(vote.ActionId, restored.Commits[2].ActionId);
        Assert.Equal(vote.Decisions, restored.Commits[2].Decisions);
        var copy = restored.Restore();
        Assert.Null(copy.Pending);
        Assert.Equal(local.History, copy.History);
        Assert.Equal(local.Battle.Time, copy.Battle!.Time);
        Assert.Equal(local.Battle.Events, copy.Battle.Events);
        Assert.Equal(local.Heroes[0].Gold, copy.Heroes[0].Gold);
        Assert.Equal(local.History, store.ReadForReview()!.Party!.History);
        Assert.Throws<InvalidDataException>(store.Read);
        Assert.Throws<InvalidDataException>(store.ReadParty);
        Assert.Equal(bytes, store.ReadNetwork()!.Digest);
        Assert.True(File.Exists(store.Location));
        Assert.Empty(_folder.EnumerateDirectories());
    }

    [Fact]
    public void OnlyANewRosterMayStartANetworkJournal()
    {
        var existing = PartyReplayTests.Fight(2);
        Assert.Throws<InvalidDataException>(() => NetworkJournal.Start(NetworkJournalJson.Instance, existing));
        Store.WriteParty(existing);
        var bytes = Store.Checkpoint();
        Assert.Throws<InvalidDataException>(Store.ReadNetwork);
        Assert.Equal(bytes, Store.Checkpoint());
        Store.Write(Campaign.Start("Лис", CharacterClassEnum.Shadow, 37));
        bytes = Store.Checkpoint();
        Assert.Throws<InvalidDataException>(Store.ReadNetwork);
        Assert.Equal(bytes, Store.Checkpoint());
    }

    [Fact]
    public void RequestIdentityIsScopedToTheSeatAndAppendCopiesTheInputBatch()
    {
        var request = Guid.NewGuid();
        var purchase = Purchase(0, request);
        var empty = NetworkJournal.Start(NetworkJournalJson.Instance, Camp());
        var first = empty.Append(purchase);
        var modified = purchase.Decisions.SetItem(0, new PartyDecision.Personal(0, new Decision.Rest()));
        Assert.NotEqual(modified[0], first.Commits[0].Decisions[0]);
        var second = first.Append(Purchase(1, request));
        Assert.Empty(empty.Commits);
        Assert.Single(first.Commits);
        Assert.Throws<InvalidDataException>(() => second.Append(Purchase(0, request)));
        Assert.Throws<InvalidDataException>(() => second.Append(purchase with { ActionId = "rest" }));
        Store.WriteNetwork(second);
        var run = Store.ReadNetwork()!.Restore();
        Assert.All(run.Heroes, h => Assert.True(h.Knows(SkillId.Cover)));
        Assert.Equal(2, run.History.Count);
    }

    [Fact]
    public void AFaultDuringTheFinalVoteRollsBackTheWholeRevisionAndAllowsRetry()
    {
        var store = Store;
        var first = NetworkJournal.Start(NetworkJournalJson.Instance, Camp()).Append(Purchase(0, Guid.NewGuid()));
        store.CreateNetwork(first);
        var voted = first.Append(Enter(proposal: 2));
        store.Sql("""
            CREATE TRIGGER reject_vote BEFORE INSERT ON decision
            WHEN NEW.revision = 2 AND NEW.position = 3 BEGIN SELECT RAISE(ABORT, 'rejected'); END
            """);
        var original = store.Checkpoint();
        Assert.Throws<IOException>(() => store.WriteNetwork(voted));
        Assert.Equal(original, store.Checkpoint());
        Assert.Equal(first.Digest, store.ReadNetwork()!.Digest);
        Assert.Equal("1", store.Sql("SELECT count(*) FROM network_commit"));
        Assert.Equal("1", store.Sql("SELECT count(*) FROM decision"));

        store.Sql("DROP TRIGGER reject_vote");
        store.WriteNetwork(voted);
        Assert.Equal(voted.Digest, store.ReadNetwork()!.Digest);
        Assert.Equal("3", store.Sql("SELECT count(*) FROM decision WHERE revision = 2"));
        Assert.Equal(new SaveInspection(2, 4, 2, 0, 0), store.CheckIntegrity());
    }

    [Fact]
    public void AnAbortedReplacementNeverPublishesTheTemporaryJournal()
    {
        Directory.CreateDirectory(Store.Location);
        var error = Record.Exception(() => Store.WriteNetwork(NetworkJournal.Start(NetworkJournalJson.Instance, Camp())));
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Empty(_folder.EnumerateFiles());
        Assert.True(Directory.Exists(Store.Location));
    }

    [Theory]
    [InlineData("Version", "Версия")]
    [InlineData("Revision", "Редакция")]
    [InlineData("NetworkVersion", "сетевой журнал")]
    public void ChecksTheJournalAndRulesVersionsBeforeParsingRemovedCommands(string field, string expected)
    {
        var journal = NetworkJournal.Start(NetworkJournalJson.Instance, Camp()).Append(Enter());
        var doc = JsonNode.Parse(NetworkJournalJson.Instance.Encode(journal))!;
        doc[field] = -1;
        doc["Commits"]![0]!["Decisions"]![0]!["party"] = "removed";
        string broken = doc.ToJsonString();
        Assert.Contains(expected, Assert.Throws<InvalidDataException>(() => NetworkJournalJson.Read(Projection.Input(broken))).Message);
        Assert.Contains(expected, Assert.Throws<InvalidDataException>(() => Replay.ReadForReview(Projection.Input(broken))).Message);
    }

    [Theory]
    [InlineData("null commit")]
    [InlineData("null decision")]
    [InlineData("null member")]
    [InlineData("invalid name")]
    [InlineData("invalid class")]
    [InlineData("numeric class")]
    [InlineData("foreign seat")]
    [InlineData("stale vote")]
    [InlineData("incomplete")]
    [InlineData("declined")]
    [InlineData("mixed actions")]
    [InlineData("duplicate")]
    [InlineData("revision")]
    [InlineData("generation")]
    [InlineData("request")]
    [InlineData("control")]
    [InlineData("too long")]
    [InlineData("unknown field")]
    public void InvalidNetworkEnvelopesAreRejectedForReplayAndReview(string problem)
    {
        var journal = NetworkJournal.Start(NetworkJournalJson.Instance, Camp()).Append(Enter());
        var doc = JsonNode.Parse(NetworkJournalJson.Instance.Encode(journal))!;
        var commits = doc["Commits"]!.AsArray();
        var last = commits[0]!;
        var decisions = last["Decisions"]!.AsArray();
        switch (problem)
        {
            case "null commit": commits[0] = null; break;
            case "null decision": decisions[0] = null; break;
            case "null member": doc["Roster"]![0] = null; break;
            case "invalid name": doc["Roster"]![0]!["Name"] = "Лис\n"; break;
            case "invalid class": doc["Roster"]![0]!["Class"] = "Shadow, Shadow"; break;
            case "numeric class": doc["Roster"]![0]!["Class"] = 1; break;
            case "foreign seat": last["Seat"] = 0; break;
            case "stale vote": decisions[^1]!["Proposal"] = 2; break;
            case "incomplete": decisions.RemoveAt(1); break;
            case "declined": decisions[^1]!["party"] = "decline"; break;
            case "mixed actions":
                decisions[^1] = JsonNode.Parse("""{"party":"personal","Seat":1,"Action":{"action":"switchSkills"}}""");
                break;
            case "duplicate": commits.Add(last.DeepClone()); doc["CommittedRevision"] = 2; break;
            case "revision": doc["CommittedRevision"] = 0; break;
            case "generation": doc["Generation"] = 0; break;
            case "request": last["RequestId"] = Guid.Empty; break;
            case "control": last["ActionId"] = "yes-\u001b[0m"; break;
            case "too long": last["ActionId"] = new string('x', 65); break;
            case "unknown field": last["Ticket"] = "blocked"; break;
        }
        var broken = doc.ToJsonString();
        Assert.Throws<InvalidDataException>(() => NetworkJournalJson.Read(Projection.Input(broken)));
        Assert.Throws<InvalidDataException>(() => Replay.ReadForReview(Projection.Input(broken)));
    }
}
