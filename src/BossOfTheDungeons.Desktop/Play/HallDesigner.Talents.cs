using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class HallDesigner
{
    private int _talent;
    private int _group;
    public bool EditingGroups { get; private set; }
    public TalentTreeSource Tree => Source.Tree;
    public TalentGroupSource? SelectedGroup => Tree.Groups.Length == 0 ? null : Tree.Groups[_group];
    public TalentSource? SelectedTalent => Tree.Nodes.Length == 0 ? null : Tree.Nodes[_talent];

    public void SelectTalent(TalentSource node)
    {
        _talent = Array.IndexOf(Tree.Nodes, node);
        EditingGroups = false;
        Refresh();
    }

    public void ShiftTalent(int delta)
    {
        if (EditingGroups && Tree.Groups.Length > 0)
        {
            _group = Wrap(_group + delta, Tree.Groups.Length);
            Refresh();
        }
        else if (Tree.Nodes.Length > 0) SelectTalent(Tree.Nodes[Wrap(_talent + delta, Tree.Nodes.Length)]);
    }

    private void Pick(string title, DraftOption[] values, int index, Action<int> select)
    {
        Error = null;
        Highlight = index;
        Picker = new(title, values, select);
    }

    private void NewGroup()
    {
        if (!Apply(_editor.AddGroup())) return;
        _group = Tree.Groups.Length - 1;
        EditingGroups = true;
        Cursor = 1;
        Refresh();
    }

    private void NewTalent()
    {
        if (Tree.Groups.Length == 0) { NewGroup(); return; }
        if (!Apply(_editor.AddTalent(_group))) return;
        SelectTalent(Tree.Nodes[^1]);
        Cursor = 2;
    }

    private InspectorRow[] GroupFields()
    {
        if (Tree.Groups.Length == 0)
            return [new("Новая группа", "Создать", NewGroup), new("К талантам", "", () => Inspect(Inspector.Talents))];

        var group = Tree.Groups[_group];
        return [
            Choice("Группа", GroupOptions(), _group, i => { _group = i; Refresh(); }),
            Text("Название", group.Name, s => _editor.SetGroup(_group, group with { Name = s })),
            Text("Код группы", group.Id, s => _editor.SetGroup(_group, group with { Id = s }), IdRule),
            new("Новый талант", group.Name, NewTalent),
            new("Новая группа", "Создать", NewGroup),
            new("Удалить", group.Name, () => Ask($"Удалить группу «{group.Name}»?", () => Apply(_editor.RemoveGroup(_group)))),
            new("К талантам", "Выбрать узел", () =>
            {
                if (Tree.Nodes.FirstOrDefault(n => n.Group == group.Id) is { } node) SelectTalent(node);
                else Inspect(Inspector.Talents);
            })
        ];
    }

    private DraftOption[] GroupOptions() =>
        [.. Tree.Groups.Select(g => new DraftOption(g.Name, $"{g.Id} · талантов {Tree.Nodes.Count(n => n.Group == g.Id)}"))];

    private static DraftOption TalentOption(TalentSource node) =>
        new(node.Name, $"{node.Id} · {node.Cost} очк.", Description: WorkshopText.Effect(node));

    private InspectorRow AssignExitTalent()
    {
        int selected = Array.FindIndex(Tree.Nodes, t => t.Id == Exit.Talent) + 1;
        return Choice("Талант", [new("Без таланта"), .. Tree.Nodes.Select(TalentOption)], selected,
            i => Apply(_editor.AssignTalent(HallIndex, ExitIndex, i == 0 ? null : Tree.Nodes[i - 1].Id)));
    }

    private InspectorRow[] TalentFields()
    {
        var budget = Number("Очки на пробу", Tree.Budget, 0, WorkshopCatalog.MaxPoints, _editor.SetBudget);
        var groups = new InspectorRow("Правка групп", $"Групп · {Tree.Groups.Length}", () =>
        {
            EditingGroups = true;
            Cursor = 0;
            Refresh();
        });
        if (SelectedTalent is not { } node)
            return Tree.Groups.Length == 0 ? [budget, new("Новая группа", "Создать", NewGroup)] :
                [budget, groups, new("Новый талант", Tree.Groups[_group].Name, NewTalent)];

        var effect = Talents.Describe(WorkshopCatalog.Effects[node.Effect]);
        var exclusion = node.Excludes == null ? "Нет" : Tree.Find(node.Excludes).Name;
        int linked = Source.Halls.Sum(h => h.Exits.Count(e => e.Talent == node.Id));
        return [
            budget,
            Choice("Талант", [.. Tree.Nodes.Select(TalentOption)], _talent, i => SelectTalent(Tree.Nodes[i])),
            Text("Название", node.Name, s => _editor.SetTalent(_talent, node with { Name = s })),
            Text("Код таланта", node.Id, s => _editor.SetTalent(_talent, node with { Id = s }), IdRule),
            Choice("Группа", GroupOptions(), Array.FindIndex(Tree.Groups, g => g.Id == node.Group),
                i => Apply(_editor.SetTalent(_talent, node with { Group = Tree.Groups[i].Id }))),
            new("Эффект", effect.Name, () => ChooseEffect(node), Help: effect.Effect),
            Number("Цена", node.Cost, 1, WorkshopCatalog.MaxPoints, n => _editor.SetTalent(_talent, node with { Cost = n })),
            new("Входы", $"{node.Parents.Length}/{WorkshopCatalog.MaxParents}", () => ChooseLink(node, true),
                Help: "Достаточно изучить один из отмеченных талантов. Без входов талант доступен сразу."),
            new("Исключение", exclusion, () => ChooseLink(node, false),
                Help: "В паре можно взять только один талант. Ограничения самих эффектов сохраняются."),
            new("Выходы", $"Назначено · {linked}", () => AssignDoors(node)),
            new("Новый талант", Tree.Groups[_group].Name, NewTalent),
            groups,
            new("Удалить", node.Name, () => Ask("Удалить талант вместе со связями и назначениями на выходах?",
                () => Apply(_editor.RemoveTalent(_talent))))
        ];
    }

    private void ChooseEffect(TalentSource node)
    {
        var current = WorkshopCatalog.Effects[node.Effect];
        var branches = Talents.Branches;
        var options = branches.Select(b => new DraftOption(b.Name, Talents.Describe(b.Root).Name,
            Description: string.Join(" · ", b.Nodes.Select(id => Talents.Describe(id).Name)))).ToArray();
        Pick("Группа эффектов", options, branches.IndexOf(branches.First(b => b.Nodes.Contains(current))), i =>
        {
            var ids = branches[i].Nodes;
            Pick(branches[i].Name, [.. ids.Select(id =>
            {
                var info = Talents.Describe(id);
                return new DraftOption(info.Name, WorkshopCatalog.EffectId(id), Description: info.Effect);
            })], Math.Max(0, ids.IndexOf(current)), choice =>
                Apply(_editor.SetTalent(_talent, node with { Effect = WorkshopCatalog.EffectId(ids[choice]) })));
        });
    }

    private void ChooseLink(TalentSource node, bool parents)
    {
        var others = Tree.Nodes.Where(n => n != node).ToArray();
        if (others.Length == 0) { Report("Добавьте второй талант."); return; }
        var options = others.Select(n =>
        {
            var row = TalentOption(n);
            return (parents ? node.Parents.Contains(n.Id) : node.Excludes == n.Id) ? row with { Label = "✓  " + row.Label } : row;
        }).ToList();
        if (!parents) options.Add(new("Снять исключение"));
        Pick(parents ? "Изменить входы" : "Исключить выбор", [.. options], 0, i =>
        {
            if (parents) Apply(_editor.ToggleParent(_talent, others[i].Id));
            else Apply(_editor.SetTalent(_talent, node with { Excludes = i == others.Length ? null : others[i].Id }));
        });
    }

    private void AssignDoors(TalentSource node)
    {
        var doors = Source.Halls.SelectMany((hall, h) => hall.Exits.Select((door, e) => (hall, h, door, e))).ToArray();
        Pick("Назначить или снять", [.. doors.Select(d =>
        {
            var label = d.door.Talent == node.Id ? "✓  " + d.door.Name : d.door.Name;
            string current = d.door.Talent == null ? "Без таланта" : Tree.Find(d.door.Talent).Name;
            return new DraftOption(label, d.hall.Name, Description: $"{d.hall.Id} → {d.door.Id} · {current}");
        })], 0, i =>
        {
            var (hall, h, door, e) = doors[i];
            Apply(_editor.AssignTalent(h, e, door.Talent == node.Id ? null : node.Id), $"{hall.Name} → {door.Name}");
        });
    }
}
