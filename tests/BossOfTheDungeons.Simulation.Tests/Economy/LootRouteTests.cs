namespace BossOfTheDungeons.Tests.Simulation;

public sealed class LootRouteTests(ITestOutputHelper output)
{
    private const int Count = 10_000;
    private static readonly Ascendancy[] Paths = Enum.GetValues<Ascendancy>().Where(p => p != Ascendancy.None).ToArray();
    private static readonly Rewards Empty = new(0, 0, 0, 0, []);
    // Keep 7×60 in the Echo separate from 6×70 in the Atlas.
    private readonly Dictionary<(int Rate, int Size), (int Rolls, int Items)> _frequencies = [];

    [Fact]
    public void TargetingVisibleSourcesRaisesTheExpectedDropCountForEveryPath()
    {
        // Conditional on winning every selected fight. All paths see exactly the same rooms.
        // Pools on one floor never overlap: one monster per kind, disjoint guardian pools.
        var standard = new Totals();
        var targeted = new Totals();
        var crown = new Totals();
        var known = new HashSet<SkillId>();
        foreach (int seed in Enumerable.Range(30_000, Count))
        {
            var random = new RunRandom(seed);
            var usual = new Chance[Paths.Length + 1];
            var chosen = new Chance[Paths.Length + 1];
            var atlas = new Chance[Paths.Length + 1];
            for (int depth = Dungeon.BossInterval; depth <= Dungeon.FinalDepth; depth++)
            {
                var routes = Dungeon.Routes(depth);
                var baseline = depth < 14 && routes.Length > 1 ? Route.Treasury : routes[0];
                var best = new Offer[Paths.Length + 1];
                foreach (var route in routes)
                {
                    var room = Dungeon.Generate(random, depth, route);
                    foreach (var offer in Offers(random, room))
                    {
                        int index = (int)offer.Path;
                        if (route == baseline) usual[index].Add(offer);
                        // Never break ties by looking at the hidden drop.
                        if (offer.Rate > best[index].Rate || offer.Rate == best[index].Rate && route == baseline)
                            best[index] = offer;
                    }
                }
                foreach (var offer in best)
                    if (offer.Rate > 0) chosen[(int)offer.Path].Add(offer);
            }
            int encounter = 0;
            foreach (var district in Enum.GetValues<District>())
                for (int stage = 1; stage <= (district == District.Heart ? 1 : Atlas.Stages); stage++)
                {
                    var room = AtlasRooms.Generate(random, ++encounter, new(district, false), 1, stage, 0, known);
                    foreach (var offer in Offers(random, room)) atlas[(int)offer.Path].Add(offer);
                }
            standard.Record(usual);
            targeted.Record(chosen);
            crown.Record(atlas);
        }
        foreach (var ((rate, size), (rolls, hits)) in _frequencies.OrderBy(p => p.Key))
        {
            output.WriteLine($"pool {size}×{rate}: {hits}/{rolls}");
            // One roll per monster, including any unrestricted item at the end of the pool.
            double p = rate * size / 1000.0;
            Assert.InRange(Math.Abs(hits - rolls * p), 0, 5 * Math.Sqrt(rolls * p * (1 - p)));
        }
        Assert.Equal(10, _frequencies.Count);
        foreach (var path in Paths)
        {
            output.WriteLine($"{path}: {standard.Report(path)} | {targeted.Report(path)} | {crown.Report(path)}");
            Assert.True(targeted.Expected[(int)path] > standard.Expected[(int)path]);
        }
    }

    private IEnumerable<Offer> Offers(RunRandom random, Dungeon room)
    {
        var drops = room.Visit is { } visit ? visit.Prize.Drops[1..] : MonsterLoot.Include(random, room, Empty).Drops;
        foreach (var enemy in room.Enemies)
        {
            if (MonsterLoot.For(room, enemy) is not { } pool) continue;
            var key = (pool.PerThousand, pool.Items.Length);
            var (rolls, items) = _frequencies.GetValueOrDefault(key);
            foreach (var item in pool.Items)
            {
                bool found = drops.Contains(item);
                if (found) items++;
                if (item.RequiredPath != Ascendancy.None)
                    yield return new(item.RequiredPath, pool.PerThousand, found);
            }
            _frequencies[key] = (rolls + 1, items);
        }
    }

    private readonly record struct Offer(Ascendancy Path, int Rate, bool Found);

    private struct Chance
    {
        public int Sources;
        public double Probability;
        public bool Found;

        public void Add(Offer offer)
        {
            Sources++;
            Probability += (1 - Probability) * offer.Rate / 1000;
            Found |= offer.Found;
        }
    }

    private sealed class Totals
    {
        public readonly double[] Expected = new double[Paths.Length + 1];
        private readonly int[] _found = new int[Paths.Length + 1];
        private readonly int[] _sources = new int[Paths.Length + 1];

        public void Record(Chance[] results)
        {
            for (int i = 1; i < results.Length; i++)
            {
                Expected[i] += results[i].Probability;
                if (results[i].Found) _found[i]++;
                _sources[i] += results[i].Sources;
            }
        }

        public string Report(Ascendancy path)
        {
            int i = (int)path;
            double p = Expected[i] / Count;
            Assert.InRange(Math.Abs(_found[i] - Expected[i]), 0, 5 * Math.Sqrt(Count * p * (1 - p)));
            return $"{_sources[i] / (double)Count:F2} / {p * 100:F2}% / {_found[i]}";
        }
    }
}
