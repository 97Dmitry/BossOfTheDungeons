namespace BossOfTheDungeons.Tests.Simulation;

public sealed class InitiativeComparisonTests(ITestOutputHelper output)
{
    private const int First = 40000;
    private const int Count = 4;

    [Fact]
    public void StartsOnTheFirstFourFloorsAllowAtLeastOneDecisionAtFullHealth()
    {
        int openings = 0;
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (int seed in Enumerable.Range(First, 32))
            {
                var hero = Campaign.Start("Дозор", kind, seed).Hero;
                for (int depth = 1; depth <= Dungeon.BossInterval; depth++)
                    foreach (var route in Dungeon.Routes(depth))
                    {
                        var room = Dungeon.Generate(new RunRandom(seed), depth, route, tactical: true);
                        var opening = Combat.Open(hero, Battle.Begin(hero, room), seed);
                        Assert.True(opening.Life > 0, $"{kind} / {seed} / {depth} / {route}");
                        Assert.True(opening.HeroReadiness >= Initiative.Threshold);
                        openings++;
                    }
            }
        Assert.Equal(2560, openings);
    }

    [Fact]
    public void CompareBothBuildsOfEveryPathUsingOnlyTheHerosOwnPreview()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var totals = new Totals(output);
            var crowns = new AtlasComparisonTests.Voyage();
            foreach (var path in Talents.Paths(kind))
            {
                var (a, b) = BuildPairs.Tactical(kind, path);
                foreach (var tactic in new[] { a, b })
                    foreach (int seed in Enumerable.Range(First, Count))
                    {
                        var game = new Expedition(kind, seed, Strategy.Tactical, tactic.Plan, tactical: true)
                        {
                            IgnoreUniques = true,
                            Forge = new ForgeStrategy()
                        };
                        var run = game.Play(training: Training.Path);
                        if (run.Cleared >= Dungeon.CampaignDepth) totals.Campaign++;
                        if (run.State == CampaignState.Completed)
                        {
                            totals.Echo++;
                            AtlasComparisonTests.Sail(run, crowns, peril: true, refit: game.Refit);
                        }
                        else Assert.Equal(CampaignState.Fallen, run.State);
                        totals.Replay(run, tactic);
                    }
            }
            Assert.Equal(6 * Count, totals.Starts);
            Assert.Equal(totals.Starts - totals.Echo + crowns.Lost, totals.Lost);
            output.WriteLine($"{kind}: runs {totals.Starts}, 16/24 {totals.Campaign}/{totals.Echo}, " +
                $"crowns {string.Join('/', crowns.Finished)}, trips lost {crowns.Lost}, " +
                $"fights {totals.Fights}, hero first {totals.FirstMoves}, opening losses {totals.OpeningLosses}, " +
                $"hero/enemy actions {totals.HeroActions}/{totals.EnemyActions}, time {totals.Time}, " +
                $"ailments dealt/taken {totals.Dealt}/{totals.Taken}, waves {totals.Waves}, collapses {totals.Collapses}");
        }
    }

    // Reconstruct committed results after the bot has chosen all its commands.
    private sealed class Totals(ITestOutputHelper log)
    {
        public int Starts, Campaign, Echo, Fights, Lost, FirstMoves, OpeningLosses;
        public int HeroActions, EnemyActions, Time, Dealt, Taken, Waves, Collapses;

        public void Replay(Campaign source, Tactic tactic)
        {
            Starts++;
            var run = source.Restart();
            Assert.True(run.Tactical);
            int turns = HeroActions;
            foreach (var choice in source.History)
            {
                Assert.True(run.Play(choice));
                if (choice is Decision.Enter or Decision.Venture)
                {
                    var opening = run.Battle ?? run.OpeningDefeat!;
                    Fights++;
                    CountEvents(opening.OpeningEvents);
                    if (opening.Over)
                    {
                        OpeningLosses++;
                        log.WriteLine($"Opening defeat: {source.Hero.Class} / {tactic.Key} / {source.Seed} / " +
                            $"depth {opening.Room.Depth}, {opening.Room.Route}, " +
                            $"{string.Join('/', opening.Enemies.Select(e => e.Kind))}");
                        End(opening);
                    }
                    else if (opening.Enemies.All(e => e.TurnsTaken == 0)) FirstMoves++;
                }
                else if (choice is Decision.Act)
                {
                    var turn = run.LastTurn!;
                    CountEvents(turn.Events);
                    if (turn.Next.Over) End(turn.Next);
                }
            }
            Assert.Equal(source.Turns, HeroActions - turns);
            Assert.Equal(source.State, run.State);
            Assert.Equal(source.Cleared, run.Cleared);
        }

        private void End(Battle battle)
        {
            if (!battle.Won) Lost++;
            Time += battle.Time;
            Assert.InRange(battle.Time, 1, Battle.RoundLimit * Initiative.Tick);
            Assert.InRange(battle.HeroActions, 0, Initiative.MaxActions);
            HeroActions += battle.HeroActions;
            EnemyActions += battle.Enemies.Sum(enemy => enemy.TurnsTaken);
        }

        private void CountEvents(IReadOnlyList<BattleEvent> events)
        {
            foreach (var e in events)
                switch (e.Kind)
                {
                    case EventKind.Ailment: Dealt += e.Amount; break;
                    case EventKind.WoundDamage: Taken += e.Amount; break;
                    case EventKind.Wave or EventKind.WaveStopped: Waves++; break;
                    case EventKind.Collapse: Collapses++; break;
                }
        }
    }
}
