namespace BossOfTheDungeons.GUI;

internal sealed class TalentScreen(Session session)
{
    private Character Hero => session.Hero;
    private Menu Menu => session.Menu;
    private readonly TalentBranch[] _branches = [.. Talents.Branches, .. Talents.Personal(session.Hero.Class)];

    public void Open()
    {
        int selected = 0;
        while (!Menu.Exiting)
        {
            var choices = _branches.Select((b, i) =>
                new Option(b.Name, $"{b.Nodes.Count(Hero.Has)}/{Talents.PointsPerBranch}",
                    i < Talents.Branches.Length ? Tone.Paper : Tone.Teal)).ToArray();
            var page = new Page($"Таланты · {Hero.Profile.Name}", choices, Description)
            {
                Tag = $"Очки: {Hero.Points}",
                Aside = i => Portrait(_branches[i]),
                Shortcuts = [Key.R],
                Draw = DrawOverview
            };
            var (index, key) = Menu.Select(() => page, selected);
            if (index < 0) return;
            if (key == Key.R) Refund();
            else selected = Learn(index);
        }
    }

    private void Refund()
    {
        if (Hero.Learned.Count == 0 || Hero.Gold < Hero.RefundCost)
        {
            Menu.Show("Сброс талантов", new Panel { Hero.Learned.Count == 0
                ? "Вы ещё не изучали таланты."
                : $"Нужно {Hero.RefundCost} золота. У вас {Hero.Gold}." });
            return;
        }
        if (Menu.Confirm("Сброс талантов", new Panel
            {
                $"Вернуть {Hero.Learned.Count} очк. за {Hero.RefundCost} золота?",
                "Сбросятся общие и личные таланты. Специализация сохранится."
            }, "Сбросить"))
            session.Play(new Decision.Refund());
    }

    private Portrait Portrait(TalentBranch branch) =>
        branch.Skill is { } skill ? SkillScene.Portrait(skill) : Illustrations.Hero(Hero.Class);

