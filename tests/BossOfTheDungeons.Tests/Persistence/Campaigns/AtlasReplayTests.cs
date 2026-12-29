using System.Text;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class AtlasReplayTests
{
    private static Campaign Reload(Campaign run)
    {
        using var stream = new MemoryStream();
        Replay.Write(stream, run);
        stream.Position = 0;
        var copy = Replay.Read(stream);
        Assert.Equal(run.History, copy.History);
        Assert.Equal(run.State, copy.State);
        Assert.Equal(run.Hero.Health, copy.Hero.Health);
        Assert.Equal(run.Hero.Flasks, copy.Hero.Flasks);
        Assert.Equal(run.Hero.Gold, copy.Hero.Gold);
        Assert.Equal(run.Hero.Shards, copy.Hero.Shards);
        Assert.Equal(run.Hero.Inventory.Backpack.SelectMany(item => item.Affixes),
            copy.Hero.Inventory.Backpack.SelectMany(item => item.Affixes));
        var a = run.Atlas!;
        var b = copy.Atlas!;
        Assert.Equal((a.Active, a.Alarm, a.CurrentRoute, a.UsedShortcut, a.Points),
            (b.Active, b.Alarm, b.CurrentRoute, b.UsedShortcut, b.Points));
        Assert.Equal((a.Crowns, a.CircleTurns, a.BestThird, a.BestDirectThird, a.TrialComplete),
            (b.Crowns, b.CircleTurns, b.BestThird, b.BestDirectThird, b.TrialComplete));
        Assert.Equal(a.TrialWins.ToArray(), b.TrialWins.ToArray());
        Assert.True(a.Talents.SetEquals(b.Talents));
        Assert.True(a.Seals.SetEquals(b.Seals));
        Assert.True(a.Losses.SetEquals(b.Losses));
        Assert.Equal(a.Visits.Select(v => (v.District, v.Stage, v.Trial, v.Route, v.Peril, v.Alarm)),
            b.Visits.Select(v => (v.District, v.Stage, v.Trial, v.Route, v.Peril, v.Alarm)));
        Assert.Equal(a.Cargo.Gold, b.Cargo.Gold);
        Assert.Equal(a.Cargo.Shards, b.Cargo.Shards);
        Assert.Equal(a.Cargo.Drops.SelectMany(i => i.Affixes), b.Cargo.Drops.SelectMany(i => i.Affixes));
        Assert.Equal(a.Cargo.Trophies.ToArray(), b.Cargo.Trophies.ToArray());
        Assert.Equal(a.Cargo.Essences.ToArray(), b.Cargo.Essences.ToArray());
        Assert.Equal(a.LastReturn?.Kind, b.LastReturn?.Kind);
        return copy;
    }

    [Fact]
    public void DecisionsRoundTripAcrossRefundShortcutDefeatAndNextCircle()
    {
        var run = AtlasCheckpoint.OpenTactical();
        AtlasCheckpoint.Conquer(run, District.Gardens);
        var learned = run.Hero.Learned.ToArray();
        int gold = run.Hero.Gold;
        Assert.True(run.Play(new Decision.LearnAtlas(AtlasTalent.Guides)));
        Assert.True(run.Play(new Decision.RefundAtlas()));
        Assert.Equal(gold - 80, run.Hero.Gold);
        Assert.Equal(learned, run.Hero.Learned);
        Assert.True(run.Play(new Decision.LearnAtlas(AtlasTalent.Cartography)));
        Assert.True(run.Play(new Decision.LearnAtlas(AtlasTalent.DoubleHazard)));
        var route = new AtlasRoute(Direct: true, Siege: true, RaisedAlarm: true);
        Assert.True(run.Play(new Decision.Venture(District.Gardens, false, route)));
        AtlasCheckpoint.Finish(run);
        run = Reload(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        Assert.True(run.Play(new Decision.Venture(District.Gardens, true)));
        run = Reload(run);
        Assert.True((run.Battle ?? run.OpeningDefeat)!.Room.Visit!.Ruler);
        if (run.Battle != null) AtlasCheckpoint.Lose(run);
        run = Reload(run);
        Assert.Contains(run.Depth, run.Atlas!.Losses);
        Assert.True(run.Atlas.UsedShortcut);
        AtlasCheckpoint.Conquer(run, District.Observatory);
        AtlasCheckpoint.Conquer(run, District.Foundry);
        AtlasCheckpoint.Conquer(run, District.Heart);
        var next = Reload(run);
        Assert.Equal(2, next.Atlas!.Rank);
        Assert.Equal(2, next.Atlas.Points);
        Assert.False(next.Atlas.UsedShortcut);
    }

    [Fact]
    public void RouteInTheJournalContainsExactlyTheThreeFlags()
    {
        var run = AtlasCheckpoint.OpenTactical();
        Assert.True(run.Play(new Decision.Venture(District.Gardens, true, new AtlasRoute(Direct: true))));
        using var stream = new MemoryStream();
        Replay.Write(stream, run);
        var saved = Encoding.UTF8.GetString(stream.ToArray());
        const string flags = """{"Direct":true,"Siege":false,"RaisedAlarm":false}""";
        Assert.Contains(flags, saved);
        using var missing = new MemoryStream(Encoding.UTF8.GetBytes(saved.Replace(",\"Route\":" + flags, "")));
        Assert.Throws<InvalidDataException>(() => Replay.Read(missing));
        foreach (var malformed in new[] { """{"Direct":true,"Siege":false}""", flags.Insert(1, "\"Battles\":3,") })
        {
            using var invalid = new MemoryStream(Encoding.UTF8.GetBytes(saved.Replace(flags, malformed)));
            Assert.Throws<InvalidDataException>(() => Replay.Read(invalid));
        }
    }

    [Fact]
    public void AFailedTrialRestoresLostCargoOnlyInTheReviewAndAdvancesTheNextRoll()
    {
        var run = AtlasCheckpoint.AfterThreeCrowns();
        int gold = run.Hero.Gold, bag = run.Hero.Inventory.Backpack.Count;
        var first = new Decision.Trial(District.Foundry);
        Assert.True(run.Play(first));
        var old = run.Battle!.Room;
        AtlasCheckpoint.Finish(run);
        Assert.True(run.Play(new Decision.Trial(District.Observatory)));
        while (run.Battle != null) Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        run = Reload(run);
        var city = run.Atlas!;
        Assert.Equal(ReturnKind.Lost, city.LastReturn!.Kind);
        Assert.Equal(60, city.LastReturn.Cargo.Gold);
        Assert.Empty(city.Cargo.Drops);
        Assert.Empty(city.TrialWins);
        Assert.Equal((gold, bag), (run.Hero.Gold, run.Hero.Inventory.Backpack.Count));
        Assert.Contains(run.Depth, city.Losses);
        var review = new BattleReview(run, run.Depth);
        Assert.Equal([District.Foundry], review.Opening.Room.Visit!.TrialOrder);
        var retry = run.Scout(first)!;
        Assert.Equal(old.Depth + 2, retry.Depth);
        Assert.NotEqual(old.Visit!.Prize.Drops[0].Affixes.ToArray(), retry.Visit!.Prize.Drops[0].Affixes.ToArray());
        Assert.True(run.Play(first));
        var copy = Reload(run);
        Assert.Equal(retry.Visit.Prize.Drops[0].Affixes.ToArray(),
            copy.Atlas!.Visits[^1].Prize.Drops[0].Affixes.ToArray());
    }

    [Fact]
    public void TrialReplaysEachForkTheFinalFightAndTheNextAttempt()
    {
        var plan = BuildPairs.Tactical(CharacterClassEnum.Warrior, Ascendancy.Inquisitor).B.Plan;
        var game = new Expedition(CharacterClassEnum.Warrior, 40000, Strategy.Tactical, plan, tactical: true)
        {
            IgnoreUniques = true,
            Forge = new ForgeStrategy()
        };
        var run = game.Play(training: Training.Path);
        AtlasVoyages.Sail(run, new(), peril: true, refit: game.Refit);
        Assert.True(run.Atlas!.Complete);
        int gold = run.Hero.Gold, encounters = run.Atlas.Encounters;
        foreach (var district in Enum.GetValues<District>())
        {
            Assert.True(run.Play(new Decision.Trial(district)));
            var copy = Reload(run);
            var battle = run.Battle!;
            var command = Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical, interrupt: true, empower: true);
            Assert.True(run.Play(new Decision.Act(command)));
            Assert.True(copy.Play(new Decision.Act(command)));
            Assert.Equal(run.LastTurn!.Events, copy.LastTurn!.Events);
            if (copy.Battle != null) AtlasCheckpoint.Finish(copy);
            run = Reload(copy);
            if (district == District.Heart) continue;
            Assert.Equal(CampaignState.Crossroads, run.State);
            Assert.Equal(gold, run.Hero.Gold);
            int history = run.History.Count;
            Assert.False(run.Play(new Decision.Trial(district)));
            Assert.False(run.Play(new Decision.Venture(district, false)));
            Assert.False(run.Play(new Decision.RefundAtlas()));
            Assert.False(run.Play(new Decision.Carry(Keepsake.Bellows)));
            Assert.False(run.Play(new Decision.Forge(0, 0)));
            Assert.Equal(history, run.History.Count);
        }
        Assert.True(run.Atlas!.TrialComplete);
        var book = RunBook.Empty.Record(run);
        Assert.Contains(Achievement.FourRulers, book.Achievements);
        Assert.Equal([1, 2, 3], book.Records.Select(r => r.Group.Rank));
        Assert.Equal(run.Atlas.Circles.Select(c => c.Ticks), book.Records.Select(r => r.Ticks));
        Assert.All(book.Records, record => Assert.Equal(Ascendancy.Inquisitor, record.Path));
        Assert.Equal(gold + 370, run.Hero.Gold);
        var review = new BattleReview(run, run.Depth);
        Assert.Equal([District.Foundry, District.Gardens, District.Observatory], review.Opening.Room.Visit!.TrialOrder);
        Assert.Equal(run.LastTurn!.Events, review.Turns[^1].Result.Events);
        run = Reload(run);
        Assert.True(run.Play(new Decision.Trial(District.Foundry)));
        Assert.Equal(encounters + 5, run.Atlas!.Encounters);
        Assert.Empty(run.Battle!.Room.Visit!.TrialOrder);
        Assert.Equal(gold + 370, run.Hero.Gold);
    }
}
