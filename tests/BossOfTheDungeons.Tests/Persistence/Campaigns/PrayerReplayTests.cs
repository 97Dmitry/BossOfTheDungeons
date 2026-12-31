using BossOfTheDungeons.Tests.Network;
using BossOfTheDungeons.Tests.Progression;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class PrayerReplayTests
{
    private static Campaign Load(Campaign run)
    {
        var copy = SaveFile.Reload(run);
        Assert.Equal(run.History, copy.History);
        Assert.Equal(run.Returns, copy.Returns);
        Assert.Equal(run.AttemptId, copy.AttemptId);
        Assert.Equal(run.ElapsedTicks, copy.ElapsedTicks);
        Assert.Equal(run.Encountered.Order(), copy.Encountered.Order());
        Assert.Equal(run.Witnessed.Order(), copy.Witnessed.Order());
        return copy;
    }

    private static PartyCampaign Load(PartyCampaign run)
    {
        var copy = PartyHistory.Reload(run);
        Assert.Equal(run.History, copy.History);
        Assert.Equal(run.Returns, copy.Returns);
        Assert.Equal(run.AttemptId, copy.AttemptId);
        Assert.Equal(run.ElapsedTicks, copy.ElapsedTicks);
        Assert.Equal(run.Encountered.Order(), copy.Encountered.Order());
        Assert.Equal(run.Witnessed.Order(), copy.Witnessed.Order());
        Assert.Equal(run.Collected.Order(), copy.Collected.Order());
        return copy;
    }

    private static void Buy(Campaign run, Prayer prayer)
    {
        while (run.Hero.Gold < Prayers.Price(prayer) && run.Hero.Inventory.Bag.Count > 0)
            Assert.True(run.Play(new Decision.Trade(0, false)));
        int price = Prayers.Price(prayer);
        int gold = run.Hero.Gold;
        Assert.True(run.Play(new Decision.BuyPrayer(prayer)), $"На молитву за {price} есть {gold} золота");
        Assert.False(run.Play(new Decision.BuyPrayer(prayer)));
        Assert.Equal(gold - price, run.Hero.Gold);
        Assert.Equal(1, run.Hero.Count(prayer));
    }

    private static void Basic(Campaign run)
    {
        while (run.Battle is { } battle)
        {
            int target = battle.Provoker ?? Enumerable.Range(0, battle.Enemies.Count).MaxBy(i => battle.Enemies[i].Health);
            Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic, target))));
        }
    }

    internal static (Campaign Run, Decision.Venture Order) BeforeDeadlyOpening()
    {
        var source = TacticalReplayTests.AmbushInTheBreach();
        var run = source.Restart();
        var ambush = source.Encounters.First(e => e.Room.Depth == 31);
        var departure = source.Encounters.Last(e => e.Position < ambush.Position && e.Room.Visit?.Stage == 1);
        for (int i = 0; i < ambush.Position; i++)
        {
            if (i == departure.Position) Buy(run, Prayer.Return);
            Assert.True(run.Play(source.History[i]));
        }
        return (run, Assert.IsType<Decision.Venture>(source.History[ambush.Position]));
    }

    [Fact]
    public void ADeadlyOpeningReturnsToTheForkBeforeAnyActionAndReplaysBothAttempts()
    {
        var (run, order) = BeforeDeadlyOpening();
        var before = (run.Hero.Health, run.Hero.Flasks, run.ElapsedTicks, run.Atlas!.Cargo.Gold, run.Atlas.Alarm);
        var losses = run.Atlas.Losses.Order().ToArray();
        Assert.True(run.Play(order with { Prayer = Prayer.Return }));
        run = Load(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        Assert.Equal(before, (run.Hero.Health, run.Hero.Flasks, run.ElapsedTicks, run.Atlas!.Cargo.Gold, run.Atlas.Alarm));
        Assert.Equal(0, run.Hero.Count(Prayer.Return));
        Assert.Equal(1, run.Returns);
        Assert.Null(run.LastTurn);
        Assert.Equal(losses, run.Atlas.Losses.Order());
        Assert.True(run.Play(order));
        run = Load(run);
        Assert.Equal(ReturnKind.Lost, run.Atlas!.LastReturn!.Kind);
        var first = new BattleReview(run, run.Encounters[^2]);
        var second = new BattleReview(run, run.Encounters[^1]);
        Assert.True(first.Returned);
        Assert.Empty(first.Turns);
        Assert.Empty(second.Turns);
        Assert.Equal(Prayer.Return, first.Opening.OpeningEvents[^1].Prayer);
        Assert.Equal(second.Opening.OpeningEvents, first.Opening.OpeningEvents.SkipLast(1));
    }

    [Fact]
    public void ReturnInATrialRestoresTheBranchAndKeepsBothAttemptsReviewable()
    {
        var run = AtlasCheckpoint.AfterThreeCrowns();
        Buy(run, Prayer.Return);
        run = Load(run);
        var order = new Decision.Trial(District.Foundry);
        var before = run.Atlas!;
        var start = (before.Encounters, before.Alarm, before.TripTurns, before.Crowns, before.CircleTurns);
        var life = run.Hero.LifeFraction;
        var saved = (run.Hero.Gold, run.Hero.Flasks, run.Kills, run.Turns, run.ElapsedTicks, run.Cleared);
        var discoveries = RunBook.Empty.Record(run);
        Assert.True(run.Play(order.WithPrayer(Prayer.Return)));
        Assert.Equal(0, run.Hero.Count(Prayer.Return));
        var afterEntry = discoveries.Record(run);
        Assert.True(afterEntry.Knowledge.Enemies.SetEquals(discoveries.Knowledge.Enemies));
        Assert.True(afterEntry.Knowledge.Events.SetEquals(discoveries.Knowledge.Events));
        run = Load(run);
        Basic(run);
        Assert.True(run.LastReturned);
        Assert.Null(run.Battle);
        Assert.Equal(CampaignState.Camp, run.State);
        var atlas = run.Atlas!;
        Assert.Equal(start, (atlas.Encounters, atlas.Alarm, atlas.TripTurns, atlas.Crowns, atlas.CircleTurns));
        Assert.Equal(saved, (run.Hero.Gold, run.Hero.Flasks, run.Kills, run.Turns, run.ElapsedTicks, run.Cleared));
        Assert.Equal(life, run.Hero.LifeFraction);
        Assert.False(run.Shop.Available(Prayer.Return));
        Assert.Equal(0, run.Hero.Count(Prayer.Return));
        Assert.Empty(atlas.TrialWins);
        Assert.True(atlas.CanChallenge(District.Gardens));
        Assert.False(run.Play(order.WithPrayer(Prayer.Return)));
        var book = afterEntry.Record(run);
        Assert.Equal(1, Assert.Single(book.Attempts).Returns);
        Assert.All(book.Records, entry => Assert.False(entry.Group.Returned));
        Assert.True(book.Knowledge.Events.SetEquals(discoveries.Knowledge.Events));
        run = Load(run);
        Assert.True(run.Play(order));
        Assert.False(run.LastReturned);
        var first = new BattleReview(run, run.Encounters[^2]);
        var second = new BattleReview(run, run.Depth);
        Assert.True(first.Returned);
        Assert.False(second.Returned);
        Assert.Equal(Prayer.Return, first.Opening.Prayer);
        Assert.Equal(Prayer.None, second.Opening.Prayer);
        Assert.Equal(first.Opening.OpeningEvents, second.Opening.OpeningEvents);
        Assert.Equal(first.Opening.Room.Hazards, second.Opening.Room.Hazards);
        Assert.Equal(first.Opening.Time, second.Opening.Time);
        Assert.Equal(EventKind.Prayer, first.Turns[^1].Result.Events[^1].Kind);
        Basic(run);
        Assert.Equal(ReturnKind.Lost, run.Atlas!.LastReturn!.Kind);
        Assert.Equal(1, Load(run).Returns);
    }

    [Fact]
    public void PartyDiscoveriesWaitForAVictoryWhenTheEntranceCanBeUndone()
    {
        var run = PartyCampaignTests.AtlasStart();
        Assert.True(run.Play(new PartyDecision.Personal(1, new Decision.BuyPrayer(Prayer.Return))));
        var trip = new Decision.Venture(District.Gardens, false) { Prayer = Prayer.Return };
        var book = RunBook.Empty.Record(run, PartyHistory.Journal(run));
        Assert.NotEmpty(book.Knowledge.Enemies);
        Assert.NotEmpty(book.Knowledge.Events);
        Assert.True(run.Play(new PartyDecision.Propose(run.Leader, trip, 1)));
        int vote = run.Pending!.Number;
        Assert.True(run.Play(new PartyDecision.Confirm(0, vote)));
        Assert.True(run.Play(new PartyDecision.Confirm(1, vote)));
        run = Load(run);
        var encounter = run.Battle!.Enemies.Select(e => e.Kind).ToArray();
        Assert.NotEmpty(encounter.Except(book.Knowledge.Enemies));
        var pending = book.Record(run, PartyHistory.Journal(run));
        Assert.Equal(book.Knowledge, pending.Knowledge);
        PartyCampaignTests.Win(run);
        var settled = pending.Record(Load(run), PartyHistory.Journal(run));
        Assert.All(encounter, enemy => Assert.Contains(enemy, settled.Knowledge.Enemies));
        Assert.True(settled.Knowledge.Skills.SetEquals(run.Heroes.SelectMany(h => h.Trophies)));
        Assert.True(settled.Knowledge.Items.SetEquals(run.Collected));
    }

    [Fact]
    public void PartyReturnsToRiskedCargoAndMustVoteAgainBeforeExtraction()
    {
        var run = PartyCampaignTests.AtlasStart();
        const int payer = 1;
        Assert.True(run.Play(new PartyDecision.Personal(payer, new Decision.BuyPrayer(Prayer.Return))));
        var trip = new Decision.Venture(District.Gardens, false);
        PartyCampaignTests.Agree(run, trip);
        PartyCampaignTests.Win(run);
        var cargo = run.Cargo.ToArray();
        var before = RunBook.Empty.Record(run, PartyHistory.Journal(run));
        var heroes = run.Heroes.Select(h => (h.LifeFraction, h.Flasks, h.Gold, h.Resurrections)).ToArray();
        var progress = (run.Cleared, run.Leader, run.ElapsedTicks, run.Atlas!.TripTurns, run.Atlas.Alarm);
        var next = trip with { Peril = true, Prayer = Prayer.Return };
        var enter = new PartyDecision.Propose(run.Leader, next, payer);
        Assert.False(run.Play(enter with { Payer = null }));
        Assert.False(run.Play(enter with { Payer = 0 }));
        Assert.False(run.Play(enter with { Action = trip }));
        Assert.False(run.Play(new PartyDecision.Personal(payer, new Decision.BuyPrayer(Prayer.Respite))));
        // The room discards the discussion when a member declines. Its votes never reach the host file.
        var discussion = PartyHistory.Replay(run);
        Assert.True(discussion.Play(enter));
        Assert.True(discussion.Play(new PartyDecision.Confirm(0, discussion.Pending!.Number)));
        Assert.True(discussion.Play(new PartyDecision.Decline(1, discussion.Pending!.Number)));
        Assert.Equal(1, discussion.Heroes[payer].Count(Prayer.Return));
        Assert.True(run.Play(enter));
        int vote = run.Pending!.Number;
        Assert.True(run.Play(new PartyDecision.Confirm(payer, vote)));
        Assert.True(run.Play(new PartyDecision.Confirm(0, vote)));
        run = Load(run);
        Assert.Equal(payer, run.Battle!.PrayerPayer);
        Assert.Equal(0, run.Heroes[payer].Count(Prayer.Return));
        while (run.Battle is { ActiveSeat: int seat } battle)
        {
            int target = battle.Members[seat].Provoker ??
                Enumerable.Range(0, battle.Enemies.Count).MaxBy(i => battle.Enemies[i].Health);
            Assert.True(run.Play(new PartyDecision.Act(seat, Command.Attack(SkillId.Basic, target))));
        }
        Assert.True(run.LastReturned);
        Assert.Equal(1, run.PrayersTriggered);
        Assert.True(run.LastBattle!.PrayerTriggered);
        Assert.Equal(Prayer.Return, run.LastBattle.Events[^1].Event.Prayer);
        run = Load(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        Assert.Equal(before.Knowledge, before.Record(run, PartyHistory.Journal(run)).Knowledge);
        Assert.Equal(progress, (run.Cleared, run.Leader, run.ElapsedTicks, run.Atlas!.TripTurns, run.Atlas.Alarm));
        Assert.Single(run.Atlas.Visits);
        Assert.Empty(run.Atlas.Losses);
        Assert.Equal(heroes, run.Heroes.Select(h => (h.LifeFraction, h.Flasks, h.Gold, h.Resurrections)));
        Assert.Equal(cargo.Select(c => (c.Gold, c.Shards, c.Drops.Length)), run.Cargo.Select(c => (c.Gold, c.Shards, c.Drops.Length)));
        Assert.False(run.Play(new PartyDecision.Confirm(0, vote)));
        Assert.False(run.Play(enter));
        PartyCampaignTests.Agree(run, new Decision.Extract());
        Assert.All(run.LastReturns, t => Assert.Equal(ReturnKind.Extracted, t!.Kind));
        Assert.Equal(1, Load(run).Returns);
    }

    [Fact]
    public void InsufficientJournalSpaceRefusesThePrayerBeforeChargingIt()
    {
        var run = AtlasCheckpoint.Open();
        Buy(run, Prayer.Respite);
        while (run.DecisionsLeft > 85) Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.False(run.Play(new Decision.Venture(District.Foundry, false) { Prayer = Prayer.Respite }));
        Assert.Empty(run.Atlas!.Visits);
        Assert.Equal(1, run.Hero.Count(Prayer.Respite));
        Assert.Equal(85, run.DecisionsLeft);
    }

    [Fact]
    public void RetryingAPrayerPurchaseAfterALostReceiptChargesThePartyOnce()
    {
        using var file = new SaveFile();
        var run = PartyCampaignTests.AtlasStart();
        var initial = PartyHistory.Journal(run);
        file.Store.CreateNetwork(initial);
        var purchase = new PartyDecision.Personal(1, new Decision.BuyPrayer(Prayer.Respite));
        Assert.True(run.Play(1, purchase));
        var next = initial.Append(new NetworkCommit(1, Guid.NewGuid(), "prayer:Respite", [purchase]));
        bool commitBeforeFailure = false;
        var writer = new JournalWriter(new InMemoryJournalStore(file.Store.ReadNetwork, journal =>
        {
            if (commitBeforeFailure) file.Store.WriteNetwork(journal);
            throw new IOException("Хост не получил подтверждение записи.");
        }));

        Assert.Equal(WriteOutcome.Unchanged, writer.Commit(initial, next));
        Assert.Equal(initial.Digest, file.Store.ReadNetwork()!.Digest);
        commitBeforeFailure = true;
        Assert.Equal(WriteOutcome.Committed, writer.Commit(initial, next));
        Assert.Equal(WriteOutcome.Committed, writer.Commit(initial, next));
        var saved = file.Store.ReadNetwork()!;
        Assert.Equal(initial.Revision + 1, saved.Revision);
        var restored = saved.Restore();
        Assert.Equal(run.History, restored.History);
        Assert.Equal(run.Heroes[1].Gold, restored.Heroes[1].Gold);
        Assert.Equal(1, restored.Heroes[1].Count(Prayer.Respite));
        var archive = new RunArchive(file.Store);
        archive.Retry();
        var attempt = Assert.Single(file.Store.ReadChronicle().Attempts);
        Assert.Equal(run.AttemptId, attempt.Id);
        Assert.Equal(2, attempt.Start.PartySize);
    }
}
