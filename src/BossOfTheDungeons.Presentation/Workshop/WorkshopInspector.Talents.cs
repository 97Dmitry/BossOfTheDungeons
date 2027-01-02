using BossOfTheDungeons.Application.Workshop;

namespace BossOfTheDungeons.Presentation.Workshop;

internal sealed partial class WorkshopInspector
{
    private TalentTreeSource Tree => Source.Tree;

    private Panel TalentDetails(TalentSource node)
    {
        var panel = new Panel
        {
            { $"{node.Name} · {node.Cost} очк. из {Tree.Budget}", Tone.Gold },
            WorkshopText.Effect(node),
            { $"Код · {node.Id}", Tone.Dim }
        };
        if (node.Parents.Length == 0) panel.Add("Можно взять первым.", Tone.Teal);
        else foreach (string id in node.Parents) panel.Add($"← {Tree.Find(id).Name}", Tone.Teal);
        foreach (var child in Tree.ChildrenOf(node.Id)) panel.Add($"→ {child.Name}", Tone.Teal);
        foreach (var other in Tree.Exclusions(node)) panel.Add($"Исключит «{other.Name}».", Tone.Red);
        foreach (var hall in Source.Halls)
            foreach (var door in hall.Exits.Where(e => e.Talent == node.Id))
                panel.Add($"{hall.Name} → {door.Name}");
        return panel;
    }

    private void BrowseTalents()
    {
        int selected = 0;
        while (Active)
        {
            var groups = Tree.Groups;
            var options = new List<Option> { new("Очки на попытку", Tree.Budget.ToString(), Tone.Gold) };
            options.AddRange(groups.Select(g => new Option(g.Name, $"{Tree.Nodes.Count(t => t.Group == g.Id)}")));
            options.Add(new("+ Создать группу", Color: Tone.Teal));
            selected = Pick("Таланты", options, i =>
            {
                if (i == 0) return new Panel { "При выборе выхода игра вычтет цену таланта из общего запаса. Опыт его не пополняет." };
                if (i > groups.Length) return new Panel { "В новой группе добавьте талант и укажите выход, где его можно изучить." };
                var group = groups[i - 1];
                var panel = new Panel { { group.Id, Tone.Gold } };
                foreach (var node in Tree.Nodes.Where(n => n.Group == group.Id))
                    panel.Add($"{node.Name} · {node.Cost} очк.");
                return panel;
            }, Math.Min(selected, options.Count - 1));
            if (selected < 0) return;
            if (selected == 0)
                EditNumber("Очки на попытку", Tree.Budget, 0, WorkshopCatalog.MaxPoints, Editor.SetBudget);
            else if (selected <= groups.Length || Apply(Editor.AddGroup())) EditGroup(selected - 1);
        }
    }

    private void EditGroup(int group)
    {
        int selected = 0;
        while (Active)
        {
            var g = Tree.Groups[group];
            var nodes = Tree.Nodes.Where(n => n.Group == g.Id).ToArray();
            var options = nodes.Select(n => new Option(n.Name, $"{n.Cost} очк.")).ToList();
            options.AddRange([new("+ Добавить талант", Color: Tone.Teal), new("Название группы"), new("Код группы"),
                new("Удалить группу", Color: Tone.Ember)]);
            string[] hints = ["Выберите эффект и выход, где его можно получить.", g.Name, g.Id, "Можно удалить только пустую группу."];
            selected = Pick($"Группа · {g.Name}", options, i => i < nodes.Length
                ? TalentDetails(nodes[i]) : new Panel { hints[i - nodes.Length] }, Math.Min(selected, options.Count - 1));
            if (selected < 0) return;
            if (selected < nodes.Length) EditTalent(Array.IndexOf(Tree.Nodes, nodes[selected]));
            else switch (selected - nodes.Length)
                {
                    case 0: if (Apply(Editor.AddTalent(group))) EditTalent(Tree.Nodes.Length - 1); break;
                    case 1: EditText("Название группы", g.Name, 36, x => Editor.SetGroup(group, g with { Name = x })); break;
                    case 2: EditText("Код группы", g.Id, 32, x => Editor.SetGroup(group, g with { Id = x })); break;
                    case 3: if (menu.Confirm("Удалить группу?", g.Name, "Удалить") && Apply(Editor.RemoveGroup(group))) return; break;
                }
        }
    }