    private static void DrawOverview(Layout view)
    {
        view.Heading();
        const string groups = "1–6 кольцо  ·  7–9 класс";
        view.Controls = view.Width >= 68
            ? "↑↓ выбор   Enter / 1–9 открыть   R сброс   [ ] текст   Esc назад"
            : "↑↓ Enter / 1–9  R сброс  [ ] Esc ?";
        if (view.Wide) view.ListAndDetails(view.Bottom >= 22 ? 2 : 1, groups, "РАЗВИЛКИ");
        else
        {
            view.Caption(2, 1, view.Width - 4, groups);
            int count = view.Page.Options.Count;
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
        var gear = hero.Inventory.Equipped.Values;
        bool CanApply(Status effect)
        {
            var stats = hero.Stats();
            return hero.Skills.Prepend(SkillId.Basic).Any(skill =>
                SkillPlan.Build(hero, stats, skill).Inflicts(hero, critical: stats.CriticalChance > 0).Contains(effect));
        }

        return id switch
        {
            Talent.Shieldcraft when hero.Has(Talent.Conduit) => "Проводник обнуляет броню. Щит не даст барьер.",
            Talent.Shieldcraft when !gear.Any(i => i.Weapon == WeaponItemTypeEnum.Shield) => "Сейчас щит не надет.",
            Talent.Heavy when !gear.Any(i => i.Weapon == WeaponItemTypeEnum.TwoHanded) => "Сейчас нет двуручного оружия.",
            Talent.TwinBlades when gear.Count(i => i.Weapon == WeaponItemTypeEnum.OneHanded) != 2 =>
                "Сейчас не хватает второго клинка.",
            Talent.Conduit when hero.Has(Talent.Shieldcraft) => "Щитовик перестанет давать барьер.",
            Talent.Meteor when hero.Path == Ascendancy.Assassin => "Метеор полностью отключает способность Ассасина.",
            Talent.Meteor when hero.Has(Talent.Needle) || hero.Links.ContainsKey(Support.OnCritical) || hero.Wears(Relic.Rod) =>
                "Эффекты, зависящие от крита, перестанут срабатывать.",
            Talent.Needle or Talent.Precision or Talent.Ambush when hero.Has(Talent.Meteor) =>
                "Метеор отключает критические удары.",
            Talent.Riposte when hero.Links.ContainsKey(Support.OnGuard) =>
                "Дозору понадобится мана, оставшаяся с прошлого хода.",
            Talent.Shatter when !CanApply(Status.Fracture) => "Текущие удары не накладывают излом. Попробуйте Разлом.",
            Talent.Thirst when !CanApply(Status.Bleed) => "Для кровотечения пригодится Стальной удар.",
            Talent.Corrosion or Talent.Outbreak when !CanApply(Status.Poison) =>
                "Для отравления подойдут Двойной удар и Споровый дождь.",
            Talent.Storm when !CanApply(Status.Shock) => "Для шока подойдёт Грозовая сеть.",
            _ => null
        };
    }

    public static void Map(Panel panel, Character hero, Talent? goal = null)
    {
        var path = goal is { } target ? Talents.ShortestPath(target, hero.Learned) : [];
        string Symbol(Talent id)
        {
            int step = path.Length > 1 ? path.IndexOf(id) : -1;
            return step < 0 ? Mark(hero, id) : (step + 1).ToString();
        }

        panel.Hint("           ╭────╮" + (path.Length > 1 ? $"  1–{path.Length}: путь" : ""));
        for (int i = 0; i < Talents.Branches.Length; i++)
        {
            var b = Talents.Branches[i];
            bool selected = goal.HasValue && b.Nodes.Contains(goal.Value);
            string nodes = $"{Symbol(b.Root)}──{Symbol(b.Junction)}──[{Symbol(b.Focus)}│{Symbol(b.OtherFocus)}]" +
                $"──[{Symbol(b.Keystone)}│{Symbol(b.OtherKeystone)}]";
            panel.Add($"{(selected ? '▸' : ' ')} {b.Name,-9}│ {nodes}", selected ? Tone.Gold : Tone.Paper);
            if (i + 1 < Talents.Branches.Length) panel.Hint("           │    │");
        }
        panel.Hint("           ╰────╯");
        panel.Hint("● взят ◇ открыт · закрыт × исключён");
        panel.Hint("В паре [·│·] выберите один талант.");
    }

    private Panel Description(int index)
    {
        var panel = new Panel();
        var branch = _branches[index];
        panel.Title("Две развилки · по одному из пары");
        panel.Add($"{Talents.Describe(branch.Focus).Name} или {Talents.Describe(branch.OtherFocus).Name}", Tone.Blue);
        panel.Add($"{Talents.Describe(branch.Keystone).Name} или {Talents.Describe(branch.OtherKeystone).Name}", Tone.Violet);
        panel.Hint(index < Talents.Branches.Length
            ? "Вторые узлы соединены кольцом. Enter — осмотр."
            : branch.Skill == null ? "Личная ветвь стиля боя. Начните с первого узла."
            : "Развивает приём в обоих наборах, в том числе при срабатывании реакции.");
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
            if (tree.Skill is { } skill) TalentProjection.Append(panel, Hero, skill, id);
            panel.Add(node.Effect);
            if (Caution(Hero, id) is { } caution) panel.Add(caution, Tone.Red);
            if (choices[index].Blocked == null) panel.Add("Enter — потратить 1 очко.", Tone.Teal);
            panel.Space();
            if (branch < Talents.Branches.Length) Map(panel, Hero, id);
            else
            {
                panel.Title(tree.Name + " · личная ветвь");
                string Node(Talent t) => $"{Mark(Hero, t)} {Talents.Describe(t).Name}";
                panel.Add($"{Node(tree.Root)} → {Node(tree.Junction)}");
                panel.Add($"{Node(tree.Focus)} или {Node(tree.OtherFocus)}", Tone.Blue);
                panel.Add($"{Node(tree.Keystone)} или {Node(tree.OtherKeystone)}", Tone.Violet);
                if (tree.Skill is { } ability)
                {
                    panel.Space();
                    panel.Title("Сейчас · активный набор");
                    SkillInfo.Append(panel, Hero, SkillPlan.Build(Hero, Hero.Stats(), ability));
                }
            }
            return panel;
        }
        return new Page($"{branch + 1} · {tree.Name}", choices, Details)
        {
            Adjust = "ветвь",
            Tag = $"Очки: {Hero.Points}",
            Aside = _ => Portrait(tree),
            Draw = view => DrawBranch(view, branch)
        };
    }

