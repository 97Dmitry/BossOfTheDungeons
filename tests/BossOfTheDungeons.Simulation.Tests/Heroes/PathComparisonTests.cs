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
    public void ChangingTheDisciplineSplitAffectsLateGuardianFightsOnEveryPath(CharacterClassEnum heroClass)
    {
        foreach (var path in Talents.Paths(heroClass))
        {
            var build = ClassBuilds.For(heroClass, path);
            var openings = Enumerable.Range(800, 12)
                .Select(seed => new Expedition(heroClass, seed, Strategy.Tactical, build).Play(training: Training.Path))
                .SelectMany(run => new[] { 16, 20, 24 }.Where(depth => run.Depth >= depth)
                    .Select(depth => new BattleReview(run, depth))).ToArray();
            Assert.NotEmpty(openings);
            int changed = 0;
            foreach (var group in openings.GroupBy(o => o.Hero.GuardiansDefeated))
            {
                var reached = group.ToArray();
                foreach (var opening in reached) Reset(opening.Hero);
                var controls = reached.Select(Fight).ToArray();
                int combinations = 0;
                foreach (var split in PathPlans.Allocate(path, group.Key))
                {
                    combinations++;
                    int saved = 0, lost = 0, rounds = 0, wins = 0;
                    for (int i = 0; i < reached.Length; i++)
                    {
                        var opening = reached[i];
                        var hero = opening.Hero;
                        foreach (var choice in split) Assert.True(hero.Train(choice));
                        Assert.Equal(0, hero.PathPoints);
                        var result = Fight(opening);
                        Reset(hero);
                        if (result.Won) wins++;
                        if (result.Won && !controls[i].Won) saved++;
                        if (!result.Won && controls[i].Won) lost++;
                        if (result != controls[i]) changed++;
                        rounds += result.Round;
                    }
                    output.WriteLine($"{path} {string.Join('/', split)}: {controls.Count(c => c.Won)} → {wins}/{reached.Length}" +
                        $" (+{saved} -{lost}), {rounds} rounds");
                }
                int expected = (path, group.Key) switch
                {
                    (Ascendancy.Guardian, 3) => 10,
                    (Ascendancy.Guardian, 4) => 18,
                    (_, 3) => 7,
                    (_, 4) => 6,
                    _ => throw new InvalidOperationException($"Unexpected gate after {group.Key} guardians.")
                };
                Assert.Equal(expected, combinations);
            }
            Assert.True(changed > 0, path.ToString());
        }
    }

    // Only the copy in BattleReview receives a refund; keep the recorded loadout and life fraction.
    private static void Reset(Character hero)
    {
        hero.Gold += PathTalents.RefundPrice;
        Assert.True(hero.RefundPath());
    }

    private static (bool Won, int Round, int Life, int Mana, int Barrier) Fight(BattleReview opening)
    {
        var hero = opening.Hero;
        var battle = Combat.Open(hero, Battle.Begin(hero, opening.Opening.Room), opening.Seed);
        while (!battle.Over)
        {
            var move = Expedition.Move(hero, battle, opening.Seed, Strategy.Tactical, interrupt: true, empower: true);
            battle = new Combat(hero, battle, opening.Seed).Commit(move)!.Next;
        }
        return (battle.Won, battle.Round, battle.Life, battle.Mana, battle.Barrier);
    }
}
