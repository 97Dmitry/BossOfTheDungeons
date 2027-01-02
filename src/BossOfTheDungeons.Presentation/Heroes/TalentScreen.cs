using System.Collections.Immutable;

namespace BossOfTheDungeons.Presentation.Heroes;

internal sealed class TalentScreen(Session session)
{
    private Character Hero => session.Hero;
    private Menu Menu => session.Menu;
    private static readonly (string Name, Talent Root)[] Sections =
    [
        ("Основы", Talent.Vigor), ("Типы урона", Talent.Temper), ("Состояния", Talent.Barb),
        ("Способы атаки", Talent.Bodkin), ("Снаряжение и ресурсы", Talent.IronFrame)
    ];

    private readonly TalentBranch[] _branches = Talents.Branches.ToArray();
    private int Start(int section) => Array.FindIndex(_branches, b => b.Root == Sections[section].Root);

    private int BranchOf(Talent id) => Array.FindIndex(_branches, b => b.Nodes.Contains(id));

    private int SectionOf(int group)
    {
        int section = Sections.Length - 1;
        while (Start(section) > group) section--;
        return section;
    }

    private int GroupCount(int section) =>
        (section + 1 < Sections.Length ? Start(section + 1) : _branches.Length) - Start(section);

    public void Open()
    {
        int section = 0, selected = 0;
        while (!Menu.Exiting)
        {
            var (index, key) = Menu.Select(() => Overview(section), selected,
                (_, delta) => section = (section + delta + Sections.Length) % Sections.Length);
            if (index < 0) return;
            selected = index;
            if (key == Key.R) Refund();
            else
            {
                Talent? target = key switch
                {
                    Key.T => Talents.Start(Hero.Class).Root,
                    Key.G => Search(),
                    _ => _branches[Start(section) + index].Root
                };
                if (target == null) continue;
                int group = Learn(BranchOf(target.Value), key == Key.G ? target : null);
                section = SectionOf(group);
                selected = group - Start(section);
            }
        }
    }

    private Talent? Search()
    {
        var query = Menu.Edit("Поиск талантов", "", 32, "Введите часть названия таланта или группы.");
        if (query == null) return null;
        var results = TalentSearch.Find(query).ToArray();
        if (results.Length == 0)
        {
            Menu.Show("Поиск талантов", new Panel { $"По запросу «{query}» ничего не найдено." });
            return null;
        }
        var options = results.Select(id => new Option(Talents.Describe(id).Name, Marker: Mark(Hero, id))).ToArray();
        int picked = Menu.Choose(new Page("Поиск талантов", options, i =>
        {
            var id = results[i];
            var panel = new Panel
            {
                { _branches[BranchOf(id)].Name, Tone.Gold },
                "Enter — показать на карте.",
                Talents.Describe(id).Effect
            };
            if (Reason(id) is { } reason) panel.Hint(reason);
            return panel;
        }) { Tag = query });
        return picked < 0 ? null : results[picked];
    }

    private Page Overview(int section)
    {
        int start = Start(section);
        var choices = _branches.Skip(start).Take(GroupCount(section)).Select(branch =>
        {
            int spent = branch.Nodes.Count(Hero.Has);
            return new Option(branch.Name, $"{spent}/{Talents.PointsPerBranch}", spent > 0 ? Tone.Teal : Tone.Paper);
        }).ToArray();
        return new Page($"Общие таланты · {section + 1}/{Sections.Length}", choices, i => Description(start + i))
        {
            Tag = $"Очки: {Hero.Points}",
            Aside = _ => Illustrations.Hero(Hero.Class),
            Adjust = "раздел",
            Shortcuts = [Key.R, Key.T, Key.G],
            Draw = view => DrawOverview(view, section)
        };
    }

    internal static void Summary(Panel panel, Character hero)
    {
        panel.Title($"Свободно: {hero.Points} · Изучено: {hero.Learned.Count}");
        var branches = Talents.Branches;
        foreach (var group in branches)
        {
            int spent = group.Nodes.Count(hero.Has);
            if (spent > 0) panel.Add($"{group.Name} · {spent}/{Talents.PointsPerBranch}", Tone.Teal);
        }
        panel.Add($"Групп талантов — {branches.Length}. Начните с любой, независимо от класса.");
        panel.Hint("←→ разделы: " + string.Join(", ", Sections.Select(s => s.Name)) + ".");
        panel.Hint("За каждый новый уровень вы получаете 1 очко. R — сброс общих талантов.");
    }

