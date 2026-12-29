namespace BossOfTheDungeons.Tests.Simulation;

public sealed class AtlasComparisonTests(ITestOutputHelper output)
{
    internal sealed class Voyage
    {
        public int Attempts;
        public int Lost;
        public int Fights;
        public int Rounds;
        public int Gold;
        public int Shards;
        public int LostGear;
        public int LostEssences;
        public int[] Finished { get; } = new int[Atlas.LastRank];
        public int[] Defeats { get; } = new int[Enum.GetValues<District>().Length];
    }

    internal sealed class Pair
    {
        public int Fights;
        public int SafeWins;
        public int RiskWins;
        public int Saved;
        public int Lost;
        public int AtRisk;
        public int LostCargo;
    }

    [Fact]
    public void CompareStakesAndThreeCirclesFromIdenticalEchoVictories()
    {
        int first = 0, third = 0, frozen = 0;
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var (breach, refitted) = CompareCircles(kind, path);
                first += refitted.Finished[0];
                third += refitted.Finished[^1];
                frozen += breach.Finished[^1];
            }
        output.WriteLine($"Breach crowns: frozen third {frozen}, refitted first {first}, third {third}");
        Assert.True(third > frozen);
        Assert.True(5 * third < 4 * first);
    }

    private (Voyage Breach, Voyage Refitted) CompareCircles(CharacterClassEnum heroClass, Ascendancy path)
    {
        var patrol = new Voyage();
        var breach = new Voyage();
        var refitted = new Voyage();
        var pairs = Enumerable.Range(0, Atlas.LastRank).Select(_ => new Pair()).ToArray();
        int entrants = 0;
        foreach (int seed in Enumerable.Range(900, 16))
        {
            var game = new Expedition(heroClass, seed, Strategy.Tactical, ClassBuilds.For(heroClass, path));
            var run = game.Play(training: Training.Path);
            if (run.State != CampaignState.Completed) continue;
            entrants++;
            Sail(Copy(run), patrol, peril: false, pairs: pairs);
            Sail(Copy(run), breach, peril: true);
            Sail(run, refitted, peril: true, refit: game.Refit);
        }
        Assert.True(entrants > 0);
        output.WriteLine($"{path}: {entrants}/16 entered the Atlas");
        Report("Patrol", patrol);
        Report("Breach", breach);
        Report("Refitted", refitted);
        for (int i = 0; i < pairs.Length; i++)
        {
            var pair = pairs[i];
            output.WriteLine($"Rank {i + 1}: {pair.SafeWins} → {pair.RiskWins} / {pair.Fights} paired battles" +
                $" (+{pair.Saved} -{pair.Lost}), extra losses put {pair.LostCargo} of {pair.AtRisk} items at risk");
        }
        Assert.True(patrol.Finished[0] > 0, $"{path}: no patrol crown");
        Assert.True(pairs.Sum(p => p.Lost) > 0, $"{path}: the stake never cost a fight");
        Assert.True(refitted.Finished[^1] > 0, $"{path}: no third breach crown after refitting");
        return (breach, refitted);
    }

    [Theory]
    [InlineData(7100)]
    [InlineData(62000)]
    public void EveryPathCanClearThreeBreachesWithoutUniqueItemsOrRareSkills(int start)
    {
        var missing = new List<Ascendancy>();
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var totals = new Voyage();
                int entrants = 0;
                foreach (int seed in Enumerable.Range(start, 24))
                {
                    var game = new Expedition(kind, seed, Strategy.Tactical, ClassBuilds.For(kind, path))
                    {
                        IgnoreUniques = true
                    };
                    var run = game.Play(training: Training.Path);
                    if (run.State != CampaignState.Completed) continue;
                    entrants++;
                    Sail(run, totals, peril: true, refit: game.Refit);
                    Assert.DoesNotContain(run.History, d => d is Decision.SetSkill skill && Grimoire.All.Contains(skill.Skill));
                }
                Report($"{start} {path} without uniques or pages, {entrants}/24 entered", totals);
                if (totals.Finished[^1] == 0) missing.Add(path);
            }
        Assert.Empty(missing);
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior, Ascendancy.Guardian)]
    [InlineData(CharacterClassEnum.Thief, Ascendancy.Acrobat)]
    [InlineData(CharacterClassEnum.Rogue, Ascendancy.Corsair)]
    [InlineData(CharacterClassEnum.Paladin, Ascendancy.Cantor)]
    public void CompareTalentRefundsAfterTheSameEchoHistory(CharacterClassEnum kind, Ascendancy path)
    {
        var plan = ClassBuilds.For(kind, path);
        CompareRefunds(output, kind, plan, ClassBuilds.Shared(kind), 7200, 24, path.ToString());
    }

    internal static void CompareRefunds(ITestOutputHelper output, CharacterClassEnum kind, Build plan,
        Talent[] general, int first, int count, string label, bool forge = false, bool tactical = false)
    {
        var focused = new Voyage();
        var shared = new Voyage();
        int entrants = 0, gained = 0, lost = 0;
        foreach (int seed in Enumerable.Range(first, count))
        {
            Expedition Start() => new(kind, seed, Strategy.Tactical, plan, tactical)
            {
                IgnoreUniques = true,
                Forge = forge ? new ForgeStrategy() : null
            };
            var original = Start().Play(training: Training.Path);
            if (original.State != CampaignState.Completed) continue;
            entrants++;

            bool Finish(Talent[] priorities, Voyage totals)
            {
                var game = Start();
                var copy = game.Replay(original.History);
                Sail(copy, totals, peril: true, refit: game.Refit, retrain: run =>
                {
                    Assert.True(run.Play(new Decision.Refund()));
                    foreach (var id in priorities) Assert.True(run.Play(new Decision.Learn(id)));
                    Assert.Equal(0, run.Hero.Points);
                });
                return copy.Atlas!.Complete;
            }

            bool before = Finish(plan.Priorities, focused), after = Finish(general, shared);
            if (!before && after) gained++;
            if (before && !after) lost++;
        }
        output.WriteLine($"{label} refund: {entrants}/{count} entered, third crowns " +
            $"{focused.Finished[^1]} → {shared.Finished[^1]} (+{gained} -{lost})");
        Assert.True(entrants > 0);
        Assert.Equal(focused.Finished[^1] + gained - lost, shared.Finished[^1]);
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
                var variant = new Expedition(run.Hero.Class, run.Seed, Strategy.Tactical, plan);
                Sail(variant.Replay(run.History), voyages[i], peril: true, refit: variant.Refit, retrain: copy =>
                {
                    // Pay the same retraining fee in both arms; only the fourth point changes.
                    Assert.True(copy.Play(new Decision.RefundPath()));
                    foreach (var id in new[] { Discipline.Lingering, Discipline.Erosion, Discipline.FalseTrail,
                                 shroud ? Discipline.Shroud : Discipline.VenomBlade })
                        Assert.True(copy.Play(new Decision.Train(id)));
                    if (aura != Aura.None) Assert.True(copy.Play(new Decision.Attune(aura)));
                });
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
        Assert.True(voyages.Select(v => v.Finished[^1]).Distinct().Count() > 1);
    }

    internal static Campaign Copy(Campaign source)
    {
        var copy = source.Restart();
        foreach (var decision in source.History) Assert.True(copy.Play(decision));
        return copy;
    }

    private void Report(string label, Voyage voyage) =>
        output.WriteLine($"{label} 1/2/3: {string.Join('/', voyage.Finished)}. Trips {voyage.Attempts}," +
            $" lost {voyage.Lost}, battles {voyage.Fights}, rounds {voyage.Rounds}," +
            $" gold {voyage.Gold}, shards {voyage.Shards}, items lost {voyage.LostGear}");

    // Only refit at the refuge. Optional paired fights follow the frozen patrol branch.
    internal static void Sail(Campaign run, Voyage totals, bool peril, Pair[]? pairs = null,
        Action? refit = null, Action<Campaign>? retrain = null, int circles = Atlas.LastRank)
    {
        Assert.True(run.Play(new Decision.OpenAtlas()));
        var city = run.Atlas!;
        retrain?.Invoke(run);
        foreach (var skill in run.Hero.Skills)
            Assert.True(run.Play(new Decision.Shape(skill, Facets.For(skill).First)));

        for (int rank = 0; rank < circles; rank++)
        {
            foreach (var district in Enum.GetValues<District>())
            {
                for (int attempt = 1; ; attempt++)
                {
                    refit?.Invoke();
                    totals.Attempts++;
                    do
                    {
                        if (pairs != null) Compare(run, district, pairs[rank]);
                        Assert.True(run.Play(new Decision.Venture(district, peril)));
                        if (run.OpeningDefeat == null) AtlasCheckpoint.Finish(run);
                        else Assert.Equal(ReturnKind.Lost, city.LastReturn!.Kind);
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
                    totals.Defeats[(int)district]++;
                    totals.LostGear += trip.Cargo.Drops.Length;
                    totals.LostEssences += trip.Cargo.Essences.Length;
                    if (attempt == 4) return;
                }
            }
            Assert.Equal(rank + 1, city.Crowns);
            totals.Finished[rank]++;
        }
        Assert.Equal(circles == Atlas.LastRank, city.Complete);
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
