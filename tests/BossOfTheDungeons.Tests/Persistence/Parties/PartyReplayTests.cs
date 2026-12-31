using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class PartyReplayTests : IDisposable
{
    private readonly SaveFile _file = new();
    private SaveStore Store => _file.Store;
    public void Dispose() => _file.Dispose();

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

    private PartyCampaign Reload(PartyCampaign run)
    {
        Store.WriteNetwork(PartyHistory.Journal(run));
        return Store.ReadNetwork()!.Restore();
    }

    [Fact]
    public void AllFourNamesSurviveReloadBeforeTheBellAndContinueIntoTheAtlas()
    {
        var source = PartyCampaignTests.AtlasStart();
        var run = PartyCampaign.Start(source.Roster, source.Seed, source.AttemptId);
        var expected = new GateNames(StoryChoice.Give, StoryChoice.Keep, StoryChoice.Pass, StoryChoice.Give);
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
                    run = Reload(run);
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
                Assert.Contains(board.Sections(run, seat), c => c.Id == "section-names");
                var links = board.Sections(run, seat, section: RoomStory.Section);
                foreach (var page in endings)
                {
                    string key = page == endings[^1] ? RoomStory.Section : RoomStory.PageKey(page);
                    if (key != RoomStory.Section) Assert.Contains(links, c => c.Id == $"section-{key}");
                    Assert.Contains(page.Ending!, board.Describe(run, seat, 0, key));
                    Assert.Equal(page.Dialogue, RoomStory.Capture(run, key)!.Dialogue);
                    Assert.Empty(board.Choices(run, seat, section: key));
                    var question = page.Conversation()[0];
                    string first = RoomStory.PageKey(question);
                    Assert.Contains(board.Sections(run, seat, section: key), c => c.Id == $"section-{first}");
                    Assert.Equal(question.Dialogue, RoomStory.Capture(run, first)!.Dialogue);
                    Assert.Null(RoomStory.Capture(run, first)!.Ending);
                }
            }
            var attempt = Assert.Single(RunBook.Empty.Record(run, PartyHistory.Journal(run)).Attempts);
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
        Store.CreateNetwork(PartyHistory.Journal(run));
        Assert.True(run.Play(new PartyDecision.Propose(0, choice)));
        int proposal = run.Pending!.Number;
        Assert.True(run.Play(new PartyDecision.Confirm(1, proposal)));
        Assert.Throws<InvalidDataException>(() => PartyHistory.Journal(run));
        var resumed = Store.ReadNetwork()!.Restore();
        Assert.Null(resumed.Pending);
        Assert.False(resumed.Play(new PartyDecision.Confirm(0, proposal)));
        Assert.Equal(offer, resumed.Cache);
        Assert.Equal(balances, resumed.Heroes.Select(h => (h.Gold, h.Shards)));

        PartyCampaignTests.Agree(resumed, choice);
        var copy = Reload(resumed);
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
        Store.CreateNetwork(PartyHistory.Journal(run));
        var deal = run.Trade!;
        var before = run.Heroes.Select(h => (h.Gold, h.Shards)).ToArray();
        var decision = new Decision.Bargain(true);
        Assert.True(run.Play(new PartyDecision.Propose(0, decision)));
        int n = run.Pending!.Number;
        Assert.True(run.Play(new PartyDecision.Confirm(0, n)));
        Assert.Throws<InvalidDataException>(() => PartyHistory.Journal(run));
        var resumed = Store.ReadNetwork()!.Restore();
        Assert.Null(resumed.Pending);
        Assert.False(resumed.SecretUnlocked);
        Assert.False(resumed.Play(new PartyDecision.Confirm(1, n)));
        Assert.Equal(deal, resumed.Trade);
        Assert.Equal(before, resumed.Heroes.Select(h => (h.Gold, h.Shards)));
        PartyCampaignTests.Agree(resumed, decision);
        var copy = Reload(resumed);
        Assert.True(copy.SecretUnlocked);
        Assert.False(copy.Play(new PartyDecision.Propose(0, decision)));
        Assert.Equal(before.Select(b => (b.Gold + deal.Gold, b.Shards + deal.Shards)),
            copy.Heroes.Select(h => (h.Gold, h.Shards)));
        PartyCampaignTests.Agree(copy, new Decision.Enter(Route.Shelter));
        PartyCampaignTests.Win(copy);
        PartyCampaignTests.Agree(copy, new Decision.Enter(Route.Secret));
        var crypt = Reload(copy);
        Assert.Equal(copy.History, crypt.History);
        Assert.Equal(copy.TradeResult, crypt.TradeResult);
        Assert.Equal(EnemyKind.Tollkeeper, Assert.Single(crypt.Battle!.Enemies).Kind);
        Assert.Equal(copy.Battle!.Enemies[0].Health, crypt.Battle.Enemies[0].Health);

        // Even a well-formed journal must fail at the secret door if the party refused the map.
        var forged = NetworkJournal.Start(NetworkJournalJson.Instance, PartyCampaign.Start(copy.Roster, copy.Seed, copy.AttemptId));
        foreach (var commit in Store.ReadNetwork()!.Commits)
        {
            if (commit.Decisions[0] is PartyDecision.Propose { Action: Decision.Bargain } vote)
            {
                var refusal = vote with { Action = new Decision.Bargain(false) };
                forged = forged.Append(commit with { Decisions = commit.Decisions.SetItem(0, refusal) });
            }
            else forged = forged.Append(commit);
        }
        Assert.Throws<InvalidDataException>(() => forged.Restore());
    }

    private static void Compare(PartyCampaign expected, PartyCampaign restored)
    {
        Assert.Equal(expected.AttemptId, restored.AttemptId);
        Assert.Equal(expected.Roster, restored.Roster);
        Assert.Equal(expected.History, restored.History);
        Assert.Equal(expected.Leader, restored.Leader);
        Assert.Equal(PartyHistory.Journal(expected).Digest, PartyHistory.Journal(restored).Digest);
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
    public void NeitherAPartialVoteNorARefusalCanReachTheHostCheckpoint()
    {
        var run = Camp(3);
        var journal = PartyHistory.Journal(run);
        Store.CreateNetwork(journal);
        string before = Store.Checkpoint();
        var proposal = new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter));
        var reply = new PartyDecision.Confirm(1, 1);
        Assert.True(run.Play(proposal));
        Assert.True(run.Play(reply));
        var partial = new NetworkCommit(1, Guid.NewGuid(), $"yes-{Guid.NewGuid():N}", [proposal, reply]);
        Assert.Throws<InvalidDataException>(() => journal.Append(partial).Restore());
        Assert.Throws<InvalidDataException>(() => PartyHistory.Journal(run));

        var refusal = new PartyDecision.Decline(2, 1);
        Assert.True(run.Play(refusal));
        Assert.Throws<InvalidDataException>(() => journal.Append(partial with
        {
            Seat = refusal.Seat,
            Decisions = partial.Decisions.Add(refusal)
        }));
        Assert.Throws<InvalidDataException>(() => PartyHistory.Journal(run));
        var inspected = Store.ReadForReview()!;
        Assert.Null(inspected.Solo);
        Assert.Empty(inspected.Party!.History);
        Assert.Null(inspected.Party.Pending);
        var copy = Store.ReadNetwork()!.Restore();
        Assert.False(copy.Play(reply));
        Assert.Null(copy.Battle);
        Assert.Equal(before, Store.Checkpoint());
        Assert.True(copy.Play(new PartyDecision.Propose(0, new Decision.Enter(Route.Treasury))));
        Assert.Equal([0, 1, 2], copy.Pending!.Waiting);
    }

    [Theory]
    [InlineData("UPDATE campaign SET version = -1", "Версия")]
    [InlineData("UPDATE campaign SET revision = -1", "Редакция")]
    [InlineData("DELETE FROM hero WHERE seat = 1", "состав отряда")]
    [InlineData("UPDATE hero SET class = 'Shadow, Shadow' WHERE seat = 0", "Неизвестное значение")]
    [InlineData("UPDATE campaign SET attempt = '00000000-0000-0000-0000-000000000000'", "заголовок")]
    public void HeaderAndRosterErrorsAreReportedBeforeAnUnreadableDecision(string damage, string expected)
    {
        Store.CreateNetwork(PartyHistory.Journal(Fight(2)));
        Store.Sql($"PRAGMA foreign_keys=OFF; {damage}; UPDATE decision SET payload = '{{';");
        Assert.Contains(expected, Assert.Throws<InvalidDataException>(Store.ReadNetwork).Message);
        Assert.Contains(expected, Assert.Throws<InvalidDataException>(Store.ReadForReview).Message);
    }

    [Fact]
    public void ASeatIsRequiredAndCannotActForSomeoneElse()
    {
        var run = Fight(3);
        int seat = run.Battle!.ActiveSeat!.Value;
        var journal = PartyHistory.Journal(run);
        int other = (seat + 1) % 3;
        var order = new PartyDecision.Act(other, Command.Guard);
        var forged = new NetworkCommit(seat, Guid.NewGuid(), "guard", [order]);
        Assert.Throws<InvalidDataException>(() => journal.Append(forged));
        var outOfTurn = journal.Append(forged with { Seat = other });
        Assert.Contains($"№{run.History.Count + 1}", Assert.Throws<InvalidDataException>(outOfTurn.Restore).Message);

        Assert.True(run.Play(new PartyDecision.Act(seat, Command.Guard)));
        Store.CreateNetwork(PartyHistory.Journal(run));
        Store.Sql("UPDATE decision SET payload = json_remove(payload, '$.Seat') WHERE revision = (SELECT max(revision) FROM network_commit)");
        var error = Assert.Throws<InvalidDataException>(Store.ReadNetwork);
        Assert.IsType<System.Text.Json.JsonException>(error.InnerException);
    }
}
