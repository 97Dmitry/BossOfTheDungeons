using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class EssenceRateTests(ITestOutputHelper output)
{
    private const int Count = 10_000;

    [Fact]
    public void EverySourceHasTheSameChanceInTheHallsAndInBothStakes()
    {
        var totals = new Dictionary<(DamageType Type, int Depth), (int Rolls, int Hits)>();
        var known = new HashSet<SkillId>();
        foreach (int seed in Enumerable.Range(50000, Count))
        {
            var random = new RunRandom(seed);
            foreach (int depth in new[] { 9, 18 })
            {
                var room = Dungeon.Generate(random, depth, Route.Treasury);
                CountOffers(room, Essence.Roll(random, room));
            }
            foreach (var district in new[] { District.Foundry, District.Gardens, District.Observatory })
            {
                var room = AtlasRooms.Generate(random, 2, new(district, false), 1, 2, 0, known);
                var breach = AtlasRooms.Generate(random, 2, new(district, true), 1, 2, 0, known);
                var drops = room.Visit!.Prize.Essences;
                Assert.Equal(drops.ToArray(), breach.Visit!.Prize.Essences);
                CountOffers(room, drops);
            }
        }

        void CountOffers(Dungeon room, IReadOnlyList<DamageType> drops)
        {
            foreach (var enemy in room.Enemies)
            {
                if (Essence.From(room, enemy) is not { } source) continue;
                var key = (source.Type, room.Depth);
                var (rolls, hits) = totals.GetValueOrDefault(key);
                totals[key] = (rolls + 1, hits);
            }
            foreach (var material in drops)
            {
                var key = (material, room.Depth);
                var (rolls, hits) = totals[key];
                totals[key] = (rolls, hits + 1);
            }
        }

        Assert.Equal(15, totals.Count);
        foreach (var ((type, depth), (rolls, hits)) in totals.OrderBy(p => p.Key))
        {
            output.WriteLine($"Source {type} at {depth}: {hits}/{rolls}");
            Assert.InRange(hits, 0, rolls);
            if (depth > Dungeon.FinalDepth) Assert.Equal(Count, rolls);
            Check(hits, rolls, .25);
        }
    }

    [Fact]
    public void TheRankAndTheValueInsideItAreRolledWithTheAdvertisedWeights()
    {
        foreach (var (item, index, step) in new[] { (EssenceForgeTests.Blade, 0, 0), (EssenceForgeTests.Ring, 1, 2) })
        {
            var refine = EssencePlan.Create(item, index, DamageType.HolyDamage)!;
            var temper = EssencePlan.Create(item, index, null)!;
            foreach (var plan in new[] { refine, temper })
            {
                var results = Enumerable.Range(50000, Count)
                    .Select(seed => plan.Roll(new RunRandom(seed).For(StreamId.EssenceForge,
                        step: step + (plan.Temper ? 1 : 0))).Affixes[index]).ToArray();
                foreach (var band in plan.Bands)
                {
                    int size = band.Maximum - band.Minimum + 1;
                    var frequencies = Enumerable.Range(band.Minimum, size)
                        .Select(value => results.Count(m => m.Tier == band.Tier && m.Value == value)).ToArray();
                    int hits = frequencies.Sum();
                    output.WriteLine($"Forge {item.Type} {(plan.Temper ? "temper" : "refine")} {band.Tier}: " +
                        $"{hits}/{Count} ({string.Join('/', frequencies)})");
                    Check(hits, Count, band.Chance / 100.0);
                    if (size > 1) Assert.All(frequencies, n => Check(n, hits, 1.0 / size));
                }
                Assert.All(results, m => Assert.Contains(plan.Bands,
                    b => m.Tier == b.Tier && m.Value >= b.Minimum && m.Value <= b.Maximum));
            }
        }
    }

    private static void Check(int hits, int rolls, double probability) =>
        Assert.InRange(Math.Abs(hits - rolls * probability), 0, 5 * Math.Sqrt(rolls * probability * (1 - probability)));
}
