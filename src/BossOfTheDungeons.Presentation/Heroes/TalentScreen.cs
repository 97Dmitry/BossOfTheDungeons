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
                int group = Learn(Start(section) + index);
                section = SectionOf(group);
                selected = group - Start(section);
            }
        }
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
            Shortcuts = [Key.R],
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
        view.Controls = view.Width >= 68
            ? $"←→ раздел   ↑↓ выбор   Enter / 1–{count}   R сброс   [ ] текст   Esc назад"
            : $"←→ раздел  1–{count}  R сброс  [ ] Esc ?";
        if (view.Wide) view.ListAndDetails(view.Bottom >= 22 ? 2 : 1, groups, "ТАЛАНТЫ ГРУППЫ");
        else
        {
            view.Caption(2, 1, view.Width - 4, groups);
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

    // Keep conditional talents available: the player can change skills and equipment in camp.
    internal static string? Caution(Character hero, Talent id)
    {
        var stats = hero.Stats();
        bool CanApply(Status effect)
        {
            return hero.Skills.Prepend(SkillId.Basic).Any(skill =>
                SkillPlan.Build(hero, stats, skill).Inflicts(hero, critical: stats.CriticalChance > 0).Contains(effect));
        }

        return id switch
        {
            Talent.LightStep when stats.HasShield => "Снимите щит, чтобы получить бонус.",
            Talent.BarrierStride when stats.Barrier == 0 => "Вы начинаете бой без барьера. Чтобы ускориться, получите барьер в бою.",
            Talent.LingeringChill when !hero.Skills.Any(skill => SkillPlan.Build(hero, stats, skill).SlowPercent > 0) =>
                "Добавьте «Замедление» или «Тяжёлый воздух» без «Жестокости».",
            Talent.Shieldcraft when hero.Has(Talent.Conduit) => "«Проводник» снижает броню до нуля. Щит не даст барьера.",
            Talent.Shieldcraft or Talent.ShieldLine or Talent.Buckler or Talent.IronWall when !stats.HasShield =>
                "Сейчас щит не надет.",
            Talent.Heavy or Talent.Haft or Talent.Counterweight or Talent.HeavyGuard or Talent.CrushArmor or
                Talent.Cleave or Talent.GiantSlayer when !stats.TwoHanded => "Сейчас нет двуручного оружия.",
            Talent.TwinBlades or Talent.Balance or Talent.PairedFangs or Talent.Parry or Talent.OpenVeins or
                Talent.TwinFocus or Talent.TwinDrain when !stats.DualWield =>
                "Сейчас не хватает второго клинка.",
            Talent.Conduit when hero.Has(Talent.Shieldcraft) => "«Щитовик» перестанет давать барьер.",
            Talent.Meteor when hero.Path == Ascendancy.Assassin => "Из-за «Метеора» способность Ассасина не сработает.",
            Talent.Meteor when hero.Has(Talent.Needle) || hero.Links.ContainsKey(Support.OnCritical) || hero.Wears(Relic.Rod) =>
                "Эффекты, зависящие от крита, перестанут срабатывать.",
            Talent.Needle or Talent.Precision or Talent.Ambush or Talent.ChargedEdge or Talent.Stiletto or
                Talent.QuickHands or Talent.CrushArmor when hero.Has(Talent.Meteor) =>
                "«Метеор» исключает критические удары.",
            Talent.Riposte when hero.Links.ContainsKey(Support.OnGuard) =>
                "Оставьте ману с прошлого хода, чтобы сработал «Дозор».",
            Talent.Shatter or Talent.FractureIgnition when !CanApply(Status.Fracture) =>
                "Ваши удары не накладывают излом. Попробуйте «Разлом».",
            Talent.Thirst when !CanApply(Status.Bleed) => "«Стальной удар» вызывает кровотечение.",
            Talent.Corrosion or Talent.Outbreak or Talent.VenomFocus when !CanApply(Status.Poison) =>
                "«Двойной удар» и «Споровый дождь» отравляют врагов.",
            Talent.Storm when !CanApply(Status.Shock) => "«Грозовая сеть» накладывает шок.",
            Talent.Pyre or Talent.Tinder when hero.Has(Talent.BurnToPoison) => "Поджог от попаданий заменён ядом.",
            Talent.Pyre or Talent.Tinder or Talent.MagicToFire or Talent.BurnToPoison
                when !CanApply(Status.Burn) && !hero.Has(Talent.FractureIgnition) =>
                "Добавьте поджог, например «Огнивом» или «Ожогом».",
            Talent.Rejoinder or Talent.ReflexFocus or Talent.ReflexDrain or Talent.ReflexWard or Talent.Preparation
                when !hero.Links.Keys.Any(Skill.IsReaction) => "В активном наборе нет реакций.",
            _ => null
        };
    }

    internal static void Map(Panel panel, Character hero, Talent goal)
    {
        var path = Talents.ShortestPath(goal, hero.Learned);
        string Symbol(Talent id)
        {
            int step = path.Length > 1 ? path.IndexOf(id) : -1;
            return step < 0 ? Mark(hero, id) : (step + 1).ToString();
        }

        var b = Talents.Branches.First(g => g.Nodes.Contains(goal));
        panel.Title(b.Name);
        panel.Add($"{Symbol(b.Root)}──{Symbol(b.Junction)}──[{Symbol(b.Focus)}│{Symbol(b.OtherFocus)}]" +
            $"──[{Symbol(b.Keystone)}│{Symbol(b.OtherKeystone)}]", Tone.Gold);
        if (path.Length > 1) panel.Hint($"1–{path.Length}: путь до таланта");
        panel.Hint("● взят ◇ открыт · закрыт × исключён");
        panel.Hint("В паре [·│·] выберите один талант.");
    }

    private Panel Description(int index)
    {
        var panel = new Panel();
        var branch = _branches[index];
        panel.Title("1 → 2 → 3 или 4 → 5 или 6");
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
            var path = Talents.ShortestPath(id, Hero.Learned);
            return $"Путь за {path.Length} очк.: " + string.Join(" → ", path.Select(t => Talents.Describe(t).Name));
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
            panel.Add(node.Effect);
            if (Caution(Hero, id) is { } caution) panel.Add(caution, Tone.Red);
            Preview(panel, id);
            if (choices[index].Blocked == null) panel.Add("Enter — потратить 1 очко.", Tone.Teal);
            panel.Space();
            Map(panel, Hero, id);
            return panel;
        }
        return new Page(tree.Name, choices, Details)
        {
            Adjust = "группа",
            Shortcuts = [Key.E, Key.F, Key.X, Key.C],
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
        view.Controls = view.Width >= 74
            ? "E/F по связям   X к началу связи   C вернуться   ←→ группа   [ ]   Esc"
            : "E/F ветви  X вверх  C назад  ←→ [ ] Esc";
        view.ListAndDetails(view.Bottom >= 22 ? 3 : 2, "3 или 4  ·  5 или 6", impact);
    }

    private (int Branch, int Selected) Browse(int branch)
    {
        var page = Branch(branch);
        int start = 0;
        while (start < page.Options.Count && page.Options[start].Blocked != null) start++;
        int selected = start < page.Options.Count ? start : 0;
        var trail = new Stack<int>();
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
            if (key == Key.C)
            {
                if (trail.TryPop(out int previous)) selected = previous;
                continue;
            }
            var group = _branches[branch].Nodes;
            var current = group[selected];
            var links = key == Key.X
                ? Talents.Rule(current).Parents.OrderByDescending(Hero.Has)
                : group.Where(node => Talents.Rule(node).Parents.Contains(current));
            var next = key == Key.F ? links.LastOrDefault(current) : links.FirstOrDefault(current);
            if (next == current) continue;
            trail.Push(selected);
            selected = group.IndexOf(next);
        }
    }

    private int Learn(int branch)
    {
        while (!Menu.Exiting)
        {
            int selected;
            (branch, selected) = Browse(branch);
            if (selected < 0) break;
            var nodes = _branches[branch].Nodes;
            var id = nodes[selected];
            if (Talents.Rule(id).Excludes is { } excluded)
            {
                var node = Talents.Describe(id);
                var summary = new Panel { { $"Исключит: {Talents.Describe(excluded).Name}", Tone.Red } };
                summary.Add(node.Effect);
                if (Caution(Hero, id) is { } caution) summary.Add(caution, Tone.Red);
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
