using BossOfTheDungeons.Domain.Battles.Resolution;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class EnemyPolicyTests(ITestOutputHelper output)
{
    private enum Policy { Cycle, Random, Tactical }

    // Only the real game provides the opening snapshots. Alternative battles
    // can never change loot, the next room or the bot's view of an action.
    [Fact]
    public void CompareWholeFightsOnIdenticalFieldsBeforeTheFirstInput()
    {
        var totals = Enum.GetValues<Policy>().ToDictionary(p => p, _ => new Results());
        var species = new HashSet<EnemyKind>();
        int starts = 0;
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var (a, b) = BuildPairs.Tactical(kind, path);
                foreach (var plan in new[] { a.Plan, b.Plan })
                {
                    int seed = 40000 + starts++ % 4;
                    var game = new Expedition(kind, seed, Strategy.Tactical, plan, tactical: true)
                    {
                        IgnoreUniques = true,
                        Forge = new ForgeStrategy()
                    };
                    var source = game.Play(training: Training.Path);
                    if (source.State == CampaignState.Completed)
                        AtlasVoyages.Sail(source, new(), peril: true, refit: game.Refit);
                    var run = source.Restart();
                    foreach (var decision in source.History)
                    {
                        if (decision is Decision.Enter enter)
                        {
                            Compare(run.Scout(enter.Route));
                            if (run.Depth is 5 or 9 or 13) Compare(run.Scout(Route.Altar));
                        }
                        if (decision is Decision.Venture venture) Compare(run.Scout(venture)!);
                        Assert.True(run.Play(decision));
                    }

                    void Compare(Dungeon room)
                    {
                        species.UnionWith(room.Enemies.Select(e => e.Kind));
                        var initial = Battle.Begin(run.Hero, room);
                        foreach (var (policy, results) in totals)
                            Play(run.Hero, initial, seed, policy, results);
                        Assert.Equal(0, initial.Time);
                        Assert.All(initial.Enemies, enemy => Assert.Equal(0, enemy.TurnsTaken));
                    }
                }
            }

        Assert.Equal(48, starts);
        Assert.Equal(Enum.GetValues<EnemyKind>().Length, species.Count);
        foreach (var (policy, results) in totals)
        {
            Assert.Equal(totals[Policy.Tactical].Fights, results.Fights);
            Assert.InRange(results.ImmediateLosses, 0, results.Fights - results.Wins);
            output.WriteLine($"{policy} fights {results.Fights} hero wins {results.Wins} " +
                $"opening losses {results.ImmediateLosses} enemy actions {results.Actions}");
        }
        Assert.NotEqual(totals[Policy.Random].Wins, totals[Policy.Tactical].Wins);
    }

    private sealed class Results
    {
        public int Fights, Wins, ImmediateLosses, Actions;
    }

    private static void Play(Character hero, Battle initial, int seed, Policy policy, Results results)
    {
        var random = new RunRandom(seed);
        var stats = hero.Stats();
        var positions = initial.Enemies.Select(e => e.Step).ToArray();
        var phases = initial.Enemies.Select(e => e.Phase).ToArray();
        EnemyAction Select(Battle field, int index, Dice dice)
        {
            var legal = EnemyAction.Legal(hero, field, index).ToArray();
            if (policy == Policy.Random) return legal[dice.Next(legal.Length)];
            var enemy = field.Enemies[index];
            if (phases[index] != enemy.Phase)
            {
                phases[index] = enemy.Phase;
                positions[index] = 0;
            }
            var move = enemy.Pattern[positions[index]++ % enemy.Pattern.Length];
            // The old table does not know about energy, cooldowns or phase III.
            return legal.FirstOrDefault(a => a.Kind == move, new EnemyAction(Move.Strike));
        }

        Battle Advance(Battle state) => new TurnResolver(hero, stats, state,
            random.BattleEvent(StreamId.HeroAction, state.Room.Depth, 0, state.HeroActions))
            .Advance(random, policy == Policy.Tactical ? null : Select).Next;

        var battle = Advance(initial.Copy());
        results.Fights++;
        if (battle.Life == 0) results.ImmediateLosses++;
        while (!battle.Over)
        {
            var move = Expedition.Move(hero, battle, seed, Strategy.Tactical, interrupt: true, empower: true);
            battle = new Combat(hero, battle, seed).Preview(move)!.Next;
            if (move.Kind != ActionKind.Flask && !battle.Over) battle = Advance(battle);
        }
        if (battle.Won) results.Wins++;
        results.Actions += battle.Enemies.Sum(e => e.TurnsTaken);
    }
}
