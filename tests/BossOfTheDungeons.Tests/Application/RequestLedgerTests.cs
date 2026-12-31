namespace BossOfTheDungeons.Tests.Application;

public sealed class RequestLedgerTests
{
    [Fact]
    public void TheSameIdBelongsToTwoSeatsAndSurvivesAChangeOfOwner()
    {
        var party = PartyCampaign.Start([new("Лис", CharacterClassEnum.Mage), new("Кот", CharacterClassEnum.Warrior)], 5);
        var journal = NetworkJournal.Start(NetworkJournalJson.Instance, party);
        var request = new GameRequest(journal.AttemptId, 1, 0, Guid.NewGuid(), "skill:Cover", Sequence: 1);
        NetworkCommit Purchase(int seat) => new(seat, request.Id, request.Action,
            [new PartyDecision.Personal(seat, new Decision.BuySkill(SkillId.Cover))]);
        var ledger = new RequestLedger();
        journal = journal.Append(Purchase(0));
        ledger.Observe(journal.Commits);
        var query = request with { Id = Guid.NewGuid(), Action = $"request:{request.Id:N}" };
        Assert.Null(ledger.Lookup(1, request));
        Assert.False(ledger.Lookup(1, query)!.Accepted);
        Assert.Equal(1, ledger.Lookup(0, query)!.AppliedAt);
        Assert.False(ledger.Lookup(0, request with { Preview = true })!.Accepted);
        Assert.False(ledger.Lookup(0, request with { Action = "skill:Bandage" })!.Accepted);

        journal = journal.Append(Purchase(1));
        ledger.Observe(journal.Commits);
        var waiting = journal.PrepareTransfer(1, Guid.NewGuid());
        ledger.Observe(journal.Relinquish(waiting.Transfer!).Commits);
        var restarted = new RequestLedger();
        restarted.Observe(waiting.Activate(waiting.Transfer!).Commits);
        foreach (var index in new[] { ledger, restarted })
        {
            Assert.Equal(1, index.Last(0)!.Revision);
            Assert.Equal(2, index.Last(1)!.Revision);
            Assert.Equal(1, index.Lookup(0, request)!.AppliedAt);
            Assert.Equal(2, index.Lookup(1, request)!.AppliedAt);
        }
    }

    [Fact]
    public void TemporaryVotesExpireInInsertionOrderAndNeverBecomeDurableReceipts()
    {
        var ledger = new RequestLedger();
        var votes = Enumerable.Range(0, 300).Select(index => new GameRequest(Guid.Empty, 1, 0,
            Guid.NewGuid(), $"yes-{Guid.NewGuid():N}", Sequence: index + 1)).ToArray();
        foreach (var vote in votes) ledger.Remember(0, vote);
        Assert.Null(ledger.Last(0));
        Assert.Null(ledger.Lookup(0, votes[43]));
        Assert.True(ledger.Lookup(0, votes[44])!.Accepted);
        Assert.Null(ledger.Lookup(1, votes[44]));
        Assert.False(ledger.Lookup(0, votes[44] with { Action = "skill:Cover" })!.Accepted);
        Assert.Null(ledger.Lookup(0, votes[^1])!.AppliedAt);
        ledger.ForgetLobby();
        Assert.Null(ledger.Lookup(0, votes[^1]));
    }
}
