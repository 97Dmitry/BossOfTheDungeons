namespace BossOfTheDungeons.Application.Workshop;

public sealed partial class WorkshopEditor
{
    private TalentTreeSource Tree => Source.Tree;

    public string? SetBudget(int points) => Change(Source with { Tree = Tree with { Budget = points } });

    public string? AddGroup()
    {
        string id = NextId("group", Tree.Groups.Select(g => g.Id));
        var group = new TalentGroupSource(id, $"Группа {Tree.Groups.Length + 1}");
        return Change(Source with { Tree = Tree with { Groups = [.. Tree.Groups, group] } });
    }

    public string? SetGroup(int index, TalentGroupSource value)
    {
        var old = Tree.Groups[index].Id;
        return Change(Source with
        {
            Tree = Tree with
            {
                Groups = Put(Tree.Groups, index, value),
                Nodes = [.. Tree.Nodes.Select(n => n.Group == old ? n with { Group = value.Id } : n)]
            }
        });
    }

    public string? RemoveGroup(int index)
    {
        if (Tree.Nodes.Any(n => n.Group == Tree.Groups[index].Id))
            return "Сначала перенесите или удалите таланты этой группы.";
        return Change(Source with { Tree = Tree with { Groups = Without(Tree.Groups, index) } });
    }

    public string? AddTalent(int group)
    {
        if ((uint)group >= Tree.Groups.Length) return "Сначала создайте группу.";
        var used = Tree.Nodes.Select(n => n.Effect).ToHashSet();
        var effect = Talents.Branches.SelectMany(b => b.Nodes).First(t => !used.Contains(WorkshopCatalog.EffectId(t)));
        var node = new TalentSource(NextId("talent", Tree.Nodes.Select(n => n.Id)), Talents.Describe(effect).Name,
            Tree.Groups[group].Id, WorkshopCatalog.EffectId(effect), 1, []);
        return Change(Source with
        {
            Tree = Tree with { Budget = Tree.Budget == 0 ? 1 : Tree.Budget, Nodes = [.. Tree.Nodes, node] }
        });
    }

    public string? SetTalent(int index, TalentSource value)
    {
        var old = Tree.Nodes[index];
        var nodes = Put(Tree.Nodes, index, value);
        for (int i = 0; i < nodes.Length; i++)
        {
            if (i == index) continue;
            var other = nodes[i];
            if (other.Id == value.Excludes && other.Excludes != null && other.Excludes != old.Id)
                return "Сначала снимите прежнее исключение у второго таланта.";
            string? excludes = other.Id == value.Excludes ? value.Id : other.Excludes == old.Id ? null : other.Excludes;
            if (old.Id != value.Id && other.Parents.Contains(old.Id))
                other = other with { Parents = [.. other.Parents.Select(p => p == old.Id ? value.Id : p)] };
            nodes[i] = other with { Excludes = excludes };
        }
        return Change(Source with { Tree = Tree with { Nodes = nodes }, Halls = ReplaceTalent(old.Id, value.Id) });
    }

    public string? RemoveTalent(int index)
    {
        string id = Tree.Nodes[index].Id;
        var nodes = Without(Tree.Nodes, index).Select(t => t with
        {
            Parents = [.. t.Parents.Where(p => p != id)],
            Excludes = t.Excludes == id ? null : t.Excludes
        }).ToArray();
        return Change(Source with { Tree = Tree with { Nodes = nodes }, Halls = ReplaceTalent(id, null) });
    }

    private HallSource[] ReplaceTalent(string old, string? id) => old == id ? Source.Halls :
        [.. Source.Halls.Select(h => h.Exits.Any(e => e.Talent == old) ? h with
        {
            Exits = [.. h.Exits.Select(e => e.Talent == old ? e with { Talent = id } : e)]
        } : h)];

    public string? ToggleParent(int index, string id)
    {
        var node = Tree.Nodes[index];
        string[] links = node.Parents.Contains(id) ? [.. node.Parents.Where(p => p != id)] : [.. node.Parents, id];
        return SetTalent(index, node with { Parents = links });
    }

    public string? AssignTalent(int hall, int exit, string? id) =>
        SetExit(hall, exit, Source.Halls[hall].Exits[exit] with { Talent = id });
}
