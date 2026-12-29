using static BossOfTheDungeons.Tests.Simulation.AtlasComparisonTests;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class AtlasTrialComparisonTests(ITestOutputHelper output)
{
    private sealed class Series(District[] order, bool trial)
    {
        public int Wins;
        public int Drinks;
        public int Stolen;
        public int LostItems;
        public int LostGold;
        public int LostShards;
        public int Fights;
        public int[] Losses { get; } = new int[4];
        public int[] Victories { get; } = new int[Enum.GetValues<CharacterClassEnum>().Length];

        public void Add(Series other)
        {
            Fights += other.Fights;
            Drinks += other.Drinks;
            Stolen += other.Stolen;
            LostItems += other.LostItems;
            LostGold += other.LostGold;
            LostShards += other.LostShards;
            Wins += other.Wins;
            for (int i = 0; i < Losses.Length; i++) Losses[i] += other.Losses[i];
            for (int i = 0; i < Victories.Length; i++) Victories[i] += other.Victories[i];
        }

        public void Play(Campaign run)
        {
            foreach (var district in order)
            {
                do
                {
                    Assert.True(run.Play(trial ? new Decision.Trial(district) : new Decision.Venture(district, true)));
                    Fights++;
                    Stolen += (run.Battle ?? run.OpeningDefeat!).OpeningEvents.Count(e => e.Kind == EventKind.TrialFlask);
                    while (run.Battle is { } battle)
                    {
                        var move = Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical, interrupt: true, empower: true);
                        Assert.True(run.Play(new Decision.Act(move)));
                        if (move.Kind == ActionKind.Flask) Drinks++;
                        Stolen += run.LastTurn!.Events.Count(e => e.Kind == EventKind.TrialFlask);
                    }
                } while (!trial && run.State == CampaignState.Crossroads);
                if (run.Atlas!.LastReturn is { Kind: ReturnKind.Lost } lost)
                {
                    LostItems += lost.Cargo.Drops.Length;
                    LostGold += lost.Cargo.Gold;
                    LostShards += lost.Cargo.Shards;
                    Losses[(int)district]++;
                    return;
                }
            }
            Assert.Equal(trial ? ReturnKind.TrialWon : ReturnKind.Crowned, run.Atlas!.LastReturn!.Kind);
            Wins++;
            Victories[(int)run.Hero.Class]++;
        }

        public override string ToString() =>
            $"{(trial ? string.Join('/', order) : "Circle")} | {Wins} | {Fights} | {Drinks} + {Stolen} | " +
            $"{LostItems} {LostGold} {LostShards} | {string.Join('/', Losses)} | {string.Join('/', Victories)}";
    }

    private sealed class Hunt
    {
        public int Fights;
        public int Wins;
        public int Gold;
        public int Shards;
        public int Upgrades;

        public void Add(Hunt other)
        {
            Fights += other.Fights;
            Wins += other.Wins;
            Gold += other.Gold;
            Shards += other.Shards;
            Upgrades += other.Upgrades;
        }

        public void Extract(Campaign run, Expedition original, Decision order)
        {
            Fights++;
            Assert.True(run.Play(order));
            if (run.Battle != null) AtlasCheckpoint.Finish(run);
            if (run.State == CampaignState.Crossroads) Assert.True(run.Play(new Decision.Extract()));
            var trip = run.Atlas!.LastReturn!;
            if (trip.Kind == ReturnKind.Lost) return;
            Assert.Equal(ReturnKind.Extracted, trip.Kind);
            Wins++;
            Gold += trip.Cargo.Gold;
            Shards += trip.Cargo.Shards;
            // Each drop must improve the original outfit on its own, in at least one legal slot.
            var gear = run.Hero.Inventory;
            double current = original.Value(gear.Equipped.Values);
            Upgrades += trip.Cargo.Drops.Count(item => item.Unique == UniqueId.None &&
                Inventory.Slots(item).Any(slot => original.Value(gear.Preview(item, slot)) > current + .01));
        }

        public override string ToString() => $"{Wins}/{Fights} | {Gold} | {Shards} | {Upgrades}";
    }

    private sealed class Batch
    {
        private static readonly District[] Districts = AtlasSample.Order[..3];
        public readonly Series Ordinary = new(AtlasSample.Order, trial: false);
        public readonly Series[] Trials = (from first in Districts
                                           from second in Districts
                                           where first != second
                                           let third = Districts.Single(d => d != first && d != second)
                                           select new Series([first, second, third, District.Heart], trial: true)).ToArray();
        public readonly Dictionary<District, (Hunt District, Hunt Trial)> Hunts =
            Districts.ToDictionary(d => d, _ => (new Hunt(), new Hunt()));
        public int Starts;
        public int Echo;
        public int Entrants;

        public void Play(AtlasSample sample)
        {
            Starts++;
            var game = sample.Start();
            var run = game.Play(training: Training.Path);
            if (run.State != CampaignState.Completed) return;
            Echo++;
            Sail(run, new Voyage(), peril: true, refit: game.Refit);
            if (!run.Atlas!.Complete) return;
            Entrants++;
            Ordinary.Play(Copy(run));
            foreach (var trial in Trials) trial.Play(Copy(run));
            foreach (var (district, pair) in Hunts)
            {
                pair.District.Extract(Copy(run), game, new Decision.Venture(district, true));
                pair.Trial.Extract(Copy(run), game, new Decision.Trial(district));
            }
        }

        public void Add(Batch other)
        {
            Starts += other.Starts;
            Echo += other.Echo;
            Entrants += other.Entrants;
            Ordinary.Add(other.Ordinary);
            for (int i = 0; i < Trials.Length; i++) Trials[i].Add(other.Trials[i]);
            foreach (var (district, pair) in Hunts)
            {
                pair.District.Add(other.Hunts[district].District);
                pair.Trial.Add(other.Hunts[district].Trial);
            }
        }
    }

    [Fact]
    public void CompareAllSixOrdersAndSingleFightExtractionsAfterTheSameThirdCrown()
    {
        // Each worker owns a complete set of counters. Merge in seed order.
        var samples = AtlasSample.All(AtlasSample.TrialFirst, AtlasSample.TrialCount)
            .GroupBy(s => s.Seed).ToArray();
        var batches = samples.Select(_ => new Batch()).ToArray();
        Parallel.For(0, batches.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            foreach (var sample in samples[i]) batches[i].Play(sample);
        });
        var totals = new Batch();
        foreach (var batch in batches) totals.Add(batch);
        var ordinary = totals.Ordinary;
        var trials = totals.Trials;
        var hunts = totals.Hunts;
        int starts = totals.Starts, echo = totals.Echo, entrants = totals.Entrants;
        // Preselected before the control seeds: Foundry, Gardens, Observatory, Heart.
        var control = trials[0];
        output.WriteLine($"Starts {starts}, Echo {echo}, third crowns {entrants}");
        output.WriteLine($"Order | Wins | Fights | Drinks + stolen | Lost items gold shards | Losses FGOH | Wins by class");
        foreach (var series in trials.Prepend(ordinary))
        {
            output.WriteLine(series.ToString());
            Assert.Equal(entrants, series.Wins + series.Losses.Sum());
        }
        foreach (var (district, pair) in hunts)
        {
            output.WriteLine($"{district} | W/F gold shards upgrades | {pair.District} | {pair.Trial}");
            Assert.Equal(entrants, pair.Trial.Fights);
            Assert.Equal(entrants, pair.District.Fights);
        }
        Assert.Equal(48 * AtlasSample.TrialCount, starts);
        Assert.Equal(6, trials.Length);
        Assert.True(control.Wins > 0 && 4 * control.Wins <= 3 * ordinary.Wins, $"Trial {control.Wins}, circle {ordinary.Wins}");
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            Assert.True(trials.Any(t => t.Victories[(int)kind] > 0), $"No {kind} won a trial.");
        Assert.Contains(hunts.Values, p => p.Trial.Gold <= p.District.Gold ||
            p.Trial.Shards <= p.District.Shards || p.Trial.Upgrades <= p.District.Upgrades);
    }
}