    private void EditTalent(int index)
    {
        int selected = 0;
        while (Active)
        {
            var node = Tree.Nodes[index];
            Option[] actions = [
                new("Название"), new("Код таланта"), new("Эффект"), new("Цена", $"{node.Cost}"),
                new("Входы", $"{node.Parents.Length}/{WorkshopCatalog.MaxParents}"), new("Исключение"),
                new("Выходы", Color: Tone.Teal), new("Группа"), new("Удалить талант", Color: Tone.Ember)
            ];
            selected = Pick($"Талант · {node.Name}", actions, _ => TalentDetails(node), selected);
            switch (selected)
            {
                case 0: EditText("Название", node.Name, 36, x => Editor.SetTalent(index, node with { Name = x })); break;
                case 1: EditText("Код таланта", node.Id, 32, x => Editor.SetTalent(index, node with { Id = x })); break;
                case 2: PickEffect(index); break;
                case 3:
                    EditNumber("Цена", node.Cost, 1, WorkshopCatalog.MaxPoints,
                        cost => Editor.SetTalent(index, node with { Cost = cost }));
                    break;
                case 4: PickLink(index, true); break;
                case 5: PickLink(index, false); break;
                case 6: ChooseDoors(index); break;
                case 7:
                    int group = Pick("Группа", Tree.Groups.Select(g => new Option(g.Name, g.Id)).ToArray(),
                        _ => TalentDetails(node), Array.FindIndex(Tree.Groups, g => g.Id == node.Group));
                    if (group >= 0) Apply(Editor.SetTalent(index, node with { Group = Tree.Groups[group].Id }));
                    break;
                case 8:
                    if (menu.Confirm($"Удалить «{node.Name}»?", "Исчезнут все связи с талантом и назначения на выходах.", "Удалить") &&
                        Apply(Editor.RemoveTalent(index))) return;
                    break;
                default: return;
            }
        }
    }

    private void PickEffect(int index)
    {
        var node = Tree.Nodes[index];
        var effect = WorkshopCatalog.Effects[node.Effect];
        var groups = Talents.Branches;
        int choice = Pick("Свойства талантов", groups.Select(b => new Option(b.Name)).ToArray(), i =>
        {
            var panel = new Panel();
            foreach (var id in groups[i].Nodes) panel.Add(Talents.Describe(id).Name);
            return panel;
        }, groups.IndexOf(groups.First(b => b.Nodes.Contains(effect))));
        if (choice < 0) return;
        var ids = groups[choice].Nodes;
        int picked = Pick(groups[choice].Name, ids.Select(id => new Option(Talents.Describe(id).Name)).ToArray(),
            i => new Panel { Talents.Describe(ids[i]).Effect, WorkshopCatalog.EffectId(ids[i]) }, Math.Max(0, ids.IndexOf(effect)));
        if (picked >= 0) Apply(Editor.SetTalent(index, node with { Effect = WorkshopCatalog.EffectId(ids[picked]) }));
    }

    private void PickLink(int index, bool parents)
    {
        int selected = 0;
        while (Active)
        {
            var node = Tree.Nodes[index];
            var others = Tree.Nodes.Where(t => t != node).ToArray();
            if (others.Length == 0) { menu.Show("Связи", new Panel { "Добавьте второй талант." }); return; }
            var options = others.Select(t => new Option(t.Name, t.Id, Marker: (parents
                ? node.Parents.Contains(t.Id) : node.Excludes == t.Id) ? "+" : " ")).ToList();
            if (!parents) options.Add(new("Снять исключение"));
            selected = Pick(parents ? "Нужен любой из отмеченных" : "Взаимное исключение", options,
                i => i < others.Length ? TalentDetails(others[i]) : new Panel { "Ограничения самих эффектов останутся." }, selected);
            if (selected < 0) return;
            if (parents) Apply(Editor.ToggleParent(index, others[selected].Id));
            else
            {
                string? id = selected == others.Length ? null : others[selected].Id;
                Apply(Editor.SetTalent(index, node with { Excludes = id }));
                return;
            }
        }
    }

    private void ChooseDoors(int index)
    {
        int selected = 0;
        while (Active)
        {
            var node = Tree.Nodes[index];
            var doors = Source.Halls.SelectMany((hall, h) => hall.Exits.Select((door, e) => (hall, h, door, e))).ToArray();
            selected = Pick("Назначить или снять талант", doors.Select(d =>
                    new Option(d.door.Name, d.hall.Id, Marker: d.door.Talent == node.Id ? "+" : " ")).ToArray(),
                i =>
                {
                    var (hall, _, door, _) = doors[i];
                    var panel = new Panel { hall.Name, $"{door.Name} · {door.Id}" };
                    if (door.Talent != null) panel.Add($"Сейчас · {Tree.Find(door.Talent).Name}");
                    panel.Add(door.Talent == node.Id ? "Enter — снять талант." : $"Enter — назначить «{node.Name}».");
                    return panel;
                }, selected);
            if (selected < 0) return;
            var chosen = doors[selected];
            Apply(Editor.AssignTalent(chosen.h, chosen.e, chosen.door.Talent == node.Id ? null : node.Id));
        }
    }

    private void ChooseExitTalent(int hall, int exit)
    {
        var nodes = Tree.Nodes;
        var rows = nodes.Select(n => new Option(n.Name, $"{n.Cost} очк.")).ToList();
        rows.Add(new("Без таланта"));
        int i = Pick("Талант за выход", rows, index => index < nodes.Length
            ? TalentDetails(nodes[index]) : new Panel { "Чтобы создать талант, откройте «Таланты» в редакторе." });
        if (i >= 0) Apply(Editor.AssignTalent(hall, exit, i < nodes.Length ? nodes[i].Id : null));
    }
}
