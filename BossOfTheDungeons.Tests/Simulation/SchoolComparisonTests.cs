namespace BossOfTheDungeons.Tests.Simulation;

public sealed class SchoolComparisonTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    public void AllFourPathsMeetTheSameLateGuardians(CharacterClassEnum heroClass)
    {
        foreach (var path in Talents.Paths(heroClass))
        {
            var openings = Enumerable.Range(800, 12)
                .Select(seed => Expedition.Classic(heroClass, seed, Strategy.Tactical, Build.For(path)).Play())
                .SelectMany(run => new[] { 16, 20, 24 }.Where(depth => run.Depth >= depth)
                    .Select(depth => new BattleReview(run, depth))).ToArray();
            Assert.NotEmpty(openings);
            var choices = Schools.For(path);
            var controls = openings.Select(Fight).ToArray();
            int changed = 0;
            foreach (var school in choices.Take(2))
            {
                foreach (var mastery in choices.Skip(2))
                {
                    int saved = 0, lost = 0, rounds = 0, wins = 0;
                    for (int i = 0; i < openings.Length; i++)
                    {
                        var opening = openings[i];
                        var hero = opening.Hero;
                        // Only vary the two choices. Give retraining gold outside the encounter.
                        hero.Gold = Schools.RetrainPrice * 2;
                        if (hero.School != school) Assert.True(hero.Train(school, opening.Opening.Room.Depth - 1));
                        if (hero.Mastery != mastery) Assert.True(hero.Train(mastery, opening.Opening.Room.Depth - 1));
                        var result = Fight(opening);
                        if (result.Won) wins++;
                        if (result.Won && !controls[i].Won) saved++;
                        if (!result.Won && controls[i].Won) lost++;
                        if (result != controls[i]) changed++;
                        rounds += result.Round;
                    }
                    Assert.True(wins > 0);
                    output.WriteLine($"{path} {school}/{mastery}: {controls.Count(c => c.Won)} → {wins}/{openings.Length}" +
                        $" (+{saved} -{lost}), {rounds} rounds");
                }
            }
            Assert.True(changed > 0);
        }
    }

    private static (bool Won, int Round, int Life, int Mana, int Barrier) Fight(BattleReview opening)
    {
        var hero = opening.Hero;
        var battle = Battle.Begin(hero, opening.Opening.Room);
        while (!battle.Over)
        {
            var move = Expedition.Move(hero, battle, opening.Seed, Strategy.Tactical, interrupt: true, empower: true);
            battle = new Combat(hero, battle, opening.Seed).Preview(move)!.Next;
        }
        return (battle.Won, battle.Round, battle.Life, battle.Mana, battle.Barrier);
    }
}
