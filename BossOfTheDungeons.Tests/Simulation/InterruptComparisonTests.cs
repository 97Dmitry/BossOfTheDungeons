namespace BossOfTheDungeons.Tests.Simulation;

public sealed class InterruptComparisonTests(ITestOutputHelper output)
{
    private enum Policy { Never, First, Timed }

    private sealed class Totals
    {
        public int Starts, Attempts, Cancelled, Waves, Wins, Short, Saved, Lost;
        public string? SavedExample, ShortExample;
    }

    // Fix the rules before comparing outcomes. Both policies can see energy and the
    // current wave clock. Neither asks for a future move, a choice weight or an AI roll.
    private static Command Choose(Character hero, Battle battle, int seed, Policy policy)
    {
        var move = Expedition.Move(hero, battle, seed, Strategy.Tactical,
            interrupt: policy == Policy.Timed, empower: true);
        if (policy != Policy.First || battle.InterruptSpent || move.Kind == ActionKind.Flask) return move;
        var combat = new Combat(hero, battle, seed);
        var target = move.TargetsEnemy() ? move.Target : Enumerable.Range(0, battle.Enemies.Count)
            .First(i => battle.Enemies[i].Alive);
        var mark = Command.Interrupt(move.Skill, target);
        if (combat.Blocked(mark) == null) return mark;
        var basic = Command.Interrupt(SkillId.Basic, target);
        return combat.Blocked(basic) == null ? basic : move;
    }

    [Fact]
    public void CompareThreePoliciesFromTheSameGuardianAndBreachOpenings()
    {
        var results = new SortedDictionary<string, Totals[]>();
        // The Keeper/Kiln and Widow/Ringer pairing occurs on just one of the
        // eight seeds. Select additional openings by roster alone, keeping both gates.
        var extra = Enumerable.Range(40008, 100).Where(seed =>
            Dungeon.Generate(new RunRandom(seed), 24, Route.Boss).Enemies[0].Kind == EnemyKind.Widow).Take(4).ToArray();
        output.WriteLine($"Supplement: {string.Join(',', extra)}");
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var (a, b) = BuildPairs.Tactical(kind, path);
                foreach (var tactic in new[] { a, b })
                    foreach (int seed in Enumerable.Range(40000, 8).Concat(extra))
                    {
                        var game = new Expedition(kind, seed, Strategy.Tactical, tactic.Plan, tactical: true)
                        {
                            IgnoreUniques = true,
                            Forge = new ForgeStrategy()
                        };
                        var run = game.Play(training: Training.Path);
                        bool supplement = seed >= 40008;
                        if (supplement && run.Depth < 20) continue;
                        if (!supplement && run.State == CampaignState.Completed)
                            AtlasComparisonTests.Sail(run, new(), peril: true, refit: game.Refit);
                        var copy = run.Restart();
                        foreach (var decision in run.History)
                        {
                            Assert.True(copy.Play(decision));
                            if (decision is not (Decision.Enter or Decision.Venture)) continue;
                            var opening = copy.Battle ?? copy.OpeningDefeat!;
                            if (opening.Room.Route != Route.Boss || opening.Room.Depth < 16) continue;
                            string name = string.Join('/', opening.Enemies.Select(e => e.Kind).Order());
                            if (supplement && !opening.Room.TwinGate) continue;
                            if (supplement) name += "-extra";
                            if (!results.TryGetValue(name, out var group))
                                results[name] = group = [new(), new(), new()];
                            string example = $"{kind}/{tactic.Key}/{seed}/{opening.Room.Depth}";
                            bool Win(Policy policy) => Fight(copy.Hero, opening, seed, policy, group[(int)policy], example);
                            Win(Policy.Never);
                            bool first = Win(Policy.First);
                            bool timed = Win(Policy.Timed);
                            if (timed && !first)
                            {
                                group[(int)Policy.Timed].Saved++;
                                group[(int)Policy.Timed].SavedExample ??= example;
                            }
                            if (!timed && first) group[(int)Policy.Timed].Lost++;
                        }
                    }
            }

        Assert.Equal(11, results.Keys.Count(k => !k.EndsWith("-extra", StringComparison.Ordinal)));
        Assert.Equal(2, results.Keys.Count(k => k.EndsWith("-extra", StringComparison.Ordinal)));
        foreach (var (name, group) in results)
        {
            Assert.Equal(0, group[0].Attempts);
            Assert.Equal(group[1].Wins + group[2].Saved - group[2].Lost, group[2].Wins);
            foreach (var totals in group)
            {
                Assert.Equal(group[0].Starts, totals.Starts);
                Assert.InRange(totals.Cancelled, 0, totals.Attempts);
                Assert.InRange(totals.Attempts, 0, totals.Starts);
                Assert.InRange(totals.Waves, 0, totals.Cancelled);
                output.WriteLine($"{name} starts {totals.Starts} marks {totals.Attempts} hits {totals.Cancelled} " +
                    $"waste {totals.Attempts - totals.Cancelled} waves {totals.Waves} wins {totals.Wins} " +
                    $"short {totals.Short} changes +{totals.Saved} -{totals.Lost} " +
                    $"sample {totals.ShortExample} saved {totals.SavedExample}");
            }
        }
        Assert.Contains(results.Values, g => g[1].Cancelled > 0);
        Assert.Contains(results.Values, g => g[2].Attempts > 0);
    }

    private static bool Fight(Character hero, Battle opening, int seed, Policy policy, Totals totals, string example)
    {
        totals.Starts++;
        var battle = opening;
        while (!battle.Over)
        {
            var move = Choose(hero, battle, seed, policy);
            var outcome = new Combat(hero, battle, seed).Commit(move)!;
            totals.Cancelled += outcome.Events.Count(e => e.Kind == EventKind.Interrupted);
            if (move.Kind != ActionKind.Guard)
                totals.Waves += outcome.Events.Count(e => e.Kind == EventKind.WaveStopped);
            battle = outcome.Next;
            if (move.Kind != ActionKind.Interrupt) continue;
            totals.Attempts++;
            // Diagnostic only. Restore two mana at the very next input without rewinding the fight.
            if (battle.Over || battle.Mana + Battle.InterruptCost > hero.Stats().Mana) continue;
            var refund = battle with { Mana = battle.Mana + Battle.InterruptCost };
            var desired = Expedition.Move(hero, refund, seed, Strategy.Tactical, empower: true);
            if (!desired.TargetsEnemy() || new Combat(hero, battle, seed).Blocked(desired) == null) continue;
            totals.Short++;
            totals.ShortExample ??= $"{example}/{battle.HeroActions}/{battle.Mana}/{desired.Skill}";
        }
        if (battle.Won) totals.Wins++;
        return battle.Won;
    }
}
