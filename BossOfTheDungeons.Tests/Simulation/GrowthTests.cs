namespace BossOfTheDungeons.Tests.Simulation;

public sealed class GrowthTests(ITestOutputHelper output)
{
    private const int Start = 2500, Count = 64;

    [Fact]
    public void WhichInvestmentsCarryTheWarriorIntoEcho()
    {
        const CharacterClassEnum kind = CharacterClassEnum.Warrior;
        var build = ClassBuilds.For(kind, Ascendancy.Berserker);
        var full = Run(kind, build, "trained");
        var frozen = Run(kind, build, "gear after gate 8", lastGear: 9);
        var untrained = Run(kind, build with { Path = Ascendancy.None }, "no subclass");
        var starter = Run(kind, build with { Priorities = build.Priorities[..5] }, "five points");
        var basic = Run(kind, build with { Path = Ascendancy.None, Priorities = [], Links = [] }, "only gear");
        Assert.Equal(full[8], frozen[8]);
        Assert.Equal(full[4], untrained[4]);
        Assert.True(full[24] > frozen[24]);
        Assert.True(full[24] > basic[24]);
        Assert.True(full[24] > starter[24] || full[24] > untrained[24]);
    }

    [Fact]
    public void CompareTheOccultistsOpeningAndOneForkInReachedFights()
    {
        const CharacterClassEnum kind = CharacterClassEnum.Mage;
        var build = ClassBuilds.For(kind, Ascendancy.Occultist);
        var earlyFire = build with
        {
            Priorities = [.. build.Priorities[1..5], build.Priorities[0], .. build.Priorities[5..]]
        };
        Run(kind, earlyFire, "fire before vigor");
        Run(kind, build with { Priorities = ClassBuilds.Shared(kind) }, "shared");
        var trials = new Dictionary<string, Fork>();
        var full = Run(kind, build, "vigor before fire", inspect: source =>
        {
            // Replace only the fork, retaining the same legal prerequisites, points,
            // equipment, health fraction and room. No trial rewards carry forward.
            var copy = source.Restart();
            foreach (var choice in source.History)
            {
                if (choice is Decision.Enter enter && copy.Depth > Dungeon.BossInterval)
                {
                    var hero = copy.Hero;
                    var room = copy.Scout(enter.Route);
                    var label = room.Route == Route.Boss
                        ? room.TwinGate ? "pairs" : "solo"
                        : copy.EnteredEcho ? "echo groups" : "campaign groups";
                    if (!trials.TryGetValue(label, out var trial)) trials.Add(label, trial = new());
                    var points = build.Priorities.Take(hero.Level).ToArray();
                    Assert.True(hero.Learned.SetEquals(points));
                    var chaos = EncounterTrial.Play(hero, room, source.Seed);
                    Relearn(hero, points.Select(t => t == Talent.FireTrail ? Talent.FireWick : t));
                    var fire = EncounterTrial.Play(hero, room, source.Seed);
                    Relearn(hero, points);
                    trial.Add(fire, chaos);
                }
                Assert.True(copy.Play(choice));
            }
        });
        Assert.True(full[Dungeon.FinalDepth] > 0);
        foreach (var (label, trial) in trials) output.WriteLine($"{label}: {trial}");
        Assert.Equal(4, trials.Count);
        // Conversion should have a use and a cost. Short fights can end before
        // wounds tick; measure their share on the durable guardians instead.
        Assert.True(trials["campaign groups"].Faster > trials["campaign groups"].Slower);
        Assert.True(trials["pairs"].Slower > trials["pairs"].Faster);
        foreach (var stage in new[] { "solo", "pairs" })
        {
            var trial = trials[stage];
            Assert.True(trial.Wounds * 2 > trial.Damage);
        }
    }

    private int[] Run(CharacterClassEnum kind, Build build, string label, int lastGear = Dungeon.FinalDepth,
        Action<Campaign>? inspect = null)
    {
        var clears = new int[Dungeon.FinalDepth + 1];
        int gateTurns = 0, gateFlasks = 0;
        double gateLife = 0;
        foreach (int seed in Enumerable.Range(Start, Count))
        {
            var run = new Expedition(kind, seed, Strategy.Tactical, build)
            {
                LastGearFloor = lastGear,
                IgnoreUniques = true
            }.Play(training: Training.Path);
            for (int i = 1; i <= run.Cleared; i++) clears[i]++;
            Assert.DoesNotContain(run.Hero.Inventory.Equipped.Values, item => item.Unique != UniqueId.None);
            if (run.Cleared >= Dungeon.BossInterval)
            {
                var gate = new BattleReview(run, Dungeon.BossInterval);
                var end = gate.Turns[^1].Result.Next;
                gateTurns += end.Round;
                gateFlasks += gate.Turns.Count(t => t.Command.Kind == ActionKind.Flask);
                gateLife += 100.0 * end.Life / gate.Hero.Stats().Life;
            }
            inspect?.Invoke(run);
        }
        output.WriteLine($"{label}: {clears[4]}/{clears[8]}/{clears[12]}/{clears[16]}/{clears[20]}/{clears[24]} " +
            $"gate {gateTurns} turns, {gateFlasks} flasks, {gateLife / clears[4]:F1}% life");
        return clears;
    }

    private static void Relearn(Character hero, IEnumerable<Talent> talents)
    {
        hero.Gold += hero.RefundCost;
        Assert.True(hero.Refund());
        foreach (var talent in talents) Assert.True(hero.Learn(talent));
    }

    private sealed class Fork
    {
        private int _count, _fire, _chaos, _both, _fireTurns, _chaosTurns, _fireWounds, _fireDamage;
        public int Faster { get; private set; }
        public int Slower { get; private set; }
        public int Wounds { get; private set; }
        public int Damage { get; private set; }

        public void Add(EncounterTrial fire, EncounterTrial chaos)
        {
            _count++;
            if (fire.Won) _fire++;
            if (chaos.Won) _chaos++;
            if (!fire.Won || !chaos.Won) return;
            _both++;
            if (chaos.Rounds < fire.Rounds) Faster++;
            if (chaos.Rounds > fire.Rounds) Slower++;
            _fireTurns += fire.Rounds;
            _chaosTurns += chaos.Rounds;
            _fireWounds += fire.Wounds;
            _fireDamage += fire.Damage;
            Wounds += chaos.Wounds;
            Damage += chaos.Damage;
        }

        public override string ToString() =>
            $"won {_fire}→{_chaos}/{_count}, turns {_fireTurns}→{_chaosTurns}/{_both}, " +
            $"faster {Faster}, slower {Slower}, wounds {100.0 * _fireWounds / _fireDamage:F1}→{100.0 * Wounds / Damage:F1}%";
    }
}
