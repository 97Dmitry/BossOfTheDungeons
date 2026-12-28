namespace BossOfTheDungeons.Tests.Simulation;

public sealed class AtlasComparisonTests(ITestOutputHelper output)
{
    private sealed class Voyage
    {
        public int Attempts;
        public int Lost;
        public int Fights;
        public int Rounds;
        public int Gold;
        public int Shards;
        public int LostGear;
        public int[] Finished { get; } = new int[Atlas.LastRank];
    }

    private sealed class Pair
    {
        public int Fights;
        public int SafeWins;
        public int RiskWins;
        public int Saved;
        public int Lost;
        public int AtRisk;
        public int LostCargo;
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    [InlineData(CharacterClassEnum.ShadowMage)]
    [InlineData(CharacterClassEnum.Rogue)]
    [InlineData(CharacterClassEnum.Thief)]
    [InlineData(CharacterClassEnum.Paladin)]
    [InlineData(CharacterClassEnum.Ranger)]
    public void CompareStakesAndThreeCirclesFromIdenticalEchoVictories(CharacterClassEnum heroClass)
    {
        foreach (var path in Talents.Paths(heroClass)) CompareCircles(heroClass, path);
    }

    private void CompareCircles(CharacterClassEnum heroClass, Ascendancy path)
    {
        var patrol = new Voyage();
        var breach = new Voyage();
        var pairs = Enumerable.Range(0, Atlas.LastRank).Select(_ => new Pair()).ToArray();
        int entrants = 0;
        foreach (int seed in Enumerable.Range(900, 16))
        {
            var game = new Expedition(heroClass, seed, Strategy.Tactical, ClassBuilds.For(heroClass, path));
            var run = game.Play(training: Training.Path);
            if (run.State != CampaignState.Completed) continue;
            entrants++;
            var other = Copy(run);
            Sail(run, patrol, peril: false, pairs: pairs);
            Sail(other, breach, peril: true);
        }
        Assert.True(entrants > 0);
        output.WriteLine($"{path}: {entrants}/16 entered the Atlas");
        Report("Patrol", patrol);
        Report("Breach", breach);
        for (int i = 0; i < pairs.Length; i++)
        {
            var pair = pairs[i];
            output.WriteLine($"Rank {i + 1}: {pair.SafeWins} → {pair.RiskWins} / {pair.Fights} paired battles" +
                $" (+{pair.Saved} -{pair.Lost}), extra losses put {pair.LostCargo} of {pair.AtRisk} items at risk");
        }
        Assert.True(patrol.Finished[0] > 0, $"{path}: no patrol crown");
        Assert.True(pairs.Sum(p => p.Lost) > 0, $"{path}: the stake never cost a fight");
    }

    [Fact]
    public void CompareTricksterBreachBuildsAfterTheSameEchoHistory()
    {
        var options = new (Aura Aura, bool Shroud)[]
        {
            (Aura.None, false), (Aura.Ward, false), (Aura.Resonance, false), (Aura.Miasma, false),
            (Aura.None, true), (Aura.Ward, true)
        };
        var voyages = options.Select(_ => new Voyage()).ToArray();
        int entrants = 0;
        foreach (int seed in Enumerable.Range(900, 16))
        {
            var plan = ClassBuilds.For(CharacterClassEnum.Shadow, Ascendancy.Trickster);
            var game = new Expedition(CharacterClassEnum.Shadow, seed, Strategy.Tactical, plan);
            var run = game.Play(training: Training.Path);
            if (run.State != CampaignState.Completed) continue;
            entrants++;
            for (int i = 0; i < options.Length; i++)
            {
                var (aura, shroud) = options[i];
                Sail(Copy(run), voyages[i], peril: true, aura, shroud);
            }
        }
        Assert.True(entrants > 0);
        output.WriteLine($"Trickster breach: {entrants}/16 entered the Atlas");
        for (int i = 0; i < options.Length; i++)
        {
            var (aura, shroud) = options[i];
            Report($"{aura} + {(shroud ? "Shroud" : "VenomBlade")}", voyages[i]);
        }
        Assert.Contains(voyages, v => v.Finished[^1] > 0);
    }

