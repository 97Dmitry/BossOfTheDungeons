namespace BossOfTheDungeons.Tests.Simulation;

internal static class PathPlans
{
    // One order per allocation. Changing the order of independent purchases
    // must not give an otherwise identical build more weight in a comparison.
    public static IEnumerable<Discipline[]> Allocate(Ascendancy path, int points)
    {
        var choices = PathTalents.For(path);
        return Choose(0, []);

        IEnumerable<Discipline[]> Choose(int start, Discipline[] plan)
        {
            if (plan.Length == points)
            {
                yield return plan;
                yield break;
            }
            for (int i = start; i < choices.Length; i++)
            {
                var node = choices[i];
                var parent = PathTalents.Parent(path, node);
                if (parent != Discipline.None && !plan.Contains(parent) || plan.Contains(PathTalents.Excludes(node))) continue;
                foreach (var next in Choose(i + 1, [.. plan, node])) yield return next;
            }
        }
    }
}
