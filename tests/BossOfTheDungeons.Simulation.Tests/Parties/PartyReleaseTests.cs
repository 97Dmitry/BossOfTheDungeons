using static BossOfTheDungeons.Tests.Simulation.PartyRelease;
using static BossOfTheDungeons.Tests.Simulation.PartyTactics;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class PartyReleaseTests(ITestOutputHelper output)
{
    private static readonly District[][] Orders =
        (from first in Order[..3]
         from second in Order[..3]
         where first != second
         let third = Order[..3].Single(d => d != first && d != second)
         select new[] { first, second, third, District.Heart }).ToArray();

    private sealed record Series(int Team, int Seed, Dictionary<Arm, Result> Results, int[]? Trials);

    private static Series Compare(int team, int size, int seed)
    {
        var baseline = Start(team, size, seed);
        var results = Enum.GetValues<Arm>().ToDictionary(arm => arm, arm =>
            new PartyRelease(arm == Arm.Complete ? baseline : Start(team, size, seed), arm).Measure());

        int[]? trials = null;
        if (results[Arm.Complete].Won)
        {
            trials = Orders.Select(order =>
            {
                var copy = Start(team, size, seed);
                foreach (var decision in baseline.History)
                    Assert.True(copy.Play(decision.Seat, decision));
                return new PartyRelease(copy, Arm.Complete).Trial(order);
            }).ToArray();
        }
        return new(team, seed, results, trials);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void RefittingImprovesFirstCrownWinsAndSomePartiesReachTheThird(int size)
    {
        var cases = from team in Enumerable.Range(0, Teams.Length)
                    from seed in Enumerable.Range(First, Count)
                    select (team, seed);
        var series = cases.AsParallel().WithDegreeOfParallelism(Math.Min(4, Environment.ProcessorCount))
            .Select(c => Compare(c.team, size, c.seed)).ToArray();
        Assert.Equal(128, series.Length);
        var trials = series.Where(s => s.Trials != null).Select(s => s.Trials!).ToArray();
        Assert.NotEmpty(trials);
        for (int i = 0; i < Orders.Length; i++)
            output.WriteLine($"{size} {string.Join('/', Orders[i])} " +
                string.Join(' ', Enumerable.Range(1, 4).Select(n => trials.Count(t => t[i] >= n))));

        foreach (Arm arm in Enum.GetValues<Arm>())
        {
            var rows = series.Select(s => s.Results[arm]).ToArray();
            int first = rows.Count(r => r.Crowns > 0);
            int third = rows.Count(r => r.Won);
            var milestones = Milestones.Select((value, i) =>
                $"{value}={rows.Count(r => r.Living[i] > 0)}/{rows.Sum(r => r.Living[i])}");
            output.WriteLine($"{size} {arm} {string.Join(' ', milestones)} " +
                $"teams {string.Join('/', Enumerable.Range(0, Teams.Length).Select(i => series.Count(s => s.Team == i && s.Results[arm].Won)))} " +
                $"gifts {rows.Sum(r => r.Gifts)}/{rows.Sum(r => r.GiftValue)}/{rows.Sum(r => r.GiftGain)} " +
                $"fights {rows.Sum(r => r.SavedFights)} crowns {rows.Sum(r => r.RescuedCrowns)}");
            foreach (var item in Enum.GetValues<Rescue>())
            {
                var stock = rows.Select(r => r.Items[(int)item]).ToArray();
                output.WriteLine($"{size} {arm} {item} {stock.Sum(s => s.Offered)} {stock.Sum(s => s.Affordable)} " +
                    $"{stock.Sum(s => s.Bought)} {stock.Sum(s => s.Used)} {stock.Sum(s => s.Left)}");
            }
            var control = arm == Arm.NoGifts ? Arm.Complete : Arm.NoRescue;
            var pairs = series.Select(s => (A: s.Results[arm], B: s.Results[control])).ToArray();
            output.WriteLine($"{size} {arm} vs {control} " +
                $"fights +{pairs.Sum(p => Math.Max(p.A.Wins - p.B.Wins, 0))}/-{pairs.Sum(p => Math.Max(p.B.Wins - p.A.Wins, 0))} " +
                $"crowns +{pairs.Sum(p => Math.Max(p.A.Crowns - p.B.Crowns, 0))}/-{pairs.Sum(p => Math.Max(p.B.Crowns - p.A.Crowns, 0))} " +
                $"third +{pairs.Count(p => p.A.Won && !p.B.Won)}/-{pairs.Count(p => p.B.Won && !p.A.Won)}");

            if (arm == Arm.Complete)
            {
                int frozen = series.Count(s => s.Results[Arm.Frozen].Crowns > 0);
                Assert.True((first - frozen) * 100 >= 15 * series.Length);
                Assert.InRange(third, 1, first - 1);
            }
            if (arm == Arm.NoRescue)
            {
                Assert.All(rows, r => Assert.All(r.Items, item => Assert.Equal(0, item.Used + item.Bought)));
                var example = series.Where(s => s.Team == 1 && s.Results[arm].Won).MinBy(s => s.Seed);
                Assert.NotNull(example);
                output.WriteLine($"{size} without healer or tank: {example.Seed}");
            }
        }
    }
}