    private void Refund()
    {
        if (Hero.Learned.Count == 0 || Hero.Gold < Hero.RefundCost)
        {
            Menu.Show("Сброс талантов", new Panel { Hero.Learned.Count == 0
                ? "Вы ещё не изучили общие таланты."
                : $"Нужно {Hero.RefundCost} золота. У вас {Hero.Gold}." });
            return;
        }
        if (Menu.Confirm("Сброс талантов", new Panel
            {
                $"Вернуть {Hero.Learned.Count} очк. за {Hero.RefundCost} золота?",
                "Сбросятся все общие таланты. Развитие подкласса сохранится."
            }, "Сбросить"))
            session.Play(new Decision.Refund());
    }

    private static void DrawOverview(Layout view, int section)
    {
        view.Heading();
        string groups = $"← {Sections[section].Name} →";
        int count = view.Page.Options.Count;
        view.Controls = view.Wide
            ? $"←→ раздел  1–{count}  T класс  G поиск  R сброс  [ ] текст  Esc назад"
            : $"←→ раздел 1–{count} G поиск R сброс [] Esc";
        if (view.Wide) view.ListAndDetails(view.Bottom >= 22 ? 2 : 1, groups, "ТАЛАНТЫ ГРУППЫ");
        else
        {
            view.Caption(2, 1, view.Width - 4, groups + "  T класс");
            view.Choices(0, 2, view.Width, count);
            view.Details(0, 2 + count, view.Width, view.Bottom - 2 - count);
        }
    }

    private static string Mark(Character hero, Talent id)
    {
        if (hero.Has(id)) return "●";
        if (Talents.Rule(id).Excludes is { } other && hero.Has(other)) return "×";
        return Talents.CanReach(id, hero.Learned) ? "◇" : "·";
    }

