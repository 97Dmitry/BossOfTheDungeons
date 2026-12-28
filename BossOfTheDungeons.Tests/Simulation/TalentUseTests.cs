namespace BossOfTheDungeons.Tests.Simulation;

public sealed class TalentUseTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    [InlineData(CharacterClassEnum.ShadowMage)]
    [InlineData(CharacterClassEnum.Rogue)]
    [InlineData(CharacterClassEnum.Thief)]
    [InlineData(CharacterClassEnum.Paladin)]
    [InlineData(CharacterClassEnum.Ranger)]
    public void MeasurePersonalPointsOnRecordedTurns(CharacterClassEnum kind)
    {
        var observed = new HashSet<Talent>();
        foreach (var path in Talents.Paths(kind))
        {
            var build = ClassBuilds.For(kind, path);
            var counts = build.Priorities.Where(t => Talents.Rule(t).Owner == kind).ToDictionary(t => t, _ => 0);
            foreach (int seed in Enumerable.Range(1500, 8))
            {
                var run = new Expedition(kind, seed, Strategy.Tactical, build).Play(training: Training.Schools);
                var used = new HashSet<Talent>();
                // Start with the most complete tree. Count at most once per point and run.
                for (int depth = run.Depth; depth >= 1 && used.Count < counts.Count; depth--)
                {
                    var review = new BattleReview(run, depth);
                    var purchased = build.Priorities.Take(review.Hero.Level).ToArray();
                    Assert.True(review.Hero.Learned.SetEquals(purchased));
                    foreach (var branch in Talents.Personal(kind))
                    {
                        var points = purchased.Where(t => branch.Nodes.Contains(t)).ToArray();
                        if (points.All(used.Contains)) continue;
                        MeasureBranch(review, purchased, points, used);
                    }
                }
                foreach (var point in used) counts[point]++;
                observed.UnionWith(used);
            }
            output.WriteLine($"{path}: " + string.Join(", ", counts.Select(pair => $"{pair.Key}={pair.Value}")));
            Assert.DoesNotContain(counts, pair => pair.Value == 0);
        }
        Assert.Empty(Talents.Personal(kind).SelectMany(b => b.Nodes).Except(observed));
    }

    // Rebuild just one branch on a private copy. Parents must precede children;
    // removing a parent from an otherwise full tree would create an illegal build.
    private static void MeasureBranch(BattleReview review, Talent[] purchased, Talent[] points, HashSet<Talent> used)
    {
        var hero = review.Hero;
        hero.Gold += hero.RefundCost;
        Assert.True(hero.Refund());
        foreach (var id in purchased.Except(points)) Assert.True(hero.Learn(id));
        Battle? Forecast(PlayedTurn turn) => new Combat(hero, turn.Before, review.Seed).Preview(turn.Command)?.Next;
        foreach (var point in points)
        {
            if (used.Contains(point))
            {
                Assert.True(hero.Learn(point));
                continue;
            }
            var stats = hero.Stats();
            var before = review.Turns.Select(Forecast).ToArray();
            Assert.True(hero.Learn(point));
            if (Changed(stats, hero.Stats()) || review.Turns.Where((turn, i) => Changed(before[i], Forecast(turn))).Any())
                used.Add(point);
        }
    }

    // Ignore marker fields (e.g. an explosive burn must actually detonate).
    private static bool Changed(HeroStats a, HeroStats b) =>
        (a.Life, a.Mana, a.Barrier, a.Defense, a.Strength, a.Dexterity, a.Intelligence, a.Power,
            a.HitBonus, a.DotBonus, a.CriticalChance, a.CriticalMultiplier) !=
        (b.Life, b.Mana, b.Barrier, b.Defense, b.Strength, b.Dexterity, b.Intelligence, b.Power,
            b.HitBonus, b.DotBonus, b.CriticalChance, b.CriticalMultiplier);

    private static bool Changed(Battle? a, Battle? b)
    {
        if (a == null || b == null) return a != b;
        if ((a.Life, a.Mana, a.Barrier, a.Charge, a.BuffTurns) !=
            (b.Life, b.Mana, b.Barrier, b.Charge, b.BuffTurns)) return true;
        static (Status, int, int, DamageType) Wound(Effect effect) =>
            (effect.Kind, effect.Power, effect.Turns, effect.Type);
        return a.Enemies.Zip(b.Enemies).Any(pair => pair.First.Health != pair.Second.Health ||
            !pair.First.Effects.Active.Select(Wound).SequenceEqual(pair.Second.Effects.Active.Select(Wound)));
    }
}
