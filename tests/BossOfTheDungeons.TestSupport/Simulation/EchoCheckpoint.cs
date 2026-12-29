namespace BossOfTheDungeons.Tests.Simulation;

internal static class EchoCheckpoint
{
    // Keep an immutable list of decisions, never a shared mutable test campaign.
    private static readonly Decision[] Actions = new Expedition(CharacterClassEnum.Warrior, 100,
        Strategy.Tactical, Build.For(Ascendancy.Berserker)).Play().History.ToArray();

    private const int TacticalSeed = 105;
    private static readonly Decision[] TacticalActions = new Expedition(CharacterClassEnum.Warrior, TacticalSeed,
        Strategy.Tactical, Build.For(Ascendancy.Berserker), tactical: true).Play().History.ToArray();

    public static Campaign BeforeTactical(int depth = 17) =>
        Before(Campaign.Start("Дозор", CharacterClassEnum.Warrior, TacticalSeed), TacticalActions, depth);

    public static Campaign Before(int depth = 17) =>
        Before(Campaign.Start("Дозор", CharacterClassEnum.Warrior, 100, tactical: false), Actions, depth);

    private static Campaign Before(Campaign run, Decision[] history, int depth)
    {
        foreach (var decision in history)
        {
            if (decision is Decision.Enter && run.Depth == depth) return run;
            Assert.True(run.Play(decision));
        }
        throw new InvalidOperationException($"Нет боя на глубине {depth}.");
    }

    public static IEnumerable<Decision> ThroughTactical(int depth) => TacticalActions.Take(BeforeTactical(depth).History.Count);
    public static IEnumerable<Decision> Through(int depth) => Actions.Take(Before(depth).History.Count);
}
