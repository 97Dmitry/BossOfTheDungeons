using System.Text;
using System.Text.Json.Nodes;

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
    public void RestartCancelsAnUnansweredOfferAndReplaysAConfirmedOneExactlyOnce()
    {
        var folder = Directory.CreateTempSubdirectory("botd-brace-");
        try
        {
            string path = Path.Combine(folder.FullName, "party.sqlite");
            void Save(PartyCampaign run)
            {
                var store = new SaveStore(path);
                using var session = store.OpenSession();
                store.WriteParty(run);
            }

            var run = PartyReplayTests.Fight(3);
            var before = run.Battle!.Members.Select(m => (m.Mana, m.Barrier, m.HeroActions)).ToArray();
            var offer = Offer(run);
            int number = run.Pending!.Number;
            Save(run);
            var review = new SaveStore(path).ReadForReview()!.Party!;
            Assert.Equal(offer, review.Pending!.Decision);
            Assert.Equal(run.Preview(offer), review.Preview(offer));
            var resumed = new SaveStore(path).ReadParty()!;
            Assert.Null(resumed.Pending);
            Assert.False(resumed.ResolvedCombat);
            Assert.Equal(new PartyDecision.Decline(offer.Seat, number), resumed.History[^1]);
            Assert.Equal(before, resumed.Battle!.Members.Select(m => (m.Mana, m.Barrier, m.HeroActions)));
            Assert.Equal(offer, Offer(resumed));
            Assert.False(resumed.Play(new PartyDecision.Confirm(offer.Partner, number)));
            var consent = new PartyDecision.Confirm(offer.Partner, resumed.Pending!.Number);
            Assert.True(resumed.Play(consent));
            Save(resumed);

            var restored = new SaveStore(path).ReadParty()!;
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
        finally { folder.Delete(true); }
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
        using var buffer = new MemoryStream();
        PartyReplay.Write(buffer, run);
        buffer.Position = 0;
        var restored = PartyReplay.Read(buffer);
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
        var offer = Offer(run);
        Assert.True(run.Play(new PartyDecision.Confirm(offer.Partner, run.Pending!.Number)));
        using var buffer = new MemoryStream();
        PartyReplay.Write(buffer, run);
        var json = JsonNode.Parse(buffer.ToArray())!;
        var action = json["Actions"]!.AsArray()[^2]!.AsObject();
        Assert.Equal("brace", action["party"]!.GetValue<string>());
        void Reject()
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json.ToJsonString()));
            Assert.Throws<InvalidDataException>(() => PartyReplay.Read(stream));
        }

        action["Partner"] = (offer.Partner + 1) % 3;
        Reject();
        action["Partner"] = offer.Seat;
        Reject();
        action.Remove("Partner");
        Reject();
        action["Partner"] = offer.Partner;
        action["Cost"] = 0;
        Reject();
    }
}
