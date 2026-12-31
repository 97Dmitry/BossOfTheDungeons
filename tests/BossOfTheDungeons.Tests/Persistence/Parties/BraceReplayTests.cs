using System.Text.Json;
using BossOfTheDungeons.Contracts.Replays;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class BraceReplayTests
{
    private static PartyDecision.Brace Offer(PartyCampaign run)
    {
        int seat = run.Battle!.ActiveSeat!.Value;
        var offer = new PartyDecision.Brace(seat, (seat + 1) % run.Heroes.Count);
        Assert.True(run.Play(offer));
        return offer;
    }

    [Fact]
    public void JointDefenceIsSavedOnceAndOnlyAfterThePartnerConfirms()
    {
        using var file = new SaveFile();
        var run = PartyReplayTests.Fight(3);
        file.Store.CreateNetwork(PartyHistory.Journal(run));
        var before = run.Battle!.Members.Select(m => (m.Mana, m.Barrier, m.HeroActions)).ToArray();
        var offer = Offer(run);
        int number = run.Pending!.Number;
        Assert.Throws<InvalidDataException>(() => PartyHistory.Journal(run));
        var review = file.Store.ReadForReview()!.Party!;
        Assert.Null(review.Pending);
        Assert.Equal(run.Preview(offer), review.Preview(offer));
        var resumed = file.Store.ReadNetwork()!.Restore();
        Assert.Null(resumed.Pending);
        Assert.Equal(review.History, resumed.History);
        Assert.False(resumed.Play(new PartyDecision.Confirm(offer.Partner, number)));
        Assert.Equal(before, resumed.Battle!.Members.Select(m => (m.Mana, m.Barrier, m.HeroActions)));
        Assert.Equal(offer, Offer(resumed));
        var consent = new PartyDecision.Confirm(offer.Partner, resumed.Pending!.Number);
        Assert.True(resumed.Play(consent));
        file.Store.WriteNetwork(PartyHistory.Journal(resumed));

        var saved = file.Store.ReadNetwork()!;
        Assert.Equal([offer, consent], saved.Commits[^1].Decisions.AsEnumerable());
        var restored = saved.Restore();
        Assert.Null(restored.Pending);
        Assert.True(restored.ResolvedCombat);
        Assert.False(restored.Play(consent));
        Assert.Equal(resumed.History, restored.History);
        var left = resumed.Battle;
        var right = restored.Battle!;
        Assert.Equal((left.Time, left.ActiveSeat), (right.Time, right.ActiveSeat));
        Assert.Equal(left.Events, right.Events);
        Assert.Single(right.Events, e => e.Event.Kind == EventKind.Braced);
        Assert.Equal(left.Members.Select(m => (m.Mana, m.Barrier, m.HeroActions, m.HeroReadiness)),
            right.Members.Select(m => (m.Mana, m.Barrier, m.HeroActions, m.HeroReadiness)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void RestoringAfterConsentPreservesTheWholeFightAndPersonalRewards(int size)
    {
        var run = PartyReplayTests.Fight(size);
        var offer = Offer(run);
        Assert.True(run.Play(new PartyDecision.Confirm(offer.Partner, run.Pending!.Number)));
        var restored = PartyHistory.Reload(run);
        var left = run.Battle!;
        var right = restored.Battle!;
        Assert.Equal(left.Events, right.Events);
        while (run.Battle != null)
        {
            int seat = left.ActiveSeat!.Value;
            Assert.Equal(seat, right.ActiveSeat);
            int target = left.Members[seat].Provoker ??
                Enumerable.Range(0, left.Enemies.Count).First(i => left.Enemies[i].Alive);
            var action = Command.Attack(SkillId.DoubleStrike, target);
            if (left.Blocked(new(seat, action)) != null) action = Command.Attack(SkillId.Basic, target);
            var decision = new PartyDecision.Act(seat, action);
            Assert.True(run.Play(decision));
            Assert.True(restored.Play(decision));
            Assert.Equal(run.State, restored.State);
            Assert.Equal((left.Time, left.Round, left.ActiveSeat), (right.Time, right.Round, right.ActiveSeat));
            Assert.Equal(left.Events, right.Events);
            Assert.Equal(left.Members.Select(m => (m.Life, m.Mana, m.Barrier, m.HeroActions, m.HeroReadiness)),
                right.Members.Select(m => (m.Life, m.Mana, m.Barrier, m.HeroActions, m.HeroReadiness)));
        }
        Assert.Equal(1, run.Cleared);
        Assert.Equal(run.Cleared, restored.Cleared);
        Assert.Equal(run.History, restored.History);
        Assert.Equal(run.Heroes.Select(h => (h.Health, h.Gold, h.Shards, h.Experience)),
            restored.Heroes.Select(h => (h.Health, h.Gold, h.Shards, h.Experience)));
        for (int i = 0; i < size; i++)
        {
            var expected = run.LastRewards[i]!;
            var actual = restored.LastRewards[i]!;
            Assert.Equal(expected.Drops.Select(d => (d.Name, d.Rarity)), actual.Drops.Select(d => (d.Name, d.Rarity)));
            Assert.Equal(expected.Drops.SelectMany(d => d.Affixes), actual.Drops.SelectMany(d => d.Affixes));
            Assert.Equal(expected.Trophies.AsEnumerable(), actual.Trophies);
            Assert.Equal(expected.Essences.AsEnumerable(), actual.Essences);
        }
    }

    [Fact]
    public void AConfirmationCannotBeMovedToAnotherPartnerOrOverrideTheCost()
    {
        var run = PartyReplayTests.Fight(3);
        var journal = PartyHistory.Journal(run);
        var offer = Offer(run);
        var reply = new PartyDecision.Confirm(offer.Partner, run.Pending!.Number);
        Assert.True(run.Play(reply));
        var action = JsonSerializer.SerializeToNode<PartyDecision>(offer, DecisionCodec.Options)!.AsObject();
        Assert.Equal("brace", action["party"]!.GetValue<string>());
        void RejectPartner(int partner)
        {
            var batch = new NetworkCommit(reply.Seat, Guid.NewGuid(), $"yes-{Guid.NewGuid():N}",
                [offer with { Partner = partner }, reply]);
            Assert.Throws<InvalidDataException>(() => journal.Append(batch));
        }

        RejectPartner((offer.Partner + 1) % 3);
        RejectPartner(offer.Seat);
        action.Remove("Partner");
        Assert.Throws<JsonException>(() => action.Deserialize<PartyDecision>(DecisionCodec.Options));
        action["Partner"] = offer.Partner;
        action["Cost"] = 0;
        Assert.Throws<JsonException>(() => action.Deserialize<PartyDecision>(DecisionCodec.Options));
    }
}
