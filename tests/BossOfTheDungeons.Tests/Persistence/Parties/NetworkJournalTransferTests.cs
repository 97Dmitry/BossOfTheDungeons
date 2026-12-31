using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Tests.Progression;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class NetworkJournalTransferTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("botd-transfer-");
    private SaveStore Store(string name) => new(Path.Combine(_folder.FullName, name));
    public void Dispose() => _folder.Delete(true);

    private static NetworkJournal Camp() => NetworkJournal.Start(NetworkJournalJson.Instance, PartyCampaign.Start(
        [new("Лис", CharacterClassEnum.Shadow), new("Ива", CharacterClassEnum.Mage)], 37));

    private static NetworkCommit Purchase() => new(0, Guid.NewGuid(), "skill:Cover",
        [new PartyDecision.Personal(0, new Decision.BuySkill(SkillId.Cover))]);

    // Repack real runs at the same boundaries as the host. A proposal and its
    // consent are committed together, every other command is a separate revision.
    private static NetworkJournal From(PartyCampaign source, int? take = null, NetworkJournal? initial = null)
    {
        var journal = initial ?? NetworkJournal.Start(NetworkJournalJson.Instance, PartyCampaign.Start(source.Roster, source.Seed, source.AttemptId));
        var decisions = source.History.Take(take ?? source.History.Count).ToArray();
        for (int i = 0; i < decisions.Length;)
        {
            int start = i++;
            while (i < decisions.Length && decisions[i] is PartyDecision.Confirm) i++;
            string id = decisions[i - 1] switch
            {
                PartyDecision.Confirm => $"yes-{Guid.NewGuid():N}",
                PartyDecision.Act a => a.Action.Kind.ToString(),
                _ => "personal"
            };
            journal = journal.Append(new NetworkCommit(decisions[i - 1].Seat, Guid.NewGuid(), id, [.. decisions[start..i]]));
        }
        return journal;
    }

    [Fact]
    public void HandoffAfterTheBargainPreservesTheSecretPassageAndTheFinalReceipt()
    {
        var run = PartyCampaignTests.AtTrade();
        PartyCampaignTests.Agree(run, new Decision.Bargain(true));
        PartyCampaignTests.Agree(run, new Decision.Enter(Route.Shelter));
        PartyCampaignTests.Win(run);
        var source = From(run);
        var purchase = Assert.Single(source.Commits, commit =>
            commit.Decisions[0] is PartyDecision.Propose { Action: Decision.Bargain { Accept: true } });
        Assert.Equal(3, purchase.Decisions.Length);
        var target = Store("new-host");
        var waiting = source.PrepareTransfer(1, Guid.NewGuid());
        target.CreateNetwork(waiting);
        var released = source.Relinquish(waiting.Transfer!);
        target.WriteNetwork(target.ReadNetwork()!.Activate(released.Transfer!));
        var active = target.ReadNetwork()!;
        Assert.Equal(1, active.HostSeat);
        Assert.Contains(active.Commits, c => c.RequestId == purchase.RequestId);
        var restored = active.Restore();
        Assert.Contains(Route.Secret, restored.Routes);
        Assert.Equal(run.Heroes.Select(h => (h.Gold, h.Shards)), restored.Heroes.Select(h => (h.Gold, h.Shards)));
        Assert.False(restored.Play(new PartyDecision.Propose(restored.Leader, new Decision.Bargain(true))));
        PartyCampaignTests.Agree(restored, new Decision.Enter(Route.Secret));
        Assert.Equal(EnemyKind.Tollkeeper, Assert.Single(restored.Battle!.Enemies).Kind);
    }

    [Fact]
    public void EveryDurableBoundaryHasAtMostOneWriterEvenAfterRestart()
    {
        var source = Store("source");
        var target = Store("target");
        var active = Camp();
        source.CreateNetwork(active);
        var waiting = active.PrepareTransfer(1, Guid.NewGuid());
        var stamp = waiting.Transfer!;
        target.CreateNetwork(waiting);

        // A crash before release leaves the source in charge and the copy inert.
        Assert.Equal(HostStatus.Active, source.ReadNetwork()!.Status);
        waiting = target.ReadNetwork()!;
        Assert.Equal(HostStatus.Waiting, waiting.Status);
        Assert.Throws<InvalidDataException>(() => waiting.Append(Purchase()));
        Assert.Throws<InvalidDataException>(() => waiting.PrepareTransfer(1, Guid.NewGuid()));
        Assert.Throws<InvalidDataException>(() => target.WriteNetwork(active));
        Assert.Throws<InvalidDataException>(() => source.WriteNetwork(waiting));
        Assert.Throws<InvalidDataException>(() => waiting.Activate(stamp with { Id = Guid.NewGuid() }));

        // After release a lost permission can be resent, but the original file
        // is read-only even for an old instance retaining an active snapshot.
        source.WriteNetwork(source.ReadNetwork()!.Relinquish(stamp));
        var released = source.ReadNetwork()!;
        Assert.Equal(HostStatus.Transferred, released.Status);
        Assert.Equal((0, 1, 0), (released.HostSeat, released.Generation, released.Revision));
        Assert.Same(released, released.Relinquish(stamp));
        Assert.Throws<InvalidDataException>(() => released.Append(Purchase()));
        Assert.Throws<InvalidDataException>(() => released.Activate(stamp));
        Assert.Throws<InvalidDataException>(() => source.WriteNetwork(active.Append(Purchase())));
        Assert.Throws<InvalidDataException>(() => released.Relinquish(stamp with { To = 0 }));
        Assert.Equal(released.Digest, source.ReadNetwork()!.Digest);
        Assert.Equal(HostStatus.Waiting, target.ReadNetwork()!.Status);
        Assert.NotNull(source.ReadForReview()!.Party);

        target.WriteNetwork(target.ReadNetwork()!.Activate(released.Transfer!));
        var activated = target.ReadNetwork()!;
        Assert.Equal((1, 2, 0), (activated.HostSeat, activated.Generation, activated.Revision));
        Assert.Equal(active.AttemptId, activated.AttemptId);
        Assert.Equal(stamp, activated.Transfer);
        Assert.Same(activated, activated.Activate(stamp));
        target.WriteNetwork(activated.Append(Purchase()));
        var later = target.ReadNetwork()!;
        Assert.Same(later, later.Activate(stamp));
        Assert.Equal(1, later.Revision);
        Assert.Throws<InvalidDataException>(() => target.WriteNetwork(activated));
        Assert.Throws<InvalidDataException>(() => target.WriteNetwork(activated.Append(Purchase())));
        Assert.NotEqual(released.Digest, later.Digest);
    }

    [Fact]
    public void RebuildingTheChronicleAfterHandoffUsesTheRecipientsPathForEveryCircle()
    {
        var run = PartyRelease.Start(0, 2, 79400);
        Assert.True(new PartyRelease(run, PartyRelease.Arm.Complete).Measure().Won);
        const int seat = 1;
        var recipient = run.Heroes[seat];
        Assert.NotEqual(run.Heroes[0].Path, recipient.Path);

        var source = From(run);
        var waiting = source.PrepareTransfer(seat, Guid.NewGuid());
        var released = source.Relinquish(waiting.Transfer!);
        var target = Store("recipient");
        target.CreateNetwork(waiting.Activate(released.Transfer!));
        var archive = new RunArchive(target);
        archive.Retry();
        Assert.Null(archive.Error);

        var records = target.ReadChronicle().Records;
        Assert.Equal(Atlas.LastRank, records.Length);
        Assert.Equal(run.Atlas!.Circles.Select(c => c.Ticks), records.Select(r => r.Ticks));
        Assert.All(records, record => Assert.Equal((recipient.Name, recipient.Class, recipient.Path),
            (record.Name, record.Group.Start.Class, record.Path)));
        Assert.All(RunBook.Empty.Record(run, released).Records, record => Assert.Equal(run.Heroes[0].Path, record.Path));
    }

    [Fact]
    public void OwnershipCanChangeTwiceWithoutADecisionOrANewAttempt()
    {
        var original = Camp();
        var party = original.Restore();
        var firstCopy = original.PrepareTransfer(1, Guid.NewGuid());
        var released = original.Relinquish(firstCopy.Transfer!);
        var second = firstCopy.Activate(firstCopy.Transfer!);
        var returnCopy = second.PrepareTransfer(0, Guid.NewGuid());
        var returned = returnCopy.Activate(returnCopy.Transfer!);
        var book = RunBook.Empty.Record(party, original).Record(party, released);
        Assert.True(Assert.Single(book.Attempts).Transferred);
        Assert.Same(book, book.Record(party, released));
        Assert.Same(book, book.Record(party, original));

        var resumed = book.Record(party, returned);
        var row = Assert.Single(resumed.Attempts);
        Assert.Equal((party.AttemptId, 0, 3, false), (row.Id, row.Decisions, row.HostGeneration, row.Transferred));
        Assert.Same(resumed, resumed.Record(party, released));
        Assert.Equal(book.Records, resumed.Records);
        Assert.Same(book.Achievements, resumed.Achievements);
        Assert.Same(book.Knowledge, resumed.Knowledge);
    }

    [Fact]
    public void WaitingAndFailedArchiveWritesAreIndependentOfTheDurableOwner()
    {
        var destination = Store("recipient");
        var waiting = Camp().PrepareTransfer(1, Guid.NewGuid());
        destination.CreateNetwork(waiting);
        var archive = new RunArchive(destination);
        archive.Retry();
        Assert.NotNull(archive.Error);
        Assert.Empty(destination.ReadChronicle().Attempts);

        destination.Sql("CREATE TRIGGER blocked BEFORE INSERT ON attempt BEGIN SELECT RAISE(ABORT, 'blocked'); END");
        var active = waiting.Activate(waiting.Transfer!);
        destination.WriteNetwork(active);
        archive.Update(active.Restore(), active);
        Assert.NotNull(archive.Error);
        Assert.Equal(active.Digest, destination.ReadNetwork()!.Digest);
        destination.Sql("DROP TRIGGER blocked");
        archive.Retry();
        Assert.Null(archive.Error);
        var row = Assert.Single(destination.ReadChronicle().Attempts);
        Assert.Equal((active.AttemptId, 2, "Ива", false), (row.Id, row.HostGeneration, row.Name, row.Transferred));
        Assert.Equal(active.Digest, destination.ReadNetwork()!.Digest);
    }

    [Fact]
    public void FailedCopyAndCancelledTransferDoNotGiveTheCandidateRights()
    {
        var source = Store("source");
        var target = Store("target");
        var active = Camp();
        source.CreateNetwork(active);
        var waiting = active.PrepareTransfer(1, Guid.NewGuid());
        target.Write(Campaign.Start("Лис", CharacterClassEnum.Warrior, 5));
        var original = target.Checkpoint();
        Assert.Throws<IOException>(() => target.CreateNetwork(waiting));
        Assert.Throws<InvalidDataException>(() => target.WriteNetwork(waiting));
        Assert.Equal(original, target.Checkpoint());
        Assert.Equal(2, _folder.GetFiles().Length);

        var candidate = Store("new");
        candidate.CreateNetwork(waiting);
        var replacement = active.PrepareTransfer(1, Guid.NewGuid());
        Assert.Throws<InvalidDataException>(() => candidate.ReadNetwork()!.Activate(replacement.Transfer!));
        source.WriteNetwork(active.Append(Purchase()));
        Assert.Throws<InvalidDataException>(() => source.ReadNetwork()!.Relinquish(waiting.Transfer!));
        Assert.Throws<InvalidDataException>(() => source.WriteNetwork(active.Relinquish(waiting.Transfer!)));
        Assert.Equal(1, source.ReadNetwork()!.Revision);
        Assert.Equal(HostStatus.Waiting, candidate.ReadNetwork()!.Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TruncatedAndOversizedCopiesAreNeverAcceptedOrReplaced(bool oversized)
    {
        var target = Store("copy");
        var waiting = Camp().Append(Purchase()).PrepareTransfer(1, Guid.NewGuid());
        target.CreateNetwork(waiting);
        if (oversized)
            target.Sql("UPDATE network_commit SET action_id = $1", new string('x', Projection.MaxBytes + 1));
        else
            target.Sql("DELETE FROM decision");
        var damaged = target.Checkpoint();
        Assert.Throws<InvalidDataException>(target.ReadNetwork);
        Assert.Throws<InvalidDataException>(target.ReadForReview);
        Assert.Throws<InvalidDataException>(() => target.WriteNetwork(waiting.Activate(waiting.Transfer!)));
        Assert.Throws<IOException>(() => target.CreateNetwork(waiting));
        Assert.Equal(damaged, target.Checkpoint());
    }

    [Fact]
    public void TheReceiptBindsRequestIdsEvenWhenTheGameStateAndFileChecksumMatch()
    {
        var target = Store("other-request");
        var waiting = Camp().Append(Purchase()).PrepareTransfer(1, Guid.NewGuid());
        target.CreateNetwork(waiting);
        var doc = JsonNode.Parse(NetworkJournalJson.Instance.Encode(waiting))!;
        string Checksum()
        {
            doc["Digest"] = "";
            return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(doc, DecisionCodec.Options)));
        }
        Assert.Equal(waiting.Digest, Checksum());
        Guid other = Guid.NewGuid();
        doc["Commits"]![0]!["RequestId"] = other;
        target.Sql("UPDATE network_commit SET request_id=$1", other.ToString("D"));
        target.Sql("UPDATE network_owner SET digest=$1", Checksum());
        Assert.Contains("передачи", Assert.Throws<InvalidDataException>(target.ReadNetwork).Message);
        Assert.Throws<InvalidDataException>(target.ReadForReview);
    }

    [Fact]
    public void ChangingTheRecipientOrAnyPartOfTheReceiptPreventsReleaseAndActivation()
    {
        var source = NetworkJournal.Start(NetworkJournalJson.Instance, PartyCampaign.Start(
            [new("Лис", CharacterClassEnum.Shadow), new("Ива", CharacterClassEnum.Mage),
                new("Иней", CharacterClassEnum.Warrior)], 12));
        var waiting = source.PrepareTransfer(1, Guid.NewGuid());
        var stamp = waiting.Transfer!;
        foreach (var other in new[]
        {
            stamp with { To = 2 }, stamp with { From = 2 }, stamp with { Id = Guid.NewGuid() },
            stamp with { AttemptId = Guid.NewGuid() }, stamp with { Revision = 42 },
            stamp with { Generation = 1 }, stamp with { Digest = new string('A', 64) }
        })
        {
            Assert.Throws<InvalidDataException>(() => source.Relinquish(other));
            Assert.Throws<InvalidDataException>(() => waiting.Activate(other));
        }
        Assert.Throws<InvalidDataException>(() => source.PrepareTransfer(0, Guid.NewGuid()));
        Assert.Throws<InvalidDataException>(() => source.PrepareTransfer(3, Guid.NewGuid()));
        Assert.Throws<InvalidDataException>(() => source.PrepareTransfer(1, Guid.Empty));
    }

    [Fact]
    public void TwoTransfersAfterAFreeFlaskKeepTheTurnAndTheNextResultIdentical()
    {
        var source = PartyCampaignTests.AtlasStart();
        int afterFlask = source.History.TakeWhile(d => d is not PartyDecision.Act { Action.Kind: ActionKind.Flask }).Count() + 1;
        var journal = From(source, afterFlask);
        var original = journal.Restore();
        var last = journal.Commits[^1];
        int seat = last.Seat;
        Assert.True(original.Battle!.Members[seat].Drank);
        Assert.Equal(seat, original.Battle.ActiveSeat);
        var first = journal.PrepareTransfer(1, Guid.NewGuid());
        var moved = first.Activate(journal.Relinquish(first.Transfer!).Transfer!);
        var second = moved.PrepareTransfer(0, Guid.NewGuid());
        var back = second.Activate(moved.Relinquish(second.Transfer!).Transfer!);
        Assert.Throws<InvalidDataException>(() => back.Activate(first.Transfer!));
        Assert.Equal((0, 3, journal.Revision), (back.HostSeat, back.Generation, back.Revision));
        var file = Store("flask");
        file.CreateNetwork(back);
        var restored = file.ReadNetwork()!;
        Assert.Throws<InvalidDataException>(() => restored.Append(last));
        var copy = restored.Restore();
        Assert.Equal(original.History, copy.History);
        Assert.Equal(original.Leader, copy.Leader);
        Assert.Equal(original.Battle.Time, copy.Battle!.Time);
        Assert.Equal(original.Battle.ActiveSeat, copy.Battle.ActiveSeat);
        Assert.Equal(original.Battle.Members[seat].Flasks, copy.Battle.Members[seat].Flasks);
        Assert.False(copy.Play(seat, new PartyDecision.Act(seat, Command.Flask)));
        var next = Assert.IsType<PartyDecision.Act>(source.History[afterFlask]);
        Assert.True(copy.Play(seat, next));
        Assert.True(original.Play(seat, next));
        Assert.Equal((original.Battle ?? original.LastBattle)!.Events, (copy.Battle ?? copy.LastBattle)!.Events);
        file.WriteNetwork(restored.Append(new(seat, Guid.NewGuid(), "turn", [next])));
        Assert.Equal(original.History, file.ReadNetwork()!.Restore().History);
    }

    [Fact]
    public void TakingTheHostSeatDoesNotBreakAnInitiativeTie()
    {
        var source = PartyCampaign.Start(
            [new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Warrior)], 348);
        PartyCampaignTests.Agree(source, new Decision.Enter(Route.Shelter));
        var battle = source.Battle!;
        Assert.Equal(battle.Members[0].HeroInitiative, battle.Members[1].HeroInitiative);
        Assert.Equal(battle.Members[0].HeroReadiness, battle.Members[1].HeroReadiness);
        var journal = From(source);
        var waiting = journal.PrepareTransfer(1, Guid.NewGuid());
        var copy = waiting.Activate(journal.Relinquish(waiting.Transfer!).Transfer!).Restore();
        Assert.Equal(battle.ActiveSeat, copy.Battle!.ActiveSeat);
        var command = new PartyDecision.Act(battle.ActiveSeat!.Value, Command.Guard);
        Assert.True(source.Play(command));
        Assert.True(copy.Play(command));
        Assert.Equal(battle.Time, copy.Battle.Time);
        Assert.Equal(battle.ActiveSeat, copy.Battle.ActiveSeat);
        Assert.Equal(battle.Events, copy.Battle.Events);
    }

    [Fact]
    public void AFallenHostCanPassToASurvivorButCannotReceiveTheExpedition()
    {
        var game = RevivalTests.Opportunity(Rescue.Spark);
        var first = From(game, take: 0);
        var waiting = first.PrepareTransfer(2, Guid.NewGuid());
        var owner = waiting.Activate(first.Relinquish(waiting.Transfer!).Transfer!);
        var afterDeath = From(game, initial: owner);
        var file = Store("party");
        file.CreateNetwork(afterDeath);
        afterDeath = file.ReadNetwork()!;
        var restored = afterDeath.Restore();
        Assert.False(restored.Alive(2));
        Assert.True(restored.Heroes[2].Alive);
        var copy = afterDeath.PrepareTransfer(0, Guid.NewGuid());
        var next = copy.Activate(afterDeath.Relinquish(copy.Transfer!).Transfer!);
        Assert.Throws<InvalidDataException>(() => next.PrepareTransfer(2, Guid.NewGuid()));
        Assert.Equal(game.Leader, next.Restore().Leader);
    }

    [Fact]
    public void HandoffAfterAPrayerReturnKeepsThePreviousCargoAndExtraction()
    {
        var game = PartyCampaignTests.AtlasStart();
        Assert.True(game.Play(new PartyDecision.Personal(1, new Decision.BuyPrayer(Prayer.Return))));
        PartyCampaignTests.Agree(game, new Decision.Venture(District.Gardens, false));
        PartyCampaignTests.Win(game);
        var trip = new Decision.Venture(District.Gardens, true) { Prayer = Prayer.Return };
        Assert.True(game.Play(new PartyDecision.Propose(0, trip, 1)));
        int number = game.Pending!.Number;
        Assert.True(game.Play(new PartyDecision.Confirm(1, number)));
        Assert.True(game.Play(new PartyDecision.Confirm(0, number)));
        bool waveChecked = false;
        while (game.Battle is { ActiveSeat: int seat } fight)
        {
            int target = fight.Members[seat].Provoker ??
                Enumerable.Range(0, fight.Enemies.Count).MaxBy(i => fight.Enemies[i].Health);
            var command = new PartyDecision.Act(seat, Command.Attack(SkillId.Basic, target));
            Assert.True(game.Play(command));
            if (waveChecked || !fight.Events.Any(e => e.Event.Kind is EventKind.Wave or EventKind.WaveStopped)) continue;
            var before = From(game, game.History.Count - 1);
            var offer = before.PrepareTransfer(1, Guid.NewGuid());
            var resumed = offer.Activate(before.Relinquish(offer.Transfer!).Transfer!).Restore();
            Assert.True(resumed.Play(command));
            var result = (resumed.Battle ?? resumed.LastBattle)!;
            Assert.Equal(fight.Time, result.Time);
            Assert.Equal(fight.Events, result.Events);
            Assert.Equal(fight.Members.Select(m => (m.Life, m.Mana)), result.Members.Select(m => (m.Life, m.Mana)));
            waveChecked = true;
        }
        Assert.True(waveChecked);
        Assert.True(game.LastReturned);
        var source = From(game);
        var waiting = source.PrepareTransfer(1, Guid.NewGuid());
        var file = Store("fork");
        file.CreateNetwork(waiting);
        var recipient = file.ReadNetwork()!.Activate(source.Relinquish(waiting.Transfer!).Transfer!);
        file.WriteNetwork(recipient);
        var copy = file.ReadNetwork()!.Restore();
        Assert.True(copy.LastReturned);
        Assert.Equal(game.Atlas!.TripTurns, copy.Atlas!.TripTurns);
        Assert.Equal(game.Atlas.Alarm, copy.Atlas.Alarm);
        Assert.Equal(0, copy.Heroes[1].Count(Prayer.Return));
        PartyCampaignTests.Agree(game, new Decision.Extract());
        PartyCampaignTests.Agree(copy, new Decision.Extract());
        Assert.Equal(game.Heroes.Select(h => (h.Gold, h.Shards, h.Inventory.Bag.Count)),
            copy.Heroes.Select(h => (h.Gold, h.Shards, h.Inventory.Bag.Count)));
    }

    [Theory]
    [InlineData("UPDATE network_owner SET status='Active'")]
    [InlineData("UPDATE network_owner SET host=1")]
    [InlineData("UPDATE network_owner SET digest=hex(zeroblob(32))")]
    [InlineData("UPDATE network_owner SET transfer=json_set(transfer, '$.Id', 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee')")]
    [InlineData("UPDATE campaign SET seed=123")]
    [InlineData("UPDATE network_commit SET request_id='aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee'")]
    [InlineData("UPDATE network_commit SET action_id='sell:0'")]
    [InlineData("UPDATE network_owner SET format=1")]
    public void CorruptionOfTheOwnerOrHistoryIsRejectedBeforePlaying(string sql)
    {
        var store = Store("broken");
        store.CreateNetwork(Camp().Append(Purchase()).PrepareTransfer(1, Guid.NewGuid()));
        store.Sql(sql);
        var broken = store.Checkpoint();
        using (store.OpenSession())
        {
            Assert.Throws<InvalidDataException>(store.ReadNetwork);
            Assert.Throws<InvalidDataException>(store.ReadForReview);
        }
        Assert.Equal(broken, store.Checkpoint());
    }
}
