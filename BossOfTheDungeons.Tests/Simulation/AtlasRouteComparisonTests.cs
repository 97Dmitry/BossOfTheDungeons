using static BossOfTheDungeons.Tests.Simulation.AtlasComparisonTests;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class AtlasRouteComparisonTests(ITestOutputHelper output)
{
    private static readonly AtlasTalent[] Tree =
        [AtlasTalent.Cartography, AtlasTalent.DoubleHazard, AtlasTalent.Guides, AtlasTalent.Recovery];
    private static readonly bool[] Choices = [false, true];
    private static readonly AtlasRoute[] Routes =
        (from direct in Choices
         from siege in Choices
         from alarm in Choices
         select new AtlasRoute(direct, siege, alarm)).ToArray();

    private sealed class Totals
    {
        public int Attempts;
        public int Fights;
        public int Lost;
        public int LostGear;
        public int Ticks;
        public int Seals;
        public int Items;
        public int Gold;
        public int Shards;
        public int SpentGold;
        public int SpentShards;
        public int[] Crowns { get; } = new int[Atlas.LastRank];

        public void Add(ReturnTrip trip)
        {
            Attempts++;
            Ticks += trip.Rounds;
            Fights += trip.Visit.Stage;
            if (trip.Kind == ReturnKind.Lost)
            {
                Lost++;
                LostGear += trip.Cargo.Drops.Length;
                return;
            }
            if (trip.Kind == ReturnKind.Conquered) Seals++;
            else
            {
                Assert.Equal(ReturnKind.Crowned, trip.Kind);
                Crowns[trip.Visit.Rank - 1]++;
            }
            Items += trip.Cargo.Drops.Length;
            Gold += trip.Cargo.Gold;
            Shards += trip.Cargo.Shards;
        }

        public void Refit(Campaign run, Expedition game)
        {
            int stock = run.Shop.Products.Sum(i => i.Price);
            int orders = game.Forge!.Orders.Count, before = run.History.Count;
            game.Refit();
            SpentGold += stock - run.Shop.Products.Sum(i => i.Price);
            SpentShards += game.Forge.Orders.Skip(orders).Sum(o => o.Plan.Shards)
                + run.History.Skip(before).Count(d => d is Decision.Inscribe) * Sigils.Cost;
        }

        public override string ToString() =>
            $"{Attempts} {Lost} | {Fights} {Ticks} | {Seals} | {Items} {Gold} {Shards} | {LostGear} | " +
            $"{SpentGold} {SpentShards} | {string.Join('/', Crowns)}";
    }

    private static ReturnTrip Venture(Campaign run, District district, bool peril, AtlasRoute route)
    {
        AtlasRoute? start = district == District.Heart ? null : route;
        do
        {
            Assert.True(run.Play(new Decision.Venture(district, peril, start)));
            if (run.OpeningDefeat == null) AtlasCheckpoint.Finish(run);
            start = null;
        } while (run.State == CampaignState.Crossroads);
        return run.Atlas!.LastReturn!;
    }

    private static void Open(Campaign run)
    {
        Assert.True(run.Play(new Decision.OpenAtlas()));
        foreach (var skill in run.Hero.Skills)
            Assert.True(run.Play(new Decision.Shape(skill, Facets.For(skill).First)));
    }

    private static string Label(bool peril, AtlasRoute route) =>
        $"{(peril ? "Breach" : "Patrol")} {(route.Direct ? "direct" : "ordinary")} " +
        $"{(route.Siege ? "siege" : "-")} {(route.RaisedAlarm ? "alarm" : "-")}";

    private const string Header =
        "Trips lost | fights ticks | seals | items gold shards | lost items | spent gold shards | crowns I/II/III";

    [Fact]
    public void OneChangeOnIdenticalGardenTripsCanCostABattleOrImproveTheReturn()
    {
        var totals = (from peril in Choices from route in Routes select (peril, route))
            .ToDictionary(key => key, _ => new Totals());
        int entrants = 0, paired = 0, faster = 0, extra = 0, ordinaryTicks = 0, directTicks = 0;
        var losses = Routes.Where(r => !r.Direct && r.Modified).ToDictionary(r => r, _ => 0);
        var winners = losses.Keys.ToDictionary(r => r, _ => 0);
        foreach (var sample in AtlasSample.All())
        {
            var run = sample.Start().Play(training: Training.Path);
            if (run.State != CampaignState.Completed) continue;
            Open(run);
            for (int attempt = 0; attempt < 4 && run.Atlas!.Seals.Count == 0; attempt++)
                Venture(run, District.Foundry, false, default);
            if (run.Atlas!.Seals.Count == 0) continue;
            entrants++;
            Assert.True(run.Play(new Decision.LearnAtlas(AtlasTalent.Cartography)));
            Assert.True(run.Play(new Decision.LearnAtlas(AtlasTalent.DoubleHazard)));
            foreach (bool peril in Choices)
            {
                var trips = Routes.ToDictionary(r => r, r => Venture(Copy(run), District.Gardens, peril, r));
                foreach (var (route, trip) in trips)
                {
                    totals[(peril, route)].Add(trip);
                    if (route.Direct && trip.Kind == ReturnKind.Conquered &&
                        trips[route with { Direct = false }] is { Kind: ReturnKind.Conquered } ordinary)
                    {
                        paired++;
                        directTicks += trip.Rounds;
                        ordinaryTicks += ordinary.Rounds;
                        if (trip.Rounds < ordinary.Rounds) faster++;
                        if (trip.Cargo.Drops.Length < ordinary.Cargo.Drops.Length) extra++;
                    }
                    var clean = trips[new AtlasRoute(route.Direct)];
                    if (!route.Modified || clean.Kind != ReturnKind.Conquered) continue;
                    var map = route with { Direct = false };
                    if (trip.Kind == ReturnKind.Lost)
                    {
                        if (losses[map]++ == 0)
                            output.WriteLine($"Lost {Label(peril, route)} {sample.Path} {sample.Tactic.Key} " +
                                $"{sample.Seed} battle {trip.Visit.Stage}");
                        continue;
                    }
                    winners[map]++;
                    Assert.Equal(route.Siege ? 80 : 20, trip.Cargo.Gold - clean.Cargo.Gold);
                    Assert.Equal(route.RaisedAlarm ? 4 : 0, trip.Cargo.Shards - clean.Cargo.Shards);
                }
            }
        }
        output.WriteLine($"Garden entrants {entrants}, pairs {paired}, direct faster {faster}, ordinary more drops {extra}, " +
            $"ticks ordinary {ordinaryTicks}, direct {directTicks}");
        foreach (var map in losses.Keys)
            output.WriteLine($"{map} wins both {winners[map]}, lost after change {losses[map]}");
        output.WriteLine(Header);
        foreach (var ((peril, route), row) in totals)
        {
            Assert.Equal(entrants, row.Attempts);
            output.WriteLine($"{Label(peril, route)} | {row}");
        }
        Assert.True(directTicks < ordinaryTicks);
        Assert.True(faster > 0 && extra > 0);
        Assert.All(losses.Values, n => Assert.True(n > 0));
        Assert.All(winners.Values, n => Assert.True(n > 0));
    }

    private sealed record Policy(bool Peril, AtlasRoute Route, bool Invest, bool Refit)
    {
        public void Sail(AtlasSample sample, Campaign source, Totals totals, bool firstOnly = false)
        {
            var game = sample.Start();
            var run = game.Replay(source.History);
            // № 15 measures the first crown without facets. Its full three-circle series uses them.
            if (firstOnly) Assert.True(run.Play(new Decision.OpenAtlas()));
            else Open(run);
            var city = run.Atlas!;
            for (int circle = 1; circle <= Atlas.LastRank; circle++)
            {
                foreach (var district in AtlasSample.Order)
                {
                    for (int attempt = 1; ; attempt++)
                    {
                        if (Refit) totals.Refit(run, game);
                        if (Invest)
                            foreach (var node in Tree)
                                if (city.CanLearn(node)) Assert.True(run.Play(new Decision.LearnAtlas(node)));
                        var route = Route.Siege && Route.RaisedAlarm && !city.Has(AtlasTalent.DoubleHazard)
                            ? Route with { RaisedAlarm = false } : Route;
                        var trip = Venture(run, district, Peril, route);
                        totals.Add(trip);
                        if (trip.Kind != ReturnKind.Lost) break;
                        if (attempt == 4) return;
                    }
                }
                Assert.Equal(circle, city.Crowns);
                if (firstOnly) return;
            }
            Assert.Equal(Route.Direct, city.BestDirectThird.HasValue);
            Assert.Equal(!Route.Direct, city.BestThird.HasValue);
        }

        public override string ToString() =>
            $"{Label(Peril, Route)} {(Invest ? "tree" : "none")} {(Refit ? "refit" : "frozen")}";
    }

    [Fact]
    public void ThreeCirclesIncludeEveryFailedAttemptAndActualRefittingCosts()
    {
        var series = (from peril in Choices
                      from route in Routes
                      from invest in Choices
                      where invest || route == default
                      from refit in Choices
                      where refit || !route.Modified
                      select new Policy(peril, route, invest, refit)).ToDictionary(policy => policy, _ => new Totals());
        int echo = 0, starts = 0;
        foreach (var sample in AtlasSample.All())
        {
            starts++;
            var run = sample.Start().Play(training: Training.Path);
            if (run.State != CampaignState.Completed) continue;
            echo++;
            foreach (var (policy, totals) in series) policy.Sail(sample, run, totals);
        }
        output.WriteLine($"Starts {starts}, Echo {echo}");
        output.WriteLine(Header);
        foreach (var (policy, row) in series)
        {
            output.WriteLine($"{policy} | {row}");
            Assert.Equal(row.Attempts, row.Lost + row.Seals + row.Crowns.Sum());
        }
        Assert.Equal(48 * AtlasSample.Count, starts);
        foreach (var (route, invest) in new[] { (default(AtlasRoute), false), (default, true), (new AtlasRoute(true), true) })
        {
            var risk = series[new(true, route, invest, false)].Crowns;
            var upgraded = series[new(true, route, invest, true)].Crowns;
            Assert.True(upgraded[^1] > risk[^1]);
            Assert.True(5 * upgraded[^1] < 4 * upgraded[0]);
        }
    }

    [Fact]
    public void FirstBreachWithoutFacetsStaysHarderThanPatrolOnBothRoutes()
    {
        int echo = 0;
        var series = (from peril in Choices
                      from direct in Choices
                      select new Policy(peril, new AtlasRoute(direct), true, false))
            .ToDictionary(policy => policy, _ => new Totals());
        foreach (var sample in AtlasSample.All(74000, 32))
        {
            var run = sample.Start().Play(training: Training.Path);
            if (run.State != CampaignState.Completed) continue;
            echo++;
            foreach (var (policy, totals) in series) policy.Sail(sample, run, totals, firstOnly: true);
        }
        foreach (var (policy, row) in series) output.WriteLine($"{policy} | {row.Crowns[0]}/{echo}");
        foreach (bool direct in Choices)
        {
            int patrol = series[new(false, new AtlasRoute(direct), true, false)].Crowns[0];
            int breach = series[new(true, new AtlasRoute(direct), true, false)].Crowns[0];
            Assert.True(breach < patrol);
            Assert.True(5 * breach < 4 * echo, $"{breach}/{echo} crowns on direct={direct}");
        }
    }
}
