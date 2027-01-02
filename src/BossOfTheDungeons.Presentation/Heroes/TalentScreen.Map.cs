using System.Collections.Immutable;

namespace BossOfTheDungeons.Presentation.Heroes;

internal sealed partial class TalentScreen
{
    private const string Legend = "● взят ◇ открыт · закрыт × исключён";

    private static string Mark(Character hero, Talent id)
    {
        if (hero.Has(id)) return "●";
        if (Talents.Rule(id).Excludes is { } other && hero.Has(other)) return "×";
        return Talents.CanReach(id, hero.Learned) ? "◇" : "·";
    }

    private static bool SkippedRoot(Character hero, TalentBranch branch) =>
        !hero.Has(branch.Root) && hero.Has(branch.Junction);

    internal static void Map(Panel panel, Character hero, Talent goal)
    {
        var b = Talents.Branches.First(g => g.Nodes.Contains(goal));
        var routes = Talents.Routes(goal, hero.Learned);
        panel.Title(b.Name);
        void DrawRoute(ImmutableArray<Talent> path)
        {
            string Symbol(Talent id)
            {
                int step = path.Length > 1 ? path.IndexOf(id) : -1;
                return step < 0 ? Mark(hero, id) : (step + 1).ToString();
            }

            bool fromNeighbour = !path.IsEmpty && !b.Nodes.Contains(path[0]);
            if (fromNeighbour) panel.Hint($"1 · {Talents.Describe(path[0]).Name}");
            string entry = fromNeighbour || TalentPreview.CanSkipRoot(hero, b) || SkippedRoot(hero, b) ? "  " : "──";
            panel.Add($"{Symbol(b.Root)}{entry}{Symbol(b.Junction)}──[{Symbol(b.Focus)}│{Symbol(b.OtherFocus)}]" +
                $"──[{Symbol(b.Keystone)}│{Symbol(b.OtherKeystone)}]", Tone.Gold);
        }

        if (routes.IsEmpty) DrawRoute([]);
        foreach (var route in routes) DrawRoute(route);
        if (!routes.IsEmpty && routes[0].Length > 1) panel.Hint($"1–{routes[0].Length} — порядок изучения");
        panel.Hint(Legend);
        panel.Hint("В паре [·│·] выберите один талант.");
        Neighbours(panel, hero, b);
    }

    private static void Neighbours(Panel panel, Character hero, TalentBranch b)
    {
        var neighbours = Talents.Neighbours(b);
        void Link(string key, TalentBranch other)
        {
            if (TalentPreview.CanSkipRoot(hero, other)) panel.Add($"{key} {other.Name} · с узла 2", Tone.Teal);
            else panel.Add($"{key} {other.Name}", Tone.Copper);
        }
        Link("N ←", neighbours[0]);
        Link("M →", neighbours[1]);
        foreach (var other in neighbours.Skip(2)) Link("K ↳", other);
        var hint = TalentPreview.NeighbourHint(hero, b);
        panel.Hint(hint.First);
        panel.Hint(hint.Second);
    }

    private string GroupMarks(TalentBranch branch) => string.Concat(branch.Nodes.Select(id => Mark(Hero, id)));

    private string AreaMark(TalentBranch branch) =>
        branch.Nodes.Any(Hero.Has) ? "●" : TalentPreview.CanSkipRoot(Hero, branch) ? "◇" : "·";

