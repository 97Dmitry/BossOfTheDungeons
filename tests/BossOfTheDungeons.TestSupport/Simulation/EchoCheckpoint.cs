namespace BossOfTheDungeons.Tests.Simulation;

internal static class EchoCheckpoint
{
    // Keep an immutable list of decisions, never a shared mutable test campaign.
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
        throw new InvalidOperationException($"Нет боя на глубине {depth}.");
    }

    public static IEnumerable<Decision> Through(int depth) => Actions.Take(Before(depth).History.Count);
}
