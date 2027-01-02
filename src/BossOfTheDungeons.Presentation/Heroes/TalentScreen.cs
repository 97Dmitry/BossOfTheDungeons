namespace BossOfTheDungeons.Presentation.Heroes;

internal sealed partial class TalentScreen(Session session)
{
    private Character Hero => session.Hero;
    private Menu Menu => session.Menu;
    private static readonly (string Name, Talent Root)[] Sections =
    [
        ("Основы", Talent.Vigor), ("Типы урона", Talent.Temper), ("Состояния", Talent.Barb),
        ("Способы атаки", Talent.Bodkin), ("Снаряжение и ресурсы", Talent.IronFrame),
        // The first four groups of each area also appear in the subject index above.
        .. Talents.Areas.Select(area => (area.Name, area.Branches[4].Root))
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
                var current = key == Key.O ? Talents.Start(Hero.Class) : _branches[Start(section) + index];
                var target = key == Key.Pick ? current.Root : Destination(current, key);
                if (target == null) continue;
                int group = Learn(BranchOf(target.Value), key is Key.Pick or Key.T ? null : target);
                section = SectionOf(group);
                selected = group - Start(section);
            }
        }
    }

    private Talent? Destination(TalentBranch branch, Key key) => key switch
    {
        Key.T => Talents.Start(Hero.Class).Root,
        Key.G => Search(false),
        Key.V => Search(true),
        Key.O => BrowseAreas(branch),
        Key.K => Connections(branch),
        _ => null
    };

    private Talent? Search(bool available)
    {
        string? query = available ? "" : EditQuery("");
        Talent? focus = null;
        while (query != null && !Menu.Exiting)
        {
            var results = query.Length == 0 && !available
                ? Talents.Branches.SelectMany(b => b.Nodes).ToArray()
                : TalentSearch.Find(query, available ? Hero : null).ToArray();
            int first = focus is { } talent ? Math.Max(0, Array.IndexOf(results, talent)) : 0;
            var options = results.Length == 0
                ? [new Option("Назад")]
                : results.Select(id => new Option(Talents.Describe(id).Name, Marker: Mark(Hero, id))).ToArray();
            Panel Details(int i)
            {
                if (results.Length == 0)
                    return new Panel { available ? $"По запросу «{query}» нет доступных талантов." :
                        $"По запросу «{query}» ничего не найдено." };
                var id = results[i];
                var panel = new Panel
                {
                    { _branches[BranchOf(id)].Name, Tone.Gold },
                    "Enter — показать на карте.",
                    Talents.Describe(id).Effect
                };
                if (Reason(id) is { } reason) panel.Hint(reason);
                return panel;
            }

            var page = new Page(available ? "Доступные таланты" : "Поиск талантов", options, Details)
            {
                Tag = query.Length == 0 ? $"Очки: {Hero.Points}" : query,
                Shortcuts = [Key.V, Key.G],
                Footer = (available ? "V все" : "V доступные") +
                    (results.Length == 0 ? "  G поиск  Esc назад" : "  G поиск  Enter  [] Esc")
            };
            var (index, key) = Menu.Select(() => page, first);
            if (index < 0) return null;
            focus = results.Length == 0 ? null : results[index];
            if (key == Key.Pick) return focus;
            if (key == Key.V) available = !available;
            if (key == Key.G) query = EditQuery(query) ?? query;
        }
        return null;

        string? EditQuery(string current) =>
            Menu.Edit("Поиск талантов", current, 32, "Введите часть названия таланта или группы.");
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
            Shortcuts = [Key.R, Key.T, Key.G, Key.O, Key.K, Key.V],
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
        panel.Hint("O — карта областей. K — соседние группы. V — доступные таланты.");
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
        const string shortcuts = "O карта   K связи   V доступные";
        if (view.Wide)
        {
            view.Screen.Text(2, 1, view.Width - 4, shortcuts, Tone.Teal, true);
            view.ListAndDetails(2, groups, "ТАЛАНТЫ ГРУППЫ");
        }
        else
        {
            view.Caption(2, 1, view.Width - 4, groups + "  T класс");
            view.Screen.Text(2, 2, view.Width - 4, shortcuts, Tone.Teal);
            view.Choices(0, 3, view.Width, count);
            view.Details(0, 3 + count, view.Width, view.Bottom - 3 - count);
        }
    }

    private Panel Description(int index)
    {
        var panel = new Panel();
        var branch = _branches[index];
        panel.Title(TalentPreview.CanSkipRoot(Hero, branch) || SkippedRoot(Hero, branch)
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
            if (id == tree.Junction && TalentPreview.CanSkipRoot(Hero, tree))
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
            Shortcuts = [Key.E, Key.F, Key.X, Key.C, Key.N, Key.M, Key.T, Key.G, Key.O, Key.K, Key.V],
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
        string position = $"← {name} · {branch - Start(section) + 1}/{GroupCount(section)} →";
        view.Screen.Text(1, 1, view.Width - 2,
            view.Wide ? position + "   O карта   K связи   V доступные" : position, Tone.Copper, true);
        var id = _branches[branch].Nodes[view.Choice];
        var other = Talents.Rule(id).Excludes;
        string impact = other is { } pair
            ? $"{(Hero.Has(pair) ? "Уже выбран" : Hero.Has(id) ? "Исключён" : "Исключит")}: {Talents.Describe(pair).Name}"
            : "ЭФФЕКТ И ПУТЬ";
        view.Controls = view.Wide
            ? "E/F ветви  X вверх  C назад  N/M соседи  T класс  G поиск  ←→ [ ] Esc"
            : "E/F X C N/M T G O карта V K связи []";
        view.ListAndDetails(view.Bottom >= 22 ? 3 : 2, "3 или 4  ·  5 или 6", impact);
    }

    private Talent Neighbour(TalentBranch branch, Key key)
    {
        var other = Talents.Neighbours(branch)[key is Key.N or Key.E ? 0 : 1];
        return Entry(other);
    }

    private Talent? Follow(TalentBranch branch, Talent current, Key key)
    {
        if (key is Key.T or Key.G or Key.O or Key.K or Key.V) return Destination(branch, key);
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
        int start = TalentPreview.CanSkipRoot(Hero, group) || SkippedRoot(Hero, group) ? 1 : 0;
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
