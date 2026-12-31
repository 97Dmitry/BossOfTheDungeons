using System.Text;
using System.Text.Json;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class CryptJournalTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RetryAfterAnInterruptedSaveRecordsOnlyTheAcceptedChoice(bool accept)
    {
        var run = CryptCheckpoint.Before(5, open: false);
        var store = new MemoryCampaignStore();
        store.Write(run);
        using var session = CampaignSession.Open(store);
        var deal = new Decision.Bargain(accept);
        store.FailJournalWrites = true;
        Assert.Equal(DecisionStatus.Accepted, session.Play(deal).Status);
        Assert.NotNull(session.SaveError);
        Assert.Equal(run.Trade, store.Read()!.Trade);
        store.FailJournalWrites = false;
        Assert.True(session.Flush());
        var saved = store.Read()!;
        Assert.Equal(deal, Assert.Single(saved.History.OfType<Decision.Bargain>()));
        Assert.Equal(run.Hero.Gold + (accept ? run.Trade!.Gold : 0), saved.Hero.Gold);
        Assert.Equal(run.Hero.Shards + (accept ? run.Trade!.Shards : 0), saved.Hero.Shards);
        Assert.Equal(accept, saved.SecretUnlocked);
        var journal = JsonSerializer.Deserialize<Replay>(store.Journal!, Replay.Options)!;
        store.Journal = JsonSerializer.SerializeToUtf8Bytes(journal with { Actions = [.. journal.Actions, deal] }, Replay.Options);
        Assert.Throws<InvalidDataException>(() => store.Read());
    }

    [Fact]
    public void TheReplayCannotInventASecretPassageOrAnExtraReward()
    {
        var store = new MemoryCampaignStore();
        var run = CryptCheckpoint.Before(6, open: false, bargain: false);
        store.Write(run);
        var journal = JsonSerializer.Deserialize<Replay>(store.Journal!, Replay.Options)!;
        store.Journal = JsonSerializer.SerializeToUtf8Bytes(journal with
        {
            Actions = [.. journal.Actions, new Decision.Enter(Route.Secret)]
        }, Replay.Options);
        Assert.Throws<InvalidDataException>(() => store.Read());
        run = CryptCheckpoint.Before(6, open: true, bargain: false);
        CryptCheckpoint.Prepare(run);
        CryptCheckpoint.Fight(run, Route.Secret);
        Assert.Equal(7, run.Depth);
        store.Write(run);
        var loaded = store.Read()!;
        Assert.Contains(EnemyKind.Tollkeeper, loaded.Encountered);
        Assert.Equivalent(run.Hero.Inventory.Bag, loaded.Hero.Inventory.Bag, strict: true);
        Assert.Equal(run.Hero.Gold, loaded.Hero.Gold);
        Assert.Equal(run.Hero.Shards, loaded.Hero.Shards);
        Assert.False(loaded.Play(new Decision.Enter(Route.Secret)));
        var battle = new BattleReview(loaded, loaded.Encounters[^1]);
        Assert.True(battle.Turns[^1].Result.Next.Won);
    }

    [Theory]
    [InlineData("""{"action":"bargain"}""")]
    [InlineData("""{"action":"bargain","Accept":true,"Gold":400}""")]
    [InlineData("""{"action":"bargain","Accept":true,"Accept":false}""")]
    [InlineData("""{"action":"bargain","Accept":"true"}""")]
    public void TheJournalOnlyAcceptsTheBooleanChoice(string command) =>
        Assert.Throws<InvalidDataException>(() => DecisionCodec.Decode(Encoding.UTF8.GetBytes($"[{command}]")));
}