    private Talent? BrowseAreas(TalentBranch origin)
    {
        var areas = Talents.Areas;
        int area = areas.IndexOf(Talents.AreaOf(origin));
        var options = areas.Select(a => new Option(Archetypes.For(a.Class).Name)).ToArray();
        var page = new Page("Карта талантов", options, i =>
        {
            var current = areas[i];
            var panel = new Panel
            {
                { current.Name + " · " + Archetypes.For(current.Class).Name, Tone.Gold },
                $"Старт · {Talents.Start(current.Class).Name}",
                "Любой герой может начать здесь."
            };
            for (int j = 0; j < current.Branches.Length; j++)
            {
                var branch = current.Branches[j];
                bool shortcut = TalentPreview.CanSkipRoot(Hero, branch);
                string status = shortcut ? "с узла 2" : $"{branch.Nodes.Count(Hero.Has)}/{Talents.PointsPerBranch}";
                panel.Add($"{j + 1}  {branch.Name} · {status}", shortcut ? Tone.Teal : Tone.Paper);
            }
            return panel;
        })
        {
            Tag = $"Талантов · {_branches.Length * _branches[0].Nodes.Length}",
            Footer = "↑↓ область  Enter к группам  []  Esc",
            Draw = DrawAreas
        };
        while (!Menu.Exiting)
        {
            area = Menu.Choose(page, area);
            if (area < 0) break;
            int group = Math.Max(0, areas[area].Branches.IndexOf(origin));
            while (!Menu.Exiting)
            {
                var (index, key) = Menu.Select(() => Groups(area), group,
                    (_, delta) => area = (area + delta + areas.Length) % areas.Length);
                if (index < 0) break;
                group = index;
                var branch = areas[area].Branches[group];
                if (key == Key.Pick) return Entry(branch);
                if (key is Key.N or Key.M) return Neighbour(branch, key);
                if (Connections(branch) is { } next) return next;
            }
        }
        return null;
    }

    private void DrawAreas(Layout view)
    {
        view.Heading();
        int count = Talents.Areas.Length;
        int groups = Talents.Areas[0].Branches.Length;
        int nodes = _branches[0].Nodes.Length;
        // Keep the entire ring visible on a 42-column screen. Enter reveals individual nodes.
        int classWidth = view.Page.Options.Max(o => o.Label.Length) + 5;
        bool detailed = view.Width >= classWidth + groups * (nodes + 1);
        int cell = detailed ? nodes + 1 : 2;
        int start = view.Width - groups * cell;
        int step = view.Bottom >= 2 * count + groups + 6 ? 2 : 1;
        int areaColumn = classWidth + 2;
        bool showNames = start - areaColumn - 1 >= Talents.Areas.Max(a => a.Name.Length);
        view.Caption(2, 1, (showNames ? areaColumn : start) - 4, "КЛАСС");
        if (showNames) view.Caption(areaColumn, 1, start - areaColumn - 1, "ОБЛАСТЬ");
        for (int j = 0; j < groups; j++)
            view.Screen.Text(start + cell * j, 1, cell - 1, $"{j + 1}", Tone.Copper, true);

        for (int i = 0; i < count; i++)
        {
            int y = 2 + i * step;
            var area = Talents.Areas[i];
            if (i == view.Choice)
            {
                view.Screen.Fill(0, y, view.Width, 1, Tone.Rust);
                view.Screen.Put(0, y, '▸', Tone.Gold);
            }
            view.Screen.Text(2, y, 1, $"{i + 1}", Tone.Copper);
            view.Screen.Text(4, y, start - 5, view.Page.Options[i].Label, i == view.Choice ? Tone.Gold : Tone.Paper);
            if (showNames) view.Screen.Text(areaColumn, y, start - areaColumn - 1, area.Name, Tone.Copper);
            for (int j = 0; j < groups; j++)
            {
                var b = area.Branches[j];
                int x = start + cell * j;
                string status = detailed ? GroupMarks(b) : AreaMark(b);
                var ink = i == view.Choice ? Tone.Gold : Hero.Has(b.Junction) ? Tone.Teal : Tone.Paper;
                view.Screen.Text(x, y, cell - 1, status, ink);
                if (j + 1 < groups) view.Screen.Put(x + cell - 1, y, '─', Tone.Edge);
            }
        }

        int legend = 2 + count * step;
        view.Screen.Text(2, legend, view.Width - 4, detailed ? Legend : "● начата  ◇ переход  · обычный вход", Tone.Teal);
        view.Details(0, legend + 1, view.Width, view.Bottom - legend - 1);
    }

