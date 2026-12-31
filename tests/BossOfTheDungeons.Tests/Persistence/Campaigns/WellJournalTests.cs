using System.Text;
using System.Text.Json;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class WellJournalTests
{
    private static Campaign AtWell()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Warrior, 37);
        while (run.Cleared < 2)
        {
            Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
            while (run.Battle is { } battle)
                Assert.True(run.Play(new Decision.Act(Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical))));
        }
        Assert.Equal(new CampCache(6, 2), run.Cache);
        return run;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RetryingTheCheckpointPreservesOneDecisionAndAtMostOnePayment(bool open)
    {
        var store = new MemoryCampaignStore();
        var original = AtWell();
        store.Write(original);
        var decision = new Decision.Cache(open);
        var expected = (original.Hero.Gold - (open ? 6 : 0), original.Hero.Shards + (open ? 2 : 0));
        using (var session = CampaignSession.Open(store))
        {
            store.FailJournalWrites = true;
            Assert.Equal(DecisionStatus.Accepted, session.Play(decision).Status);
            Assert.NotNull(session.SaveError);
            Assert.False(session.Flush());
            Assert.Equal(original.Cache, store.Read()!.Cache);
            Assert.Empty(store.ReadChronicle().Attempts);
            var active = session.Current!;
            Assert.Equal(expected, (active.Hero.Gold, active.Hero.Shards));
            Assert.Equal(DecisionStatus.Unavailable, session.Play(decision).Status);

            store.FailJournalWrites = false;
            Assert.True(session.Flush());
            Assert.Null(session.SaveError);
            Assert.True(session.Flush());
            Assert.Equal(4, store.CheckpointAttempts);
            Assert.Equal(original.History.Count + 1, Assert.Single(store.ReadChronicle().Attempts).Decisions);
        }

        using var reloaded = CampaignSession.Open(store);
        var saved = reloaded.Current!;
        Assert.Equal(expected, (saved.Hero.Gold, saved.Hero.Shards));
        Assert.Equal(decision, Assert.Single(saved.History.OfType<Decision.Cache>()));
        Assert.Equal(open, saved.CacheResult!.Opened);
        Assert.Null(saved.Cache);
        Assert.Equal(DecisionStatus.Unavailable, reloaded.Play(new Decision.Cache(!open)).Status);
        Assert.Equal(4, store.CheckpointAttempts);
    }

    [Theory]
    [InlineData(true, 85)]
    [InlineData(false, 85)]
    [InlineData(true, 86)]
    [InlineData(false, 86)]
    public void ResolvingTheWellMustLeaveEnoughEntriesToEnterAndFinishTheNextFight(bool open, int left)
    {
        var run = AtWell();
        // Reversible equipment changes fill the journal without altering gold or the cache.
        var inventory = run.Hero.Inventory;
        while (run.DecisionsLeft > left)
            Assert.True(run.Play(inventory.Equipped.ContainsKey(Slot.Weapon1)
                ? new Decision.Unequip(Slot.Weapon1)
                : new Decision.Equip(inventory.Bag.Count - 1, Slot.Weapon1)));

        var before = (run.Hero.Gold, run.Hero.Shards, run.Cache);
        using var session = CampaignSession.InMemory(run);
        var result = session.Play(new Decision.Cache(open));
        if (left == 85)
        {
            Assert.Equal(new DecisionResult(DecisionStatus.InsufficientSpace, 86), result);
            Assert.Equal(before, (run.Hero.Gold, run.Hero.Shards, run.Cache));
            Assert.Null(run.CacheResult);
        }
        else
        {
            Assert.Equal(DecisionStatus.Accepted, result.Status);
            Assert.Equal(open, run.CacheResult!.Opened);
            Assert.Null(run.Cache);
        }
        Assert.Equal(85, run.DecisionsLeft);
        Assert.Equal(DecisionStatus.Accepted, session.Play(new Decision.Enter(Route.Shelter)).Status);
        Assert.Equal(84, run.DecisionsLeft);
        Assert.Equal(open && left == 86, run.CacheResult!.Opened);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RestoringAJournalRejectsAPaymentAfterEitherOutcome(bool first)
    {
        var run = AtWell();
        Assert.True(run.Play(new Decision.Cache(first)));
        Assert.True(run.Hero.Gold >= 6);
        var store = new MemoryCampaignStore();
        store.Write(run);
        Assert.Equal(run.CacheResult, store.Read()!.CacheResult);

        var journal = JsonSerializer.Deserialize<Replay>(store.Journal!, Replay.Options)!;
        var duplicate = journal with { Actions = [.. journal.Actions, new Decision.Cache(true)] };
        store.Journal = JsonSerializer.SerializeToUtf8Bytes(duplicate, Replay.Options);
        Assert.Throws<InvalidDataException>(() => store.Read());
        Assert.Throws<InvalidDataException>(() => store.ReadForReview());
    }

    [Theory]
    [InlineData("""{"action":"cache"}""")]
    [InlineData("""{"action":"cache","Open":"true"}""")]
    [InlineData("""{"action":"cache","Open":null}""")]
    [InlineData("""{"action":"cache","Open":true,"Open":false}""")]
    [InlineData("""{"action":"cache","Open":true,"Price":0}""")]
    [InlineData("""{"action":"cache","Open":true,"Shards":99}""")]
    public void TheJournalRequiresAnExplicitBooleanAndRejectsClientSuppliedTerms(string order)
    {
        Assert.Throws<InvalidDataException>(() => DecisionCodec.Decode(Encoding.UTF8.GetBytes($"[{order}]")));
    }
}
