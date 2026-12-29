using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class AtlasRouteTests
{
    [Fact]
    public void TheFirstDepartureLocksTheRouteButNotTheStake()
    {
        var run = AtlasCheckpoint.OpenTactical();
        var city = run.Atlas!;
        var route = new AtlasRoute(Direct: true, RaisedAlarm: true);
        var order = new Decision.Venture(District.Foundry, false, route);
        var preview = run.Scout(order)!.Visit!;
        Assert.Equal(2, preview.Alarm);
        Assert.Equal("1/2", preview.Position);
        Assert.False(city.UsedShortcut);
        Assert.Empty(city.Visits);
        Assert.True(run.Play(order));
        AtlasCheckpoint.Finish(run);
        Assert.Equal(CampaignState.Crossroads, run.State);
        Assert.Equal(4, city.Alarm);
        Assert.True(city.UsedShortcut);
        Assert.Equal(route, city.CurrentRoute);
        var history = run.History.Count;
        Assert.False(run.Play(order with { Route = new AtlasRoute() }));
        Assert.False(run.Play(new Decision.LearnAtlas(AtlasTalent.Guides)));
        Assert.False(run.Play(new Decision.RefundAtlas()));
        Assert.Equal(history, run.History.Count);
        var second = new Decision.Venture(District.Foundry, true);
        var boss = run.Scout(second)!;
        Assert.Equal("2/2", boss.Visit!.Position);
        Assert.Equal(26, boss.Depth);
        Assert.Equal(EnemyKind.Smelter, Assert.Single(boss.Enemies).Kind);
        Assert.Equal(13, boss.Visit.Prize.Shards);
        Assert.True(run.Play(second));
        Assert.Equal(2, city.Encounters);
        Assert.Equal(route, city.Visits[^1].Route);
    }

    [Fact]
    public void EveryAffordableAllocationCanBeLearnedAndRefundedWithoutTouchingHeroTalents()
    {
        var trip = new AtlasJourney();
        var city = trip.City;
        var hero = trip.Hero;
        Assert.Equal(1, city.Points);
        Assert.False(city.Learn((AtlasTalent)200));
        Assert.False(city.Refund(hero));
        Assert.True(city.Learn(AtlasTalent.Guides));
        Assert.False(city.Learn(AtlasTalent.Supplies));
        hero.Gold = 79;
        Assert.False(city.Refund(hero));
        Assert.True(city.Has(AtlasTalent.Guides));
        Assert.Equal(79, hero.Gold);
        hero.Gold++;
        Assert.True(city.Refund(hero));
        Assert.Equal(0, hero.Gold);
        trip.Crown();
        trip.Crown();
        Assert.Equal(4, city.Points);
        hero.Gold = 27 * Atlas.RefundPrice;
        var branches = new[]
        {
            new[] { AtlasTalent.Supplies, AtlasTalent.Essences },
            new[] { AtlasTalent.Guides, AtlasTalent.Recovery },
            new[] { AtlasTalent.Cartography, AtlasTalent.DoubleHazard }
        };
        foreach (var branch in branches) Assert.False(city.Learn(branch[1]));
        for (int a = 0; a <= 2; a++)
            for (int b = 0; b <= 2; b++)
                for (int c = 0; c <= 2; c++)
                {
                    if (a + b + c > 4) continue;
                    var allocation = branches[0].Take(a).Concat(branches[1].Take(b)).Concat(branches[2].Take(c)).ToArray();
                    foreach (var talent in allocation)
                    {
                        Assert.True(city.Learn(talent));
                        Assert.False(city.Learn(talent));
                    }
                    Assert.Equal(4 - allocation.Length, city.Points);
                    Assert.True(city.Talents.SetEquals(allocation));
                    int gold = hero.Gold;
                    Assert.Equal(allocation.Length > 0, city.Refund(hero));
                    Assert.Equal(gold - (allocation.Length > 0 ? 80 : 0), hero.Gold);
                    Assert.Equal(4, city.Points);
                }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyTheRulerBanksMapBonusesAndRepeatsDoNotGrantPointsOrExtraSeals(bool direct)
    {
        var trip = new AtlasJourney();
        var city = trip.City;
        var hero = trip.Hero;
        var route = new AtlasRoute(direct, true, true);
        Assert.Null(trip.Scout(District.Gardens, route));
        Assert.True(city.Learn(AtlasTalent.Cartography));
        trip.Conquer(District.Foundry);
        Assert.True(city.Learn(AtlasTalent.DoubleHazard));
        int gold = hero.Gold, shards = hero.Shards;
        var first = trip.Scout(District.Gardens, route);
        var simple = trip.Scout(District.Gardens);
        foreach (var (normal, siege) in simple.Enemies.Zip(first.Enemies))
            Assert.InRange(Math.Abs(10 * siege.MaxHealth - 12 * normal.MaxHealth), 0, 11);
        trip.Fight(first);
        city.Extract(hero);
        Assert.Equal(gold + 60, hero.Gold);
        Assert.Equal(shards + 2, hero.Shards);
        trip.Fight(trip.Scout(District.Gardens, route));
        trip.Fight(trip.Scout(District.Gardens), win: false);
        Assert.Equal(ReturnKind.Lost, city.LastReturn!.Kind);
        Assert.Empty(city.Cargo.Drops);
        Assert.Equal(gold + 60, hero.Gold);
        Assert.Equal(shards + 2, hero.Shards);
        Assert.Equal(0, city.Points);
        for (int n = 0; n < 2; n++)
        {
            trip.Conquer(District.Gardens, route);
            var boss = city.LastReturn!.Visit;
            Assert.Equal(190, boss.Prize.Gold);
            Assert.Equal(9, boss.Prize.Shards);
            Assert.Equal(190 + (direct ? 60 : 120), city.LastReturn.Cargo.Gold);
            Assert.Equal(1, city.Points);
            Assert.Equal(2, city.Seals.Count);
            Assert.False(city.HeartOpen);
        }
        trip.Conquer(District.Observatory);
        Assert.True(city.HeartOpen);
        Assert.Null(trip.Scout(District.Heart, route));
        trip.Conquer(District.Heart);
        Assert.Empty(city.Seals);
        Assert.False(city.UsedShortcut);
        Assert.Equal(2, city.Points);
    }

    [Theory]
    [InlineData(false, 4, 1)]
    [InlineData(false, 15, 3)]
    [InlineData(true, 5, 4)]
    public void GuidesOnlyAffectTheFirstOrdinaryFightAndDirectTravelSkipsHealing(bool direct, int turns, int alarm)
    {
        var trip = new AtlasJourney();
        var hero = trip.Hero;
        Assert.True(trip.City.Learn(AtlasTalent.Guides));
        int max = hero.Stats().Life;
        hero.ChangeHealth(-max / 2, max);
        int before = hero.Health;
        trip.Fight(trip.Scout(District.Gardens, new AtlasRoute(direct, RaisedAlarm: true)), turns);
        Assert.Equal(alarm, trip.City.Alarm);
        Assert.Equal(before + (direct ? 0 : max * 15 / 100), hero.Health);
        if (direct) return;
        trip.Fight(trip.Scout(District.Gardens));
        Assert.Equal(alarm, trip.City.Alarm);
    }

    [Fact]
    public void RecoveryWaitsForConfirmedEntryAndNeverStacksDuringScouting()
    {
        var run = AtlasCheckpoint.OpenTactical();
        AtlasCheckpoint.Conquer(run, District.Gardens);
        Assert.True(run.Play(new Decision.LearnAtlas(AtlasTalent.Guides)));
        Assert.True(run.Play(new Decision.LearnAtlas(AtlasTalent.Recovery)));
        Assert.True(run.Play(new Decision.Venture(District.Foundry, false, new AtlasRoute(Direct: true))));
        AtlasCheckpoint.Finish(run);
        int max = run.Hero.Stats().Life;
        run.Hero.ChangeHealth(-run.Hero.Health / 2, max);
        int before = run.Hero.Health;
        var order = new Decision.Venture(District.Foundry, false);
        Assert.NotNull(run.Scout(order));
        Assert.NotNull(run.Scout(order with { Peril = true }));
        Assert.Equal(before, run.Hero.Health);
        Assert.True(run.Play(order));
        Assert.Equal(before + max * 5 / 100, run.Hero.Health);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SupplyDuplicatesOnlyTheFirstEssenceInPositionOrder(bool early)
    {
        var trip = new AtlasJourney();
        trip.Conquer(District.Observatory);
        Assert.True(trip.City.Learn(AtlasTalent.Supplies));
        Assert.True(trip.City.Learn(AtlasTalent.Essences));
        var order = new Decision.Venture(District.Foundry, false);
        Rewards Raw(RunRandom random, int stage) => AtlasRooms.Generate(random, 3 + stage, order,
            1, stage, 0, trip.Hero.Trophies, 1, tactical: true).Visit!.Prize;
        trip.Random = Enumerable.Range(0, 10000).Select(seed => new RunRandom(seed)).First(random =>
            Raw(random, 1).Essences.Length == (early ? 1 : 0) && Raw(random, 2).Essences.Length == 2);
        var rolls = Raw(trip.Random, 1).Essences.Concat(Raw(trip.Random, 2).Essences).ToArray();
        foreach (int stage in new[] { 1, 2 })
        {
            var room = trip.Scout(District.Foundry);
            var breach = trip.Scout(District.Foundry, peril: true);
            Assert.Equal(3, room.Visit!.Prize.Shards);
            Assert.Equal(room.Visit.Prize.Essences.ToArray(), breach.Visit!.Prize.Essences.ToArray());
            trip.Fight(room);
        }
        Assert.Equal(rolls.Prepend(rolls[0]), trip.City.Cargo.Essences);
        Assert.Equal(5, trip.Scout(District.Foundry).Visit!.Prize.Shards);
    }

    [Fact]
    public void BothStakesAndRoutesShareAllRulerRollsAtTheSameEncounter()
    {
        var known = new HashSet<SkillId>();
        bool page = false, unique = false;
        foreach (int seed in Enumerable.Range(0, 400))
        {
            var random = new RunRandom(seed);
            Dungeon Room(bool peril, bool direct) => AtlasRooms.Generate(random, 11,
                new Decision.Venture(District.Foundry, peril, new AtlasRoute(direct)), 3, direct ? 2 : 3, 4,
                known, 2, tactical: true);
            var standard = Room(false, false);
            var prize = standard.Visit!.Prize;
            page |= !prize.Trophies.IsEmpty;
            unique |= prize.Drops.Length > 1;
            foreach (bool peril in new[] { false, true })
            {
                var room = Room(peril, true);
                var boss = Assert.Single(room.Enemies);
                var other = Assert.Single(Room(peril, false).Enemies);
                Assert.Equal((other.Kind, other.MaxHealth), (boss.Kind, boss.MaxHealth));
                Assert.Equal(Room(peril, false).Hazards, room.Hazards);
                int percent = 100 + (peril ? AtlasRoute.DirectBreachPower : 0);
                Assert.InRange(Math.Abs(100 * boss.Strength - percent * other.Strength), 0, (100 + percent) / 2);
                var more = room.Visit!.Prize;
                Assert.Equal(prize.Drops.Select(i => (i.Type, i.Weapon, i.Level, i.Unique)),
                    more.Drops.Select(i => (i.Type, i.Weapon, i.Level, i.Unique)));
                Assert.Equal(prize.Drops[0].Affixes, more.Drops[0].Affixes.Take(3));
                Assert.Equal(prize.Essences.ToArray(), more.Essences.ToArray());
                Assert.Equal(prize.Trophies.ToArray(), more.Trophies.ToArray());
            }
            if (page && unique) return;
        }
        Assert.Fail($"Missing rolls: page {page}, unique {unique}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EvenFailedOrAbandonedShortcutsMarkTheEntireCircle(bool lost)
    {
        var trip = new AtlasJourney();
        trip.Crown();
        trip.Crown();
        trip.Fight(trip.Scout(District.Foundry, new AtlasRoute(Direct: true)), win: !lost);
        if (!lost) trip.City.Extract(trip.Hero);
        Assert.True(trip.City.UsedShortcut);
        trip.Crown();
        Assert.Equal(44, trip.City.BestDirectThird);
        Assert.Null(trip.City.BestThird);
        Assert.False(trip.City.UsedShortcut);
        trip.Crown();
        Assert.Equal(40, trip.City.BestThird);
        Assert.Equal(44, trip.City.BestDirectThird);
    }
}