    private Page Groups(int areaIndex)
    {
        var area = Talents.Areas[areaIndex];
        var options = area.Branches.Select(branch => new Option(branch.Name, GroupMarks(branch))).ToArray();
        return new Page(area.Name, options, i =>
        {
            var b = area.Branches[i];
            var panel = new Panel();
            if (b == Talents.Start(area.Class)) panel.Title("Старт · " + Archetypes.For(area.Class).Name);
            Neighbours(panel, Hero, b);
            return panel;
        })
        {
            Tag = $"← {areaIndex + 1}/{Talents.Areas.Length} →",
            Shortcuts = [Key.K, Key.N, Key.M],
            Footer = "←→ область  Enter группа  K связи  Esc",
            Draw = view =>
            {
                view.Heading();
                view.Screen.Text(2, 1, view.Width - 4, Legend, Tone.Teal);
                if (view.Wide) DrawColumns(view, 2, "ГРУППА", "СВЯЗИ");
                else
                {
                    view.Choices(0, 2, view.Width, options.Length);
                    int y = options.Length + 2;
                    view.Details(0, y, view.Width, view.Bottom - y);
                }
            }
        };
    }

    private static void DrawColumns(Layout view, int top, string choices, string description)
    {
        // Leave space for the six node marks beside even the longest group name.
        int left = Math.Clamp(view.Width / 2, 37, 46);
        int right = view.Width - left;
        int rows = view.Bottom - top - 1;
        view.Screen.Fill(0, top, left, rows + 1, Tone.Slate);
        view.Caption(2, top, left - 4, choices);
        view.Caption(left + 2, top, right - 4, description);
        view.Choices(0, top + 1, left, rows);
        view.Details(left, top + 1, right, rows);
    }

    private Talent Entry(TalentBranch branch)
    {
        if (TalentPreview.CanSkipRoot(Hero, branch)) return branch.Junction;
        if (!Hero.Has(branch.Junction)) return Hero.Has(branch.Root) ? branch.Junction : branch.Root;
        return branch.Nodes.Skip(2).FirstOrDefault(t => Talents.CanReach(t, Hero.Learned), branch.Root);
    }

    private Talent? Connections(TalentBranch from)
    {
        var links = Talents.Neighbours(from);
        var options = links.Select((branch, index) =>
        {
            string key = index switch { 0 => "N", 1 => "M", _ => "*" };
            string wire = index + 1 == links.Length ? "└─" : "├─";
            bool shortcut = TalentPreview.CanSkipRoot(Hero, branch);
            return new Option(branch.Name, shortcut ? "узел 2" : "", shortcut ? Tone.Teal : Tone.Paper, Marker: wire + key);
        }).ToArray();
        var page = new Page("Переходы", options, i =>
        {
            var branch = links[i];
            var node = Entry(branch);
            var panel = new Panel
            {
                { Talents.AreaOf(branch).Name + " · " + branch.Name, Tone.Gold },
                $"Enter → {Talents.Describe(node).Name}",
                GroupMarks(branch) + "  " + (i < 2 ? "по кругу" : "поперёк карты")
            };
            if (TalentPreview.CanSkipRoot(Hero, branch))
                panel.Add($"Можно пропустить «{Talents.Describe(branch.Root).Name}».", Tone.Teal);
            else if (!Hero.Has(branch.Junction) && !Hero.Has(branch.Root))
                panel.Hint("Для перехода ко второму узлу изучите ключевой талант исходной группы.");
            panel.Hint(Legend);
            return panel;
        })
        {
            Header = new Panel { { from.Name, Tone.Gold }, "N/M по кругу  * поперёк карты" },
            Tag = $"Очки: {Hero.Points}",
            Shortcuts = [Key.N, Key.M],
            Footer = "↑↓ выбор  Enter к узлу  []  Esc назад",
            Draw = view =>
            {
                view.Heading();
                int top = view.Header(1);
                if (view.Wide) DrawColumns(view, top, "СОСЕДИ", "КУДА ВЕДЁТ ПЕРЕХОД");
                else view.ListAndDetails(top, "СОСЕДИ", "КУДА ВЕДЁТ ПЕРЕХОД");
            }
        };
        var (index, key) = Menu.Select(() => page, 0);
        if (index < 0) return null;
        return key is Key.N or Key.M ? Neighbour(from, key) : Entry(links[index]);
    }
}
