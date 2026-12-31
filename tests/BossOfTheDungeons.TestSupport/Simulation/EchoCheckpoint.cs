namespace BossOfTheDungeons.Tests.Simulation;

internal static class EchoCheckpoint
{
    // On seed 105 the warrior reaches the Echo. Replaying a shared journal gives each test its own hero.
    private const int Seed = 105;
    private static readonly Decision[] Actions = new Expedition(CharacterClassEnum.Warrior, Seed,
        Strategy.Tactical, Build.For(Ascendancy.Berserker)).Play().History.ToArray();

    public static Campaign Before(int depth = 17)
    {
        var run = Campaign.Start("Дозор", CharacterClassEnum.Warrior, Seed);
        foreach (var decision in Actions)
        {
            if (decision is Decision.Enter && run.Depth == depth) return run;
            Assert.True(run.Play(decision));
        }
        throw new InvalidOperationException($"В журнале воина с сидом {Seed} нет входа на этаж {depth}.");
    }

    public static IEnumerable<Decision> Through(int depth) => Actions.Take(Before(depth).History.Count);
}
