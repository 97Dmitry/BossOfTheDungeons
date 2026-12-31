using System.Text;
using System.Text.Json.Nodes;
using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class PartyReplayTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("botd-party-");
    private SaveStore Store => new(Path.Combine(_folder.FullName, "party.sqlite"));
    public void Dispose() => _folder.Delete(true);

    private static PartyCampaign Camp(int size) => PartyCampaign.Start(
        Enumerable.Range(0, size).Select(i => new PartyMember("Лис", CharacterClassEnum.Shadow)).ToArray(), 37);

    internal static PartyCampaign Fight(int size)
    {
        var run = Camp(size);
        Assert.True(run.Play(0, new PartyDecision.Personal(0, new Decision.BuySkill(SkillId.Cover))));
        Assert.True(run.Play(0, new PartyDecision.Personal(0, new Decision.SetSkill(1, SkillId.Cover))));
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Treasury))));
        int proposal = run.Pending!.Number;
        for (int i = 0; i < size; i++) Assert.True(run.Play(i, new PartyDecision.Confirm(i, proposal)));
        return run;
    }

    private static byte[] Save(PartyCampaign run)
    {
        using var buffer = new MemoryStream();
        PartyReplay.Write(buffer, run);
        return buffer.ToArray();
    }

    private static PartyCampaign Reload(PartyCampaign run) => PartyReplay.Read(new MemoryStream(Save(run)));

    [Fact]
    public void AllFourNamesSurviveReloadBeforeTheBellAndContinueIntoTheAtlas()
    {
        var source = PartyCampaignTests.AtlasStart();
        var run = PartyCampaign.Start(source.Roster, source.Seed, source.AttemptId);
        var expected = new GateNames(StoryChoice.Give, StoryChoice.Keep, StoryChoice.Pass, StoryChoice.Give);
        var store = Store;
        using var session = store.OpenSession();
        bool checkedCrown = false;
        foreach (var original in source.History)
        {
            if (original is PartyDecision.Propose { Action: Decision.Enter })
            {
                var scene = run.Story[^1];
                if (scene.Options.Length > 0)
                    PartyCampaignTests.Agree(run, new Decision.Testimony(scene.Chapter, expected.Answer(scene.Chapter)));
                if (run.Depth == Dungeon.CampaignDepth)
                {
                    store.WriteParty(run);
                    run = store.ReadParty()!;
                    Assert.Equal(expected, run.Names);
                    Assert.All(run.Story, page => Assert.Null(page.Ending));
                }
            }
            // Inserting ballots changes proposal numbers without changing combat.
            PartyDecision decision = original is PartyDecision.Confirm reply
                ? reply with { Proposal = run.Pending!.Number } : original;
            Assert.True(run.Play(decision.Seat, decision));
            if (run.State != CampaignState.Crowned || checkedCrown) continue;
            checkedCrown = true;
            var endings = run.Story;
            Assert.Equal(4, endings.Length);
            Assert.All(endings, page => Assert.NotNull(page.Ending));
            var board = new PartyBoard();
            for (int seat = 0; seat < run.Heroes.Count; seat++)
            {
                var lines = board.Describe(run, seat);
                Assert.All(endings, page => Assert.Contains(page.Ending!, lines));
            }
            var attempt = Assert.Single(RunBook.Empty.Record(run).Attempts);
            Assert.True(attempt.Valid);
            Assert.Equal(expected, attempt.Names);
            Assert.Equal(endings.Select(p => p.Dialogue), attempt.Story.Select(p => p.Dialogue));
        }
        Assert.True(checkedCrown);
        Assert.NotNull(run.Atlas);
        Assert.Equal(source.ElapsedTicks, run.ElapsedTicks);
        Assert.Equal(source.Heroes.Select(h => (h.Gold, h.Shards, h.Health)), run.Heroes.Select(h => (h.Gold, h.Shards, h.Health)));
        var restored = Reload(run);
        Assert.Equal(expected, restored.Names);
        Assert.Equal(run.Story.Select(p => p.Ending), restored.Story.Select(p => p.Ending));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheWellSurvivesInterruptedVotingAndCanBeSettledOnlyOnce(bool open)
    {
        var run = PartyCampaignTests.AtCache();
        var offer = run.Cache;
        var balances = run.Heroes.Select(h => (h.Gold, h.Shards)).ToArray();
        var choice = new Decision.Cache(open);
        Assert.True(run.Play(new PartyDecision.Propose(0, choice)));
        int proposal = run.Pending!.Number;
        Assert.True(run.Play(new PartyDecision.Confirm(1, proposal)));
        var store = Store;
        using var session = store.OpenSession();
        store.WriteParty(run);
        var resumed = store.ReadParty()!;
        Assert.Null(resumed.Pending);
        Assert.False(resumed.Play(new PartyDecision.Confirm(0, proposal)));
        Assert.Equal(offer, resumed.Cache);
        Assert.Equal(balances, resumed.Heroes.Select(h => (h.Gold, h.Shards)));

        PartyCampaignTests.Agree(resumed, choice);
        store.WriteParty(resumed);
        var copy = Reload(store.ReadParty()!);
        Assert.Equal(resumed.History, copy.History);
        Assert.Null(copy.Cache);
        Assert.Equal(open, copy.CacheResult!.Opened);
        Assert.Equal(balances.Select(b => open ? (b.Gold - 6, b.Shards + 2) : b),
            copy.Heroes.Select(h => (h.Gold, h.Shards)));
        Assert.False(copy.Play(new PartyDecision.Propose(0, new Decision.Cache(true))));
        PartyCampaignTests.Agree(copy, new Decision.Enter(Route.Shelter));
        PartyCampaignTests.Win(copy);
        Assert.Equal(4, copy.DisplayDepth);
        Assert.Equal([Route.Boss], Dungeon.Routes(copy.DisplayDepth));
        Assert.Equal(copy.CacheResult, Reload(copy).CacheResult);
    }

    [Fact]
    public void TheFinalVoteGrantsThePartyOneClueAndSurvivesARestartInTheCrypt()
    {
        var run = PartyCampaignTests.AtTrade();
        var store = Store;
        using var session = store.OpenSession();
        var deal = run.Trade!;
        var before = run.Heroes.Select(h => (h.Gold, h.Shards)).ToArray();
        var decision = new Decision.Bargain(true);
        Assert.True(run.Play(new PartyDecision.Propose(0, decision)));
        int n = run.Pending!.Number;
        Assert.True(run.Play(new PartyDecision.Confirm(0, n)));
        store.WriteParty(run);
        var resumed = store.ReadParty()!;
        Assert.Null(resumed.Pending);
        Assert.False(resumed.SecretUnlocked);
        Assert.False(resumed.Play(new PartyDecision.Confirm(1, n)));
        Assert.Equal(deal, resumed.Trade);
        Assert.Equal(before, resumed.Heroes.Select(h => (h.Gold, h.Shards)));
        PartyCampaignTests.Agree(resumed, decision);
        store.WriteParty(resumed);
        var copy = store.ReadParty()!;
        Assert.True(copy.SecretUnlocked);
        Assert.False(copy.Play(new PartyDecision.Propose(0, decision)));
        Assert.Equal(before.Select(b => (b.Gold + deal.Gold, b.Shards + deal.Shards)),
            copy.Heroes.Select(h => (h.Gold, h.Shards)));
        PartyCampaignTests.Agree(copy, new Decision.Enter(Route.Shelter));
        PartyCampaignTests.Win(copy);
        PartyCampaignTests.Agree(copy, new Decision.Enter(Route.Secret));
        store.WriteParty(copy);
        var crypt = store.ReadParty()!;
        Assert.Equal(copy.History, crypt.History);
        Assert.Equal(copy.TradeResult, crypt.TradeResult);
        Assert.Equal(EnemyKind.Tollkeeper, Assert.Single(crypt.Battle!.Enemies).Kind);
        Assert.Equal(copy.Battle!.Enemies[0].Health, crypt.Battle.Enemies[0].Health);

        // A replay cannot smuggle an unopened door by changing an earlier payment.
        var json = JsonNode.Parse(Save(copy))!.AsObject();
        var actions = json["Actions"]!.AsArray();
        foreach (var action in actions)
            if (action!["Action"]?["action"]?.GetValue<string>() == "bargain")
                action["Action"]!["Accept"] = false;
        using var forged = new MemoryStream(Encoding.UTF8.GetBytes(json.ToJsonString()));
        Assert.Throws<InvalidDataException>(() => PartyReplay.Read(forged));
    }

    private static void Compare(PartyCampaign expected, PartyCampaign restored)
    {
        Assert.Equal(expected.AttemptId, restored.AttemptId);
        Assert.Equal(expected.Roster, restored.Roster);
        Assert.Equal(expected.History, restored.History);
        Assert.Equal(expected.Leader, restored.Leader);
        Assert.Equal(Save(expected), Save(restored));
        var left = expected.Battle!;
        var right = restored.Battle!;
        Assert.Equal((left.Time, left.ActiveSeat, left.Round), (right.Time, right.ActiveSeat, right.Round));
        Assert.Equal(left.Events, right.Events);
        for (int i = 0; i < left.Members.Count; i++)
        {
            var a = left.Members[i];
            var b = right.Members[i];
            Assert.Equal((a.Life, a.Barrier, a.Mana, a.Flasks, a.HeroReadiness, a.InterruptSpent, a.SinceLastAction.Length),
                (b.Life, b.Barrier, b.Mana, b.Flasks, b.HeroReadiness, b.InterruptSpent, b.SinceLastAction.Length));
            Assert.Equal(a.Wounds.Active, b.Wounds.Active);
            Assert.Same(right.Room, b.Room);
        }
        for (int i = 0; i < left.Enemies.Count; i++)
        {
            var a = left.Enemies[i];
            var b = right.Enemies[i];
            Assert.Equal((a.Kind, a.Health, a.Readiness, a.TurnsTaken, a.Marked), (b.Kind, b.Health, b.Readiness, b.TurnsTaken, b.Marked));
            Assert.Equal(a.Effects.Active, b.Effects.Active);
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EveryPauseRestoresTheSameQueueAndPersonalState(int size)
    {
        var run = Fight(size);
        Assert.NotNull(run.Battle);
        int pauses = 0;
        while (run.Battle is { } battle)
        {
            var copy = Reload(run);
            Compare(run, copy);
            int i = battle.ActiveSeat!.Value;
            int target = battle.Members[i].Provoker ?? Enumerable.Range(0, battle.Enemies.Count).First(j => battle.Enemies[j].Alive);
            var order = new PartyCommand(i, Command.Attack(SkillId.DoubleStrike, target));
            if (battle.Blocked(order) != null) order = new(i, Command.Attack(SkillId.Basic, target));
            var forecast = battle.Preview(order)!;
            Assert.Equal(forecast.Events, copy.Battle!.Preview(order)!.Events);
            Assert.True(run.Play(i, new PartyDecision.Act(i, order.Action)));
            Assert.True(copy.Play(i, new PartyDecision.Act(i, order.Action)));
            Assert.Equal(run.State, copy.State);
            if (run.Battle != null) Compare(run, copy);
            pauses++;
        }
        Assert.True(pauses >= size);
        Assert.Equal(1, run.Cleared);
        Assert.Equal(run.LastRewards.Select(r => r?.Gold), Reload(run).LastRewards.Select(r => r?.Gold));
    }

    [Fact]
    public void ReloadInvalidatesPartialConsentWithoutModifyingTheFile()
    {
        var run = Camp(3);
        Assert.True(run.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
        Assert.True(run.Play(1, new PartyDecision.Confirm(1, 1)));
        var store = Store;
        using var session = store.OpenSession();
        store.WriteParty(run);
        var before = Save(store.ReadForReview()!.Party!);
        var inspected = store.ReadForReview()!;
        Assert.Null(inspected.Solo);
        Assert.Equal(run.History, inspected.Party!.History);
        Assert.Equal([1], inspected.Party.Pending!.Confirmed);
        var copy = store.ReadParty()!;
        Assert.Null(copy.Pending);
        Assert.False(copy.Play(0, new PartyDecision.Confirm(0, 1)));
        Assert.Null(copy.Battle);
        Assert.Equal(before, Save(store.ReadForReview()!.Party!));
        Assert.Equal(copy.History, Reload(copy).History);
        store.WriteParty(copy);
        var resumed = store.ReadForReview()!.Party!;
        Assert.Null(resumed.Pending);
        Assert.Equal(copy.History, resumed.History);
        Assert.True(copy.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Treasury))));
        Assert.True(copy.Pending!.Number > 1);
        Assert.Equal(3, copy.Pending.Waiting.Count());
    }

    [Theory]
    [InlineData("version", "Версия")]
    [InlineData("revision", "Редакция")]
    [InlineData("roster", "отряд")]
    [InlineData("class", "класс")]
    [InlineData("identity", "идентификатор")]
    public void BadHeaderIsDiagnosedBeforeObsoleteDecisions(string error, string expected)
    {
        var json = JsonNode.Parse(Save(Camp(2)))!.AsObject();
        switch (error)
        {
            case "version": json["Version"] = Replay.CurrentVersion - 1; break;
            case "revision": json["Revision"] = -1; break;
            case "roster": json["Roster"]!.AsArray().RemoveAt(1); break;
            case "class": json["Roster"]![0]!["Class"] = "Shadow, Shadow"; break;
            case "identity": json.Remove("AttemptId"); break;
        }
        json["Actions"] = JsonNode.Parse("""[{"party":"obsolete"}]""");
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json.ToJsonString()));
        Assert.Contains(expected, Assert.Throws<InvalidDataException>(() => PartyReplay.Read(stream)).Message);
    }

    [Fact]
    public void ASeatIsRequiredAndCannotActForSomeoneElse()
    {
        var run = Fight(3);
        int seat = run.Battle!.ActiveSeat!.Value;
        Assert.True(run.Play(seat, new PartyDecision.Act(seat, Command.Guard)));
        var json = JsonNode.Parse(Save(run))!.AsObject();
        var last = json["Actions"]!.AsArray()[^1]!.AsObject();
        void Reject() => PartyReplay.Read(new MemoryStream(Encoding.UTF8.GetBytes(json.ToJsonString())));
        last["Seat"] = (seat + 1) % 3;
        Assert.Contains($"№{run.History.Count}", Assert.Throws<InvalidDataException>(Reject).Message);
        last.Remove("Seat");
        Assert.Throws<InvalidDataException>(Reject);
        Assert.Throws<InvalidDataException>(() => Replay.Read(new MemoryStream(Save(run))));
        Store.Write(Campaign.Start("Лис", CharacterClassEnum.Shadow, 37));
        Assert.Throws<InvalidDataException>(Store.ReadParty);
    }
}
