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
    public void EveryPurchasedTalentContributesToARecordedFight(CharacterClassEnum kind)
    {
        var observed = new HashSet<Talent>();
        foreach (var path in Talents.Paths(kind))
        {
            var build = ClassBuilds.For(kind, path);
            var counts = build.Priorities.ToDictionary(t => t, _ => 0);
            foreach (int seed in Enumerable.Range(1500, 8))
            {
                var run = new Expedition(kind, seed, Strategy.Tactical, build).Play(training: Training.Path);
                var used = new HashSet<Talent>();
                // Start with the most complete tree. Count at most once per point and run.
                for (int depth = run.Depth; depth >= 1 && used.Count < counts.Count; depth--)
                {
                    var review = new BattleReview(run, depth);
                    var purchased = build.Priorities.Take(review.Hero.Level).ToArray();
                    Assert.True(review.Hero.Learned.SetEquals(purchased));
                    var stats = review.Hero.Stats();
                    foreach (var point in purchased)
                        if (!used.Contains(point) && Contributes(review, stats, point)) used.Add(point);
                }
                foreach (var point in used) counts[point]++;
                observed.UnionWith(used);
            }
            output.WriteLine($"{path}: " + string.Join(", ", counts.Select(pair => $"{pair.Key}={pair.Value}")));
            Assert.DoesNotContain(counts, pair => pair.Value == 0);
        }
        Assert.Contains(Talent.Vigor, observed);
    }

    // Isolate one effect on a calculation-only copy. A parent can depend on a later
    // source (e.g. Barb boosts the bleed supplied by RedFangs in the same branch).
    private static bool Contributes(BattleReview review, HeroStats stats, Talent point)
    {
        var without = review.Hero.PreviewTalents(review.Hero.Learned.Where(t => t != point));
        return Changed(stats, without.Stats()) || review.Turns.Any(turn =>
            Changed(turn.Result.Next, new Combat(without, turn.Before, review.Seed).Commit(turn.Command)?.Next));
    }

    // Ignore marker fields (e.g. an explosive burn must actually detonate).
    private static bool Changed(HeroStats a, HeroStats b) =>
        (a.Life, a.Mana, a.Barrier, a.Defense, a.Strength, a.Dexterity, a.Intelligence, a.Power,
            a.HitBonus, a.DotBonus, a.CriticalChance, a.CriticalMultiplier) !=
        (b.Life, b.Mana, b.Barrier, b.Defense, b.Strength, b.Dexterity, b.Intelligence, b.Power,
            b.HitBonus, b.DotBonus, b.CriticalChance, b.CriticalMultiplier);

    internal static bool Changed(Battle? a, Battle? b)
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
