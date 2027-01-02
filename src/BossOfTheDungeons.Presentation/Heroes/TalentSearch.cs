namespace BossOfTheDungeons.Presentation.Heroes;

public static class TalentSearch
{
    public static IEnumerable<Talent> Find(string query)
    {
        static string Fold(string name) => name.ToLowerInvariant().Replace('ё', 'е');
        string term = Fold(string.Join(' ', query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        if (term.Length == 0) yield break;

        foreach (var branch in Talents.Branches)
        {
            bool entireBranch = Fold(branch.Name).Contains(term);
            foreach (var id in branch.Nodes)
                if (entireBranch || Fold(Talents.Describe(id).Name).Contains(term)) yield return id;
        }
    }
}
