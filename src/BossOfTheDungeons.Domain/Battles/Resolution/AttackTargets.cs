namespace BossOfTheDungeons.Domain.Battles.Resolution;

// Choose the neighbour before the first blow. Killing the main target does not redirect
// the second blade, and a lone enemy still receives the whole series.
internal readonly record struct AttackTargets(int Primary, int Neighbour, int Count, bool Sweep)
{
    internal static AttackTargets Select(SkillPlan plan, IReadOnlyList<Enemy> enemies, int primary)
    {
        if (Facets.Redirects(plan.Facet))
        {
            for (int step = 1; step < enemies.Count; step++)
            {
                int next = (primary + step) % enemies.Count;
                if (enemies[next].Alive) return new(primary, next, 2, false);
            }
            return new(primary, -1, 1, false);
        }
        return new(primary, -1, plan.Area ? enemies.Count : 1, plan.Area);
    }

    internal int Index(int position) => Sweep ? position : position == 0 ? Primary : Neighbour;

    internal (int First, int Count) Series(SkillPlan plan, int index)
    {
        if (Neighbour < 0) return (0, plan.Hits);
        if (plan.Facet == Facet.Crosscut)
            return index == Primary ? (0, plan.Hits - 1) : (plan.Hits - 1, 1);
        return (index == Primary ? 0 : plan.Hits, plan.Hits);
    }
}