    private static Campaign Copy(Campaign source)
    {
        var copy = source.Restart();
        foreach (var decision in source.History) Assert.True(copy.Play(decision));
        return copy;
    }

    private void Report(string label, Voyage voyage) =>
        output.WriteLine($"{label} 1/2/3: {string.Join('/', voyage.Finished)}. Trips {voyage.Attempts}," +
            $" lost {voyage.Lost}, battles {voyage.Fights}, rounds {voyage.Rounds}," +
            $" gold {voyage.Gold}, shards {voyage.Shards}, items lost {voyage.LostGear}");

    // Freeze gear and skills for all three circles. Optional paired fights follow the patrol branch.
    private static void Sail(Campaign run, Voyage totals, bool peril, Aura aura = Aura.None,
        bool? shroud = null, Pair[]? pairs = null)
    {
        Assert.True(run.Play(new Decision.OpenAtlas()));
        var city = run.Atlas!;
        if (shroud.HasValue)
        {
            // Pay the same retraining fee in both arms; only the fourth point changes.
            Assert.Equal(Ascendancy.Trickster, run.Hero.Path);
            Assert.True(run.Play(new Decision.RefundPath()));
            foreach (var id in new[] { Discipline.Lingering, Discipline.Erosion, Discipline.FalseTrail,
                         shroud.Value ? Discipline.Shroud : Discipline.VenomBlade })
                Assert.True(run.Play(new Decision.Train(id)));
        }
        if (aura != Aura.None) Assert.True(run.Play(new Decision.Attune(aura)));
        foreach (var skill in run.Hero.Skills)
            Assert.True(run.Play(new Decision.Shape(skill, Facets.For(skill).First)));

        for (int rank = 0; rank < Atlas.LastRank; rank++)
        {
            foreach (var district in Enum.GetValues<District>())
            {
                for (int attempt = 1; ; attempt++)
                {
                    totals.Attempts++;
                    do
                    {
                        if (pairs != null) Compare(run, district, pairs[rank]);
                        Assert.True(run.Play(new Decision.Venture(district, peril)));
                        AtlasCheckpoint.Finish(run);
                        totals.Fights++;
                    } while (run.State == CampaignState.Crossroads);
                    var trip = city.LastReturn!;
                    totals.Rounds += trip.Rounds;
                    if (trip.Kind != ReturnKind.Lost)
                    {
                        totals.Gold += trip.Cargo.Gold;
                        totals.Shards += trip.Cargo.Shards;
                        break;
                    }
                    totals.Lost++;
                    totals.LostGear += trip.Cargo.Drops.Length;
                    if (attempt == 4) return;
                }
            }
            Assert.Equal(rank + 1, city.Crowns);
            totals.Finished[rank]++;
        }
        Assert.True(city.Complete);
    }

    // The counterfactual starts before choosing a stake, with the same mana pool, flasks and prior alarm.
    private static void Compare(Campaign run, District district, Pair pair)
    {
        bool Win(bool peril)
        {
            var room = run.Scout(new Decision.Venture(district, peril))!;
            var battle = Battle.Begin(run.Hero, room);
            while (!battle.Over)
            {
                var action = Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical, interrupt: true, empower: true);
                battle = new Combat(run.Hero, battle, run.Seed).Preview(action)!.Next;
            }
            return battle.Won;
        }

        bool patrol = Win(false), breach = Win(true);
        int cargo = run.Atlas!.Cargo.Drops.Length;
        pair.Fights++;
        pair.AtRisk += cargo;
        if (patrol) pair.SafeWins++;
        if (breach) pair.RiskWins++;
        if (!patrol && breach) pair.Saved++;
        if (patrol && !breach)
        {
            pair.Lost++;
            pair.LostCargo += cargo;
        }
    }
}
