namespace BossOfTheDungeons.Presentation.Heroes;

internal static class PathScreen
{
    public static string? Available(Character hero) => hero switch
    {
        { PathPoints: 0 } => null,
        { Path: Ascendancy.None } => "подкласс",
        _ => $"очки подкласса: {hero.PathPoints}"
    };

    public static void Append(Panel panel, Character hero, bool details)
    {
        panel.Add($"Очки подкласса: {hero.PathPoints} · Вложено: {hero.Disciplines.Count}", Tone.Violet);
        foreach (var id in PathTalents.For(hero.Path).Where(hero.Has))
        {
            var node = PathTalents.Describe(id);
            panel.Add(node.Name, Tone.Teal);
            if (details) panel.Add(node.Effect);
        }
        panel.Hint("По очку за прохождение этажей 4, 8, 12 и 16.");
    }

    public static void Branches(Panel panel, Ascendancy path)
    {
        panel.Title("Три ветви · 4 очка на весь поход");
        foreach (var branch in PathTalents.Branches(path))
        {
            panel.Add(branch.HasFork ? $"{branch.Name} · 1→2→3→[4 или 5]" :
                string.Join(" → ", branch.Nodes.Select(id => PathTalents.Describe(id).Name)), Tone.Violet);
            foreach (var id in branch.Nodes)
            {
                var node = PathTalents.Describe(id);
                panel.Add($"{node.Name} · {node.Effect}");
                var other = PathTalents.Excludes(id);
                if (other != Discipline.None && branch.Nodes.IndexOf(id) < branch.Nodes.IndexOf(other))
                    panel.Hint("или");
            }
        }
    }

    public static void Open(Session session)
    {
        var hero = session.Hero;
        var branches = PathTalents.Branches(hero.Path);
        bool paged = branches.Any(b => b.HasFork);
        int branch = 0, selected = 0;
        var all = PathTalents.For(hero.Path);
        Page Create()
        {
            var group = branches[branch];
            var ids = paged ? group.Nodes : all;
            var options = ids.Select(id =>
            {
                string? blocked = PathTalents.Blocked(hero, id);
                bool learned = hero.Has(id);
                var other = PathTalents.Excludes(id);
                bool excluded = other != Discipline.None && hero.Has(other);
                var parent = PathTalents.Parent(hero.Path, id);
                string from = parent == Discipline.None ? "" : $"от {ids.IndexOf(parent) + 1}";
                return new Option(PathTalents.Describe(id).Name, from, learned ? Tone.Teal : Tone.Paper,
                    blocked, learned ? "●" : blocked == null ? "◇" : excluded ? "×" : "·");
            }).ToArray();
            string title = paged ? $"{branch + 1}/{branches.Length} · {group.Name}" : Talents.Describe(hero.Path).Name;
            return new Page(title, options, i => Details(hero, ids[i]))
            {
                Tag = $"Очки: {hero.PathPoints}",
                Shortcuts = [Key.R],
                Draw = view =>
                {
                    view.Heading();
                    view.Controls = paged ? "←→ ветвь  R сброс  [] текст  Esc назад"
                        : "1–6  R сброс  [ ] текст  Esc назад";
                    view.ListAndDetails(1, paged ? "1→2→3→[4 или 5]" : "1→2  ·  3→4  ·  5→6", "ТАЛАНТ ПОДКЛАССА");
                }
            };
        }

        void ChangeBranch(int _, int delta) => branch = (branch + delta + branches.Length) % branches.Length;
        while (!session.Menu.Exiting)
        {
            var (index, key) = session.Menu.Select(Create, selected, paged ? ChangeBranch : null);
            if (index < 0) return;
            selected = index;
            if (key == Key.R)
            {
                Refund(session);
                continue;
            }
            var pick = paged ? branches[branch].Nodes[index] : all[index];
            if (session.Menu.Confirm(PathTalents.Describe(pick).Name, Details(hero, pick), "Изучить за 1 очко"))
                session.Play(new Decision.Train(pick));
        }
    }

    private static Panel Details(Character hero, Discipline id)
    {
        var preview = PathPreview.Inspect(hero, id);
        var panel = new Panel { { preview.Name, Tone.Gold } };
        preview.Append(panel);
        if (hero.PreviewLearning(id) is { } candidate)
            GearInfo.CompareBuild(panel, hero, candidate, hero.Stats(), candidate.Stats(), [.. hero.Inventory.Equipped.Values]);
        panel.Hint("Талант действует в обоих наборах. За прохождение этажей 4, 8, 12 и 16 вы получите по очку подкласса.");
        panel.Hint($"R — вернуть очки подкласса за {PathTalents.RefundPrice} золота.");
        return panel;
    }

    private static void Refund(Session session)
    {
        const string title = "Сброс талантов подкласса";
        var preview = PathRefund.Inspect(session.Hero);
        if (preview.Blocked != null)
        {
            session.Menu.Show(title, new Panel { preview.Blocked });
            return;
        }
        var confirm = new Panel();
        preview.Append(confirm);
        if (session.Menu.Confirm(title, confirm, "Сбросить")) session.Play(new Decision.RefundPath());
    }
}