    private static bool Shortcut(Character hero, TalentBranch branch) =>
        !hero.Has(branch.Root) && Talents.CanReach(branch.Junction, hero.Learned);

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
            string entry = fromNeighbour || Shortcut(hero, b) || SkippedRoot(hero, b) ? "  " : "──";
            panel.Add($"{Symbol(b.Root)}{entry}{Symbol(b.Junction)}──[{Symbol(b.Focus)}│{Symbol(b.OtherFocus)}]" +
                $"──[{Symbol(b.Keystone)}│{Symbol(b.OtherKeystone)}]", Tone.Gold);
        }

        if (routes.IsEmpty) DrawRoute([]);
        foreach (var route in routes) DrawRoute(route);
        if (!routes.IsEmpty && routes[0].Length > 1) panel.Hint($"1–{routes[0].Length} — порядок изучения");
        panel.Hint("● взят ◇ открыт · закрыт × исключён");
        panel.Hint("В паре [·│·] выберите один талант.");
        var neighbours = Talents.Neighbours(b);
        void Link(string key, TalentBranch other)
        {
            if (Shortcut(hero, other)) panel.Add($"{key} {other.Name} · с узла 2", Tone.Teal);
            else panel.Add($"{key} {other.Name}", Tone.Copper);
        }
        Link("N ←", neighbours[0]);
        Link("M →", neighbours[1]);
        panel.Hint("Возьмите 5 или 6, чтобы открыть");
        panel.Hint("второй узел в обеих группах.");
    }

    private Panel Description(int index)
    {
        var panel = new Panel();
        var branch = _branches[index];
        panel.Title(Shortcut(Hero, branch) || SkippedRoot(Hero, branch)
            ? "Сразу к узлу 2 → 3 или 4 → 5 или 6"
            : "1 → 2 → 3 или 4 → 5 или 6");
        panel.Hint($"T — начало для класса · {Talents.Start(Hero.Class).Name}");
        panel.Hint("Enter — открыть группу. По 1 очку за талант.");
        panel.Space();
        foreach (var id in branch.Nodes)
        {
            if (id == branch.Focus) panel.Title("Развилка  ·  один из двух");
            if (id == branch.Keystone) panel.Title("Ключевой талант  ·  один из двух");
            var node = Talents.Describe(id);
            panel.Add($"{Mark(Hero, id)} {node.Name}", Hero.Has(id) ? Tone.Teal : Tone.Blue);
            panel.Add(node.Effect);
            panel.Space();
        }
        return panel;
    }

    private string? Reason(Talent id)
    {
        if (Hero.Has(id)) return "Уже изучено.";
        if (Talents.Rule(id).Excludes is { } other && Hero.Has(other))
            return $"Уже выбран «{Talents.Describe(other).Name}». Можно сбросить таланты в лагере.";
        if (!Talents.CanReach(id, Hero.Learned))
        {
            var routes = Talents.Routes(id, Hero.Learned);
            int cost = routes[0].Length;
            var steps = Enumerable.Range(0, cost).Select(i =>
                string.Join(" или ", routes.Select(route => route[i]).Distinct().Select(t => Talents.Describe(t).Name)));
            return $"Путь за {cost} очк. " + string.Join(" → ", steps);
        }
        return Hero.Points == 0 ? "Нужны очки талантов." : null;
    }

    private Page Branch(int branch)
    {
        var tree = _branches[branch];
        var nodes = tree.Nodes;
        var choices = nodes.Select(t => new Option(Talents.Describe(t).Name,
            Talents.Rule(t).Excludes is { } other ? $"или {nodes.IndexOf(other) + 1}" : "", Hero.Has(t) ? Tone.Teal : Tone.Blue,
            Blocked: Reason(t), Marker: Mark(Hero, t))).ToArray();
        Panel Details(int index)
        {
            var id = nodes[index];
            var node = Talents.Describe(id);
            var panel = new Panel { { node.Name, Tone.Gold } };
            if (id == tree.Junction && Shortcut(Hero, tree))
                panel.Add("Сразу к узлу 2 за 1 очко.", Tone.Teal);
            panel.Add(node.Effect);
            if (TalentPreview.Caution(Hero, id) is { } caution) panel.Add(caution, Tone.Red);
            Preview(panel, id);
            if (choices[index].Blocked == null) panel.Add("Enter — потратить 1 очко.", Tone.Teal);
            panel.Space();
            Map(panel, Hero, id);
            return panel;
        }
        return new Page(tree.Name, choices, Details)
        {
            Adjust = "группа",
            Shortcuts = [Key.E, Key.F, Key.X, Key.C, Key.N, Key.M, Key.T, Key.G],
            Tag = $"Очки: {Hero.Points}",
            Aside = _ => Illustrations.Hero(Hero.Class),
            Draw = view => DrawBranch(view, branch)
        };
    }

    private void Preview(Panel panel, Talent id)
    {
        if (Hero.PreviewLearning(id) is not { } candidate) return;
        GearInfo.CompareBuild(panel, Hero, candidate, Hero.Stats(), candidate.Stats(), [.. Hero.Inventory.Equipped.Values]);
    }

    private void DrawBranch(Layout view, int branch)
    {
        view.Heading();
        int section = SectionOf(branch);
        string name = Sections[section].Name;
        view.Screen.Text(1, 1, view.Width - 2, $"← {name} · {branch - Start(section) + 1}/{GroupCount(section)} →", Tone.Copper, true);
        var id = _branches[branch].Nodes[view.Choice];
        var other = Talents.Rule(id).Excludes;
        string impact = other is { } pair
            ? $"{(Hero.Has(pair) ? "Уже выбран" : Hero.Has(id) ? "Исключён" : "Исключит")}: {Talents.Describe(pair).Name}"
            : "ЭФФЕКТ И ПУТЬ";
        view.Controls = view.Wide
            ? "E/F ветви  X вверх  C назад  N/M соседи  T класс  G поиск  ←→ [ ] Esc"
            : "E/F X C N/M соседи T G поиск ←→ [] Esc";
        view.ListAndDetails(view.Bottom >= 22 ? 3 : 2, "3 или 4  ·  5 или 6", impact);
    }

    private Talent Neighbour(TalentBranch branch, Key key)
    {
        var other = Talents.Neighbours(branch)[key is Key.N or Key.E ? 0 : 1];
        return Shortcut(Hero, other) ? other.Junction : other.Root;
    }

    private Talent? Follow(TalentBranch branch, Talent current, Key key)
    {
        if (key == Key.T) return Talents.Start(Hero.Class).Root;
        if (key == Key.G) return Search();
        var rule = Talents.Rule(current);
        if (key == Key.X) return rule.Parents.OrderByDescending(Hero.Has).FirstOrDefault(current);
        if (key is Key.N or Key.M || rule.Keystone) return Neighbour(branch, key);
        var children = branch.Nodes.Where(node => Talents.Rule(node).Parents.Contains(current));
        return key == Key.F ? children.LastOrDefault(current) : children.FirstOrDefault(current);
    }

    private (int Branch, int Selected) Browse(int branch, Talent? focus)
    {
        var page = Branch(branch);
        var group = _branches[branch];
        int start = Shortcut(Hero, group) || SkippedRoot(Hero, group) ? 1 : 0;
        while (start < page.Options.Count && page.Options[start].Blocked != null) start++;
        int selected = start < page.Options.Count ? start : 0;
        if (focus is { } id) selected = group.Nodes.IndexOf(id);
        var trail = new Stack<Talent>();
        while (true)
        {
            var (index, key) = Menu.Select(() => page, selected, (_, delta) =>
            {
                branch = (branch + delta + _branches.Length) % _branches.Length;
                page = Branch(branch);
                trail.Clear();
            });
            if (index < 0) return (branch, -1);
            selected = index;
            if (key == Key.Pick) return (branch, selected);
            var current = _branches[branch].Nodes[selected];
            Talent next;
            if (key == Key.C)
            {
                if (!trail.TryPop(out next)) continue;
            }
            else
            {
                if (Follow(_branches[branch], current, key) is not { } target || target == current) continue;
                trail.Push(current);
                next = target;
            }
            int destination = BranchOf(next);
            if (destination != branch)
            {
                branch = destination;
                page = Branch(branch);
            }
            selected = _branches[branch].Nodes.IndexOf(next);
        }
    }

    private int Learn(int branch, Talent? focus)
    {
        while (!Menu.Exiting)
        {
            int selected;
            (branch, selected) = Browse(branch, focus);
            focus = null;
            if (selected < 0) break;
            var nodes = _branches[branch].Nodes;
            var id = nodes[selected];
            if (Talents.Rule(id).Excludes is { } excluded)
            {
                var node = Talents.Describe(id);
                var summary = new Panel { { $"Исключит: {Talents.Describe(excluded).Name}", Tone.Red } };
                summary.Add(node.Effect);
                if (TalentPreview.Caution(Hero, id) is { } caution) summary.Add(caution, Tone.Red);
                Preview(summary, id);
                if (!Menu.Confirm(node.Name, summary, "Изучить за 1 очко")) continue;
            }
            session.Play(new Decision.Learn(id));
            if (Hero.Points == 0 || !nodes.Any(t => Talents.CanReach(t, Hero.Learned))) break;
        }
        return branch;
    }

    internal static void AppendPathItem(Panel panel, Ascendancy path)
    {
        panel.Space();
        var item = Uniques.For(path);
        panel.Add($"Редкая добыча · {item.Name}", GearInfo.Color(item));
        panel.Add(item.Effect);
        var sources = MonsterLoot.SourcesFor(path).Select(kind => Bestiary.Get(kind).Name);
        panel.Hint($"Где искать: {string.Join(" · ", sources)}.");
    }

    public void Specialize()
    {
        if (Hero.Path != Ascendancy.None)
        {
            PathScreen.Open(session);
            return;
        }
        var paths = Talents.Paths(Hero.Class);
        var options = paths.Select(id => new Option(Talents.Describe(id).Name, Color: Tone.Violet)).ToArray();
        int choice = Menu.Choose(new Page("Подкласс", options, i =>
        {
            var path = Talents.Describe(paths[i]);
            var panel = new Panel { { path.Name, Tone.Gold }, path.Effect, "", { "До конца похода сменить подкласс нельзя.", Tone.Red } };
            if (paths[i] == Ascendancy.Assassin && Hero.Has(Talent.Meteor))
                panel.Add("«Метеор» исключает критические удары. Чтобы способность работала, сбросьте общие таланты.", Tone.Red);
            AppendPathItem(panel, paths[i]);
            PathScreen.Branches(panel, paths[i]);
            return panel;
        })
        { Header = Labels.Overview(Hero) });
        if (choice < 0) return;
        var node = Talents.Describe(paths[choice]);
        if (Menu.Confirm(node.Name, $"До конца похода сменить подкласс нельзя. {node.Effect}", "Выбрать"))
            session.Play(new Decision.Specialize(paths[choice]));
    }
}
