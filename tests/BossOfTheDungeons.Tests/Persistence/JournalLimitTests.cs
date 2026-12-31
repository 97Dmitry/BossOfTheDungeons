using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class JournalLimitTests
{
    // This number is part of the existing file contract. Fill the journal with legal,
    // reversible decisions without spending money or editing the serialized history.
    private static void Leave(Campaign run, int remaining)
    {
        var swap = new Decision.SwitchSkills();
        while (run.History.Count < 16_384 - remaining) Assert.True(run.Play(swap));
        Assert.Equal(16_384 - remaining, run.History.Count);
    }

    [Fact]
    public void TheTravellerCannotSpendTheLastEntryReservedForTheFifthFloor()
    {
        var run = CryptCheckpoint.Before(5, open: false);
        Leave(run, 85);
        var before = (run.Hero.Gold, run.Hero.Shards, run.Trade);
        using var session = CampaignSession.InMemory(run);
        foreach (bool accept in new[] { true, false })
        {
            Assert.Equal(new DecisionResult(DecisionStatus.InsufficientSpace, 86), session.Play(new Decision.Bargain(accept)));
            Assert.Equal(before, (run.Hero.Gold, run.Hero.Shards, run.Trade));
            Assert.Null(run.TradeResult);
        }
        Assert.Equal(DecisionStatus.Accepted, session.Play(new Decision.Enter(Route.Treasury)).Status);
        Assert.Equal(84, run.DecisionsLeft);
        Assert.False(run.TradeResult!.Accepted);
        Assert.False(run.SecretUnlocked);
    }

    [Fact]
    public void FirstUnwritableActionIsRefusedBeforeAnyStateChange()
    {
        var run = AtlasCheckpoint.Open();
        Leave(run, 0);
        var active = run.Hero.ActiveSet;
        Assert.False(run.Play(new Decision.SwitchSkills()));
        Assert.Same(active, run.Hero.ActiveSet);
        Assert.False(run.Play(new Decision.Venture(District.Foundry, true)));
        Assert.Null(run.Battle);
        Assert.Empty(run.Atlas!.Visits);
        Assert.Equal(16_384, run.History.Count);

        using var stream = new MemoryStream();
        Replay.Write(stream, run);
        stream.Position = 0;
        Assert.Equal(run.History, Replay.Read(stream).History);
    }

    [Theory]
    [InlineData(false, 84, false)]
    [InlineData(false, 85, true)]
    [InlineData(true, 85, false)]
    [InlineData(true, 86, true)]
    public void StartingAFightRequiresEnoughSpaceToFinishIt(bool city, int left, bool allowed)
    {
        var run = city ? AtlasCheckpoint.Open() : EchoCheckpoint.Before(9);
        Leave(run, left);
        var terminal = new ScriptedTerminal("0") { Width = 42, Height = 16 };
        int saves = 0;
        var session = new Session(run, new Menu(terminal), () => saves++);
        Decision entry = city ? new Decision.Venture(District.Foundry, false) : new Decision.Enter(Route.Shelter);
        Assert.Equal(allowed, session.Play(entry));
        Assert.Equal(allowed ? 1 : 0, saves);
        Assert.Equal(allowed ? CampaignState.Fighting : CampaignState.Camp, run.State);
        if (allowed) return;

        Assert.Contains("журнал", Assert.Single(terminal.Frames));
        Assert.Equal(16_384 - left, run.History.Count);
        // Replay applies accepted decisions without the UI admission check.
        Assert.True(run.Play(entry));
        using var stream = new MemoryStream();
        Replay.Write(stream, run);
        stream.Position = 0;
        Assert.Equal(CampaignState.Fighting, Replay.Read(stream).State);
    }

    [Fact]
    public void LastDecisionOnTheRoadIsReservedForBankingCargo()
    {
        var run = AtlasCheckpoint.Open();
        Assert.True(run.Play(new Decision.Venture(District.Foundry, false)));
        AtlasCheckpoint.Finish(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        Leave(run, 1);
        var gold = run.Hero.Gold;
        var prize = run.Atlas!.Cargo;
        var terminal = new ScriptedTerminal("0");
        int saves = 0;
        var session = new Session(run, new Menu(terminal), () => saves++);
        Assert.False(session.Play(new Decision.SwitchSkills()));
        Assert.Contains("добыч", Assert.Single(terminal.Frames));
        Assert.True(session.Play(new Decision.Extract()));
        Assert.Equal(gold + prize.Gold, run.Hero.Gold);
        Assert.Equal(1, saves);
        Assert.Equal(16_384, run.History.Count);
        Assert.Equal(CampaignState.Camp, run.State);
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(120)]
    public void LastCheckpointCanBeReviewedWithoutChangingTheFile(int width)
    {
        var directory = Directory.CreateTempSubdirectory("botd-long-");
        try
        {
            var store = new SaveStore(Path.Combine(directory.FullName, "unrelated.sqlite"));
            var run = AtlasCheckpoint.Open();
            Leave(run, 1);
            store.Write(run);
            var last = new ScriptedTerminal("1", "f", "", "q") { Width = width, Height = 16 };
            Assert.Equal(0, new Game(new Menu(last), store, null).Run());
            Assert.Contains("Осталось решений: 1", last.Frames[0]);
            Assert.Equal(16_384, store.Read()!.History.Count);
            var bytes = store.Checkpoint();

            var review = new ScriptedTerminal("1", "0", "2", "0", "q") { Width = width, Height = 16 };
            Assert.Equal(0, new Game(new Menu(review), store, null).Run());
            Assert.Contains("Журнал заполнен", review.Frames[0]);
            Assert.Contains("Разбор боёв", review.Frames[1]);
            Assert.Contains("Заменить поход", review.Frames[3]);
            Assert.Equal(bytes, store.Checkpoint());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(85)]
    [InlineData(86)]
    public void TrialContinuationAlsoReservesAnExit(int remaining)
    {
        var run = AtlasCheckpoint.AfterThreeCrowns();
        Assert.True(run.Play(new Decision.Trial(District.Foundry)));
        AtlasCheckpoint.Finish(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        Leave(run, remaining);
        var terminal = new ScriptedTerminal("0", "0");
        int saves = 0;
        var session = new Session(run, new Menu(terminal), () => saves++);
        Assert.Equal(remaining >= 86, session.Play(new Decision.Trial(District.Gardens)));
        if (remaining < 86)
        {
            Assert.Equal(remaining, run.DecisionsLeft);
            Assert.Equal(0, saves);
            Assert.Contains("Заберите добычу", Assert.Single(terminal.Frames));
            int gold = run.Hero.Gold;
            Assert.True(session.Play(new Decision.Extract()));
            Assert.Equal(gold + 60, run.Hero.Gold);
        }
        Assert.Equal(1, saves);
    }
}