    private void DrawBranch(Layout view, int branch)
    {
        view.Heading();
        int first = branch < Talents.Branches.Length ? 0 : Talents.Branches.Length;
        int count = view.Wide && first == 0 ? Talents.Branches.Length : 3;
        int width = (view.Width - 4) / count;
        int x = (view.Width - width * count) / 2;
        view.Screen.Put(x - 2, 1, '←', Tone.Copper);
        for (int i = 0; i < count; i++, x += width)
        {
            int current = view.Wide ? first + i : (branch - 1 + i + _branches.Length) % _branches.Length;
            string name = _branches[current].Name;
            if (current == branch)
            {
                name = $"‹{name}›";
                view.Screen.Fill(x, 1, width, 1, Tone.Rust);
            }
            view.Screen.Text(x, 1, width, name, current == branch ? Tone.Gold : Tone.Dim, true);
        }
        view.Screen.Put(x + 1, 1, '→', Tone.Copper);
        var id = _branches[branch].Nodes[view.Choice];
        var other = Talents.Rule(id).Excludes;
        string impact = other is { } pair
            ? $"{(Hero.Has(pair) ? "Уже выбран" : Hero.Has(id) ? "Исключён" : "Исключит")}: {Talents.Describe(pair).Name}"
            : "ЭФФЕКТ И ПУТЬ";
        view.ListAndDetails(view.Bottom >= 22 ? 3 : 2, "3 или 4  ·  5 или 6", impact);
    }

    private int Learn(int branch)
    {
        while (!Menu.Exiting)
        {
            var page = Branch(branch);
            int start = 0;
            while (start < page.Options.Count && page.Options[start].Blocked != null) start++;
            int selected = Menu.Choose(() => page, start < page.Options.Count ? start : 0, (_, delta) =>
            {
                branch = (branch + delta + _branches.Length) % _branches.Length;
                page = Branch(branch);
            });
            if (selected < 0) break;
            var nodes = _branches[branch].Nodes;
            var id = nodes[selected];
            if (Talents.Rule(id).Excludes is { } excluded)
            {
                var node = Talents.Describe(id);
                var summary = new Panel { { $"Исключит: {Talents.Describe(excluded).Name}", Tone.Red } };
                if (_branches[branch].Skill is { } skill) TalentProjection.Append(summary, Hero, skill, id);
                summary.Add(node.Effect);
                if (Caution(Hero, id) is { } caution) summary.Add(caution, Tone.Red);
                if (!Menu.Confirm(node.Name, summary, "Изучить за 1 очко")) continue;
            }
            session.Play(new Decision.Learn(id));
            if (Hero.Points == 0 || !nodes.Any(t => Talents.CanReach(t, Hero.Learned))) break;
        }
        return branch;
    }

    internal static void AppendPathItem(Panel panel, EncounterRules encounters, Ascendancy path)
    {
        panel.Space();
        if (encounters == EncounterRules.Classic)
        {
            panel.Hint("Уникальные вещи специализаций выпадают только в новых походах.");
            return;
        }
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
            SchoolScreen.Open(session);
            return;
        }
        var paths = Talents.Paths(Hero.Class);
        var options = paths.Select(id => new Option(Talents.Describe(id).Name, Color: Tone.Violet)).ToArray();
        int choice = Menu.Choose(new Page("Специализация", options, i =>
        {
            var path = Talents.Describe(paths[i]);
            var panel = new Panel { { path.Name, Tone.Gold }, path.Effect, "", { "Нельзя изменить до конца похода.", Tone.Red } };
            if (paths[i] == Ascendancy.Assassin && Hero.Has(Talent.Meteor))
                panel.Add("Сначала сбросьте Метеор: он отключает критические удары.", Tone.Red);
            AppendPathItem(panel, session.Run.Encounters, paths[i]);
            return panel;
        })
        { Header = Labels.Overview(Hero) });
        if (choice < 0) return;
        var node = Talents.Describe(paths[choice]);
        if (Menu.Confirm(node.Name, $"{node.Effect} Это решение необратимо.", "Выбрать"))
            session.Play(new Decision.Specialize(paths[choice]));
    }
}
