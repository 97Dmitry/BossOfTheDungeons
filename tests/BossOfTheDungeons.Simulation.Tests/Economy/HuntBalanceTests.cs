namespace BossOfTheDungeons.Tests.Simulation;

public sealed class HuntBalanceTests(ITestOutputHelper output)
{
    [Fact]
    public void EveryHuntHasAStartingBuildThatCanWinBothRoutes()
    {
        var samples = new Dictionary<(int Depth, EnemyKind Kind), Pair>();
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
                foreach (int seed in Enumerable.Range(2200, 24))
                {
                    // The next camp always comes from the original run, even if a trial loses.
                    var journey = new Expedition(kind, seed, Strategy.Tactical, ClassBuilds.For(kind, path))
                        .Play(training: Training.Path);
                    var run = journey.Restart();
                    foreach (var decision in journey.History)
                    {
                        if (decision is Decision.Enter && Dungeon.Routes(run.Depth).Contains(Route.Altar) &&
                            run.Scout(Route.Altar) is { Hunt: { } hunt } room)
                        {
                            var key = (run.Depth, hunt.Kind);
                            if (!samples.TryGetValue(key, out var pair)) samples.Add(key, pair = new());
                            var shelter = EncounterTrial.Play(run.Hero, run.Scout(Route.Shelter), seed);
                            var altar = EncounterTrial.Play(run.Hero, room, seed);
                            var unprotected = room with
                            {
                                Enemies = room.Enemies.Select(e => e with { Catalyst = Catalyst.None }).ToArray()
                            };
                            pair.Add(shelter, altar, EncounterTrial.Play(run.Hero, unprotected, seed));
                        }
                        Assert.True(run.Play(decision));
                    }
                    Assert.Equal(journey.Cleared, run.Cleared);
                }

        Assert.Equal(18, samples.Count);
        foreach (var ((depth, kind), pair) in samples.OrderBy(x => x.Key))
        {
            output.WriteLine($"{depth} {kind}: {pair}");
            Assert.True(pair.Common > 0, $"{depth} {kind}: never won both routes");
        }
    }

    private sealed class Pair
    {
        private int _count, _safe, _hunt, _without, _safeFlasks, _huntFlasks, _safeRounds, _huntRounds;
        private double _safeLife, _huntLife;
        public int Common { get; private set; }

        public void Add(EncounterTrial safe, EncounterTrial hunt, EncounterTrial without)
        {
            _count++;
            if (safe.Won) _safe++;
            if (hunt.Won) _hunt++;
            if (without.Won) _without++;
            if (!safe.Won || !hunt.Won) return;
            Common++;
            _safeLife += safe.Life;
            _huntLife += hunt.Life;
            _safeFlasks += safe.Flasks;
            _huntFlasks += hunt.Flasks;
            _safeRounds += safe.Rounds;
            _huntRounds += hunt.Rounds;
        }

        public override string ToString() =>
            $"victories {_safe}→{_hunt}/{_count}, without aura {_without}, both {Common}, " +
            $"life {_safeLife / Common:F1}→{_huntLife / Common:F1}, " +
            $"flasks {_safeFlasks}→{_huntFlasks}, turns {_safeRounds}→{_huntRounds}";
    }
}
