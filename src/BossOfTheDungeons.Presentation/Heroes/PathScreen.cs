namespace BossOfTheDungeons.Presentation.Heroes;

internal static class PathScreen
{
    private const string BranchOrder = "1→2→3→[4 или 5]";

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

    public static void Branches(Panel panel, Ascendancy path, Character? hero = null)
    {
        panel.Title("Три ветви · 4 очка на весь поход");
        foreach (var branch in PathTalents.Branches(path))
        {
            panel.Add($"{branch.Name} · {BranchOrder}", Tone.Violet);
            for (int i = 0; i < branch.Nodes.Length; i++)
            {
                var id = branch.Nodes[i];
                var node = PathTalents.Describe(id);
                string status = hero == null ? "" : hero.Has(id) ? "Изучено · " :
                    hero.Has(PathTalents.Excludes(id)) ? "Закрыто до сброса · " : "";
                panel.Add($"{i + 1}. {status}{node.Name} · {node.Effect}");
            }
            panel.Hint(branch.Advice);
        }
    }

    public static void Open(Session session)
    {
        var hero = session.Hero;
        var branches = PathTalents.Branches(hero.Path);
        int branch = 0, selected = 0;
        Page Create()
        {
            var group = branches[branch];
            var ids = group.Nodes;
            var options = ids.Select(id => Row(hero, group, id)).ToArray();
            string title = $"{branch + 1}/{branches.Length} · {group.Name}";
            return new Page(title, options, i => Details(hero, ids[i]))
            {
                Shortcuts = [Key.R],
                Draw = view => Draw(view, hero, branch)
            };
        }

        void ChangeBranch(int _, int delta) => branch = (branch + delta + branches.Length) % branches.Length;
        while (!session.Menu.Exiting)
        {
            var (index, key) = session.Menu.Select(Create, selected, ChangeBranch);
            if (index < 0) return;
            selected = index;
            if (key == Key.R)
            {
                Refund(session);
                continue;
            }
            var pick = branches[branch].Nodes[index];
            if (session.Menu.Confirm(PathTalents.Describe(pick).Name, Details(hero, pick), "Изучить за 1 очко"))
                session.Play(new Decision.Train(pick));
        }
    }

    private static Option Row(Character hero, DisciplineBranch branch, Discipline id)
    {
        string? blocked = PathTalents.Blocked(hero, id);
        bool learned = hero.Has(id);
        var other = PathTalents.Excludes(id);
        bool excluded = other != Discipline.None && hero.Has(other);
        var parent = PathTalents.Parent(hero.Path, id);
        string from = parent == Discipline.None ? "" : $"от {branch.Nodes.IndexOf(parent) + 1}";
        return new(PathTalents.Describe(id).Name, from, learned ? Tone.Teal : Tone.Paper,
            blocked, learned ? "●" : blocked == null ? "◇" : excluded ? "×" : "·");
    }

    private static void Draw(Layout view, Character hero, int selected)
    {
        view.Heading($"Очки: {hero.PathPoints}");
        view.Controls = "←→ ветвь  R сброс  [] текст  Esc назад";
        var branches = PathTalents.Branches(hero.Path);
        int height = view.Page.Options.Count + 2;
        if (!view.Wide || view.Bottom < 1 + height * branches.Length)
        {
            view.ListAndDetails(1, BranchOrder, "ТАЛАНТ ПОДКЛАССА");
            return;
        }

        // The number keys always refer to the current branch, even when all three fit.
        int left = Math.Clamp(view.Width * 39 / 100, 32, 46);
        view.Screen.Fill(0, 1, left, view.Bottom - 1, Tone.Slate);
        for (int i = 0; i < branches.Length; i++)
        {
            var branch = branches[i];
            int top = 2 + i * height;
            view.Caption(2, top, left - 4, branch.Name, selected == i ? Tone.Gold : Tone.Copper);
            if (i == selected)
            {
                view.Choices(0, top + 1, left, branch.Nodes.Length);
                continue;
            }
            for (int j = 0; j < branch.Nodes.Length; j++)
            {
                var item = Row(hero, branch, branch.Nodes[j]);
                view.Screen.Text(5, top + j + 1, left - 6, $"{item.Marker} {item.Label}",
                    item.Blocked != null && item.Color != Tone.Teal ? Tone.Dim : item.Color);
            }
        }

        int right = view.Width - left - 1;
        view.Caption(left + 3, 2, right - 4, $"{Talents.Describe(hero.Path).Name} · {BranchOrder}");
        int used = view.Details(left + 1, 3, right, view.Bottom - 3);
        int free = view.Bottom - 3 - used;
        var portrait = Illustrations.Hero(hero.Class);
        int scale = portrait.Image.Height * 2 + 2 <= free && portrait.Image.Width * 2 <= right - 4 ? 2 : 1;
        int heightUsed = portrait.Image.Height * scale;
        if (heightUsed + 2 <= free && portrait.Image.Width <= right - 4)
            portrait.Image.Paint(view.Screen, left + 1 + right / 2, view.Bottom - 1 - (free - heightUsed) / 2,
                portrait.Accent, portrait.Light, scale);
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
