namespace BossOfTheDungeons.Tests.Simulation;

// The same starts and complete campaign histories for the route and ruler comparisons.
internal sealed record AtlasSample(CharacterClassEnum Kind, Ascendancy Path, Tactic Tactic, int Seed)
{
    internal const int TrialFirst = 77000;
    internal const int Count = 4;
    internal const int TrialCount = 32;
    internal static readonly District[] Order =
        [District.Foundry, District.Gardens, District.Observatory, District.Heart];

    internal static IEnumerable<AtlasSample> All(int first = 75000, int count = Count)
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var (a, b) = BuildPairs.Tactical(kind, path);
                foreach (var tactic in new[] { a, b })
                    foreach (int seed in Enumerable.Range(first, count))
                        yield return new(kind, path, tactic, seed);
            }
    }

    internal Expedition Start() => new(Kind, Seed, Strategy.Tactical, Tactic.Plan, tactical: true)
    {
        IgnoreUniques = true,
        Forge = new ForgeStrategy()
    };
}
