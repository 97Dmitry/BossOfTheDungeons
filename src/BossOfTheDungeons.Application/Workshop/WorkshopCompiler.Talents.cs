using BossOfTheDungeons.Domain.Workshop;
using static BossOfTheDungeons.Application.Workshop.WorkshopCatalog;

namespace BossOfTheDungeons.Application.Workshop;

public static partial class WorkshopCompiler
{
    private static Dictionary<string, WorkshopTalent> CompileTalents(TalentTreeSource tree, bool requirePaths)
    {
        if (tree is not { Budget: >= 0 and <= MaxPoints })
            throw new InvalidDataException($"Таланты. Укажите запас от 0 до {MaxPoints} очков.");
        var groups = Index(tree.Groups, g => g.Id, "Группы талантов", MaxGroups, min: 0);
        var nodes = Index(tree.Nodes, t => t.Id, "Таланты", MaxTalents, min: 0);
        var slots = new Dictionary<string, WorkshopLink>();
        var effects = new Dictionary<Talent, WorkshopLink>();
        foreach (var group in groups.Values)
        {
            ValidateText(group.Name, 36, $"Группа «{group.Id}»");
            if (requirePaths && !nodes.Values.Any(n => n.Group == group.Id))
                throw new InvalidDataException($"Группа «{group.Id}» пуста. Добавьте талант или удалите группу.");
        }

        foreach (var node in tree.Nodes)
        {
            string context = $"Талант «{node.Id}»";
            ValidateText(node.Name, 36, context);
            Resolve(groups, node.Group, context, "группа");
            var effect = Resolve(Effects, node.Effect, context, "эффект");
            var link = new WorkshopLink(slots.Count, node.Name);
            slots.Add(node.Id, link);
            if (!effects.TryAdd(effect, link))
                throw new InvalidDataException($"{context}. Эффект «{node.Effect}» уже выбран для другого таланта.");
            if (node.Cost is < 1 or > MaxPoints || requirePaths && node.Cost > tree.Budget)
                throw new InvalidDataException($"{context}. Цена от 1 до {MaxPoints} очков не должна превышать запас набора.");
            if (node.Parents == null || node.Parents.Length > MaxParents ||
                node.Parents.Contains(node.Id) || node.Parents.Distinct().Count() != node.Parents.Length)
                throw new InvalidDataException($"{context}. Укажите до {MaxParents} разных входов, кроме самого таланта.");
        }

        var talents = new Dictionary<string, WorkshopTalent>();
        foreach (var node in tree.Nodes)
        {
            string context = $"Талант «{node.Id}»";
            var effect = Effects[node.Effect];
            var conflicts = new List<WorkshopLink>();
            if (node.Excludes is { } id)
            {
                var other = Resolve(nodes, id, context, "исключение");
                if (other.Id == node.Id || other.Excludes != node.Id)
                    throw new InvalidDataException($"{context}. Исключение должно связывать два разных таланта в обе стороны.");
                conflicts.Add(slots[id]);
            }
            // An author can add an exclusion, but cannot remove a combat incompatibility.
            if (Talents.Rule(effect).Excludes is { } excluded && effects.TryGetValue(excluded, out var opposite) &&
                !conflicts.Contains(opposite)) conflicts.Add(opposite);
            var parents = node.Parents.Select(id => Resolve(slots, id, context, "вход")).ToArray();
            if (parents.Any(conflicts.Contains))
                throw new InvalidDataException($"{context}. Талант не может одновременно открывать и исключать выбор.");
            talents.Add(node.Id, new(node.Id, slots[node.Id].Slot, groups[node.Group].Name, node.Name,
                effect, node.Cost, [.. parents], [.. conflicts]));
        }
        if (requirePaths) ValidateEntries(tree.Nodes);
        return talents;
    }

    // A loop between branches is legal when one member has a way in from a root.
    private static void ValidateEntries(TalentSource[] nodes)
    {
        var reachable = nodes.Where(n => n.Parents.Length == 0).Select(n => n.Id).ToHashSet();
        int before;
        do
        {
            before = reachable.Count;
            foreach (var node in nodes)
                if (node.Parents.Any(reachable.Contains)) reachable.Add(node.Id);
        } while (before < reachable.Count);
        if (nodes.FirstOrDefault(n => !reachable.Contains(n.Id)) is { } missing)
            throw new InvalidDataException($"Талант «{missing.Id}» недостижим. Уберите цикл без входа.");
    }

    // When two paths rejoin, equal budgets alone do not guarantee the same legal doors.
    private static void ValidatePurchases(HallPack pack)
    {
        const int maxStates = 65536;
        var halls = pack.Halls.ToDictionary(h => h.Id);
        var visited = new HashSet<(string Hall, WorkshopProgress Progress)>();
        var learned = new HashSet<string>();
        var used = new HashSet<(string Hall, string Exit)>();
        void Visit(Hall hall, WorkshopProgress progress)
        {
            if (!visited.Add((hall.Id, progress))) return;
            if (visited.Count > maxStates)
                throw new InvalidDataException("Слишком много сочетаний талантов и залов. Сократите число развилок.");
            bool open = false;
            foreach (var exit in hall.Exits)
            {
                if (progress.After(exit.Talent) is not { } after) continue;
                open = true;
                used.Add((hall.Id, exit.Id));
                if (exit.Talent is { } talent) learned.Add(talent.Id);
                if (exit.Target is { } id) Visit(halls[id], after);
            }
            if (!open)
                throw new InvalidDataException($"Зал «{hall.Id}». Все выходы закрыты. Осталось {progress.Remaining} очк. " +
                    progress.Blocked(hall.Exits[0].Talent));
        }
        Visit(pack.Start, new WorkshopProgress(pack.Budget));
        foreach (var talent in pack.Talents)
            if (!learned.Contains(talent.Id))
                throw new InvalidDataException($"Талант «{talent.Id}» недостижим. Проверьте выходы, цену и требования.");
        foreach (var hall in pack.Halls)
            foreach (var exit in hall.Exits)
                if (!used.Contains((hall.Id, exit.Id)))
                    throw new InvalidDataException($"Зал «{hall.Id}», выход «{exit.Id}» закрыт на всех путях.");
    }
}
