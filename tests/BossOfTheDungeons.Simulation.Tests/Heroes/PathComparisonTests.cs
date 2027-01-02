namespace BossOfTheDungeons.Tests.Simulation;

public sealed class PathComparisonTests(ITestOutputHelper output)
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
    public void BothChoicesOnEveryBranchCanTriggerAgainstLateGuardians(CharacterClassEnum heroClass)
    {
        foreach (var path in Talents.Paths(heroClass))
        {
            var build = PathLoadout.For(heroClass, path);
            var openings = Enumerable.Range(800, 12)
                .Select(seed => new Expedition(heroClass, seed, Strategy.Tactical, build).Play(training: Training.Path))
                .SelectMany(run => new[] { 16, 20, 24 }.Where(depth => run.Depth >= depth)
                    .Select(depth => new BattleReview(run, depth))).ToArray();
            Assert.NotEmpty(openings);
            var observed = new HashSet<Discipline>();
            var changed = new HashSet<Discipline>();
            foreach (var group in openings.GroupBy(o => o.Hero.GuardiansDefeated))
            {
                var reached = group.ToArray();
                foreach (var opening in reached) Reset(opening.Hero);
                var controls = reached.Select(o => Fight(o, o.Hero)).ToArray();
                int combinations = 0;
                foreach (var split in PathPlans.Allocate(path, group.Key))
                {
                    combinations++;
                    int saved = 0, lost = 0, rounds = 0, wins = 0;
                    bool oneBranch = PathTalents.Branches(path).Any(b => split.All(b.Nodes.Contains));
                    int used = 0, added = 0, dropped = 0, different = 0;
                    for (int i = 0; i < reached.Length; i++)
                    {
                        var opening = reached[i];
                        var hero = opening.Hero;
                        foreach (var choice in split) Assert.True(hero.Train(choice));
                        Assert.Equal(0, hero.PathPoints);
                        bool triggered = false;
                        var result = Fight(opening, hero, oneBranch ? Observe : null);
                        if (oneBranch)
                        {
                            var previous = Fight(opening, hero.PreviewDisciplines(split[..^1]));
                            if (triggered) used++;
                            if (result != previous) different++;
                            if (result.Won && !previous.Won) added++;
                            if (!result.Won && previous.Won) dropped++;
                        }
                        Reset(hero);
                        if (result.Won) wins++;
                        if (result.Won && !controls[i].Won) saved++;
                        if (!result.Won && controls[i].Won) lost++;
                        rounds += result.Rounds;

                        void Observe(Battle before, Command command, Forecast turn) =>
                            triggered |= turn.Events.Any(e => e.Kind == EventKind.PathEffect && e.Source == split[^1]);
                    }
                    if (oneBranch)
                    {
                        if (used > 0) observed.Add(split[^1]);
                        if (different > 0) changed.Add(split[^1]);
                        output.WriteLine($"{path} step {split[^1]} games {reached.Length} triggered {used} " +
                            $"changed {different} gained {added} lost {dropped}");
                    }
                    output.WriteLine($"{path} {string.Join('/', split)}: {controls.Count(c => c.Won)} → {wins}/{reached.Length}" +
                        $" (+{saved} -{lost}), {rounds} rounds");
                }
                int expected = group.Key switch
                {
                    3 => 10,
                    4 => 18,
                    _ => throw new InvalidOperationException($"Unexpected gate after {group.Key} guardians.")
                };
                Assert.Equal(expected, combinations);
            }
            foreach (var branch in PathTalents.Branches(path))
            {
                // The full runs cover the third talent. Only these trials take both sides of every fork.
                Assert.Contains(branch.Nodes[3], observed);
                Assert.Contains(branch.Nodes[4], observed);
                Assert.Contains(branch.Nodes, changed.Contains);
            }
        }
    }

    // Only the copy in BattleReview receives a refund; keep the recorded loadout and life fraction.
    private static void Reset(Character hero)
    {
        hero.Gold += PathTalents.RefundPrice;
        Assert.True(hero.RefundPath());
    }

    private static EncounterTrial Fight(BattleReview opening, Character hero,
        Action<Battle, Command, Forecast>? observe = null) =>
        EncounterTrial.Play(hero, opening.Opening.Room, opening.Seed, observe: observe);
}
