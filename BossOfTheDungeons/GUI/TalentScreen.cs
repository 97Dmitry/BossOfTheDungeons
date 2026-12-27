namespace BossOfTheDungeons.GUI;

internal sealed class TalentScreen(Session session)
{
    private Character Hero => session.Hero;
    private Menu Menu => session.Menu;

    public void Open()
    {
        int selected = 0;
        while (!Menu.Exiting)
        {
            var choices = Talents.Branches.Select(b =>
                new Option(b.Name, $"{b.Nodes.Count(Hero.Has)}/{Talents.PointsPerBranch}")).ToList();
            choices.Add(new("Сбросить таланты", $"{Hero.RefundCost} з.", Tone.Red,
                Hero.Learned.Count == 0 ? "Вы ещё не изучали таланты."
                : Hero.Gold < Hero.RefundCost ? "Не хватает золота." : null));
            selected = Menu.Choose(new Page("Кольцо талантов", choices, Description)
            {
                Header = Labels.Overview(Hero),
                Tag = $"СВОБОДНО  {Hero.Points}"
            }, selected);
            if (selected < 0) return;
            if (selected < Talents.Branches.Length) selected = Learn(selected);
            else if (Menu.Confirm("Сброс талантов",
                $"Вернуть {Hero.Learned.Count} очков за {Hero.RefundCost} золота? Специализация сохранится.", "Сбросить"))
                session.Play(new Decision.Refund());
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
                "Дозору понадобится фокус, оставшийся с прошлого хода.",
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
        if (index == Talents.Branches.Length)
        {
            panel.Title($"Возврат очков: {Hero.Learned.Count}");
            panel.Add("Всё кольцо очистится. Специализация сохранится.");
            return panel;
        }
        var branch = Talents.Branches[index];
        panel.Title("Две развилки · по одному из пары");
        panel.Add($"{Talents.Describe(branch.Focus).Name} или {Talents.Describe(branch.OtherFocus).Name}", Tone.Blue);
        panel.Add($"{Talents.Describe(branch.Keystone).Name} или {Talents.Describe(branch.OtherKeystone).Name}", Tone.Violet);
        panel.Hint("Вторые узлы соединены кольцом. Enter — осмотр.");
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
        var nodes = Talents.Branches[branch].Nodes;
        var choices = nodes.Select(t => new Option(Talents.Describe(t).Name,
            Talents.Rule(t).Excludes is { } other ? $"или {nodes.IndexOf(other) + 1}" : "", Hero.Has(t) ? Tone.Teal : Tone.Blue,
            Blocked: Reason(t), Marker: Mark(Hero, t))).ToArray();
        Panel Details(int index)
        {
            var id = nodes[index];
            var node = Talents.Describe(id);
            var panel = new Panel { { node.Name, Tone.Gold }, node.Effect };
            if (Caution(Hero, id) is { } caution) panel.Add(caution, Tone.Red);
            if (choices[index].Blocked == null) panel.Add("Enter — потратить 1 очко.", Tone.Teal);
            panel.Space();
            Map(panel, Hero, id);
            return panel;
        }
        return new Page("Кольцо талантов", choices, Details)
        {
            Adjust = "ветвь",
            Tag = $"СВОБОДНО  {Hero.Points}",
            Draw = view => DrawBranch(view, branch)
        };
    }

    private void DrawBranch(Layout view, int branch)
    {
        view.Heading();
        var branches = Talents.Branches;
        int count = view.Wide ? branches.Length : 3;
        int width = (view.Width - 4) / count;
        int x = (view.Width - width * count) / 2;
        view.Screen.Put(x - 2, 1, '←', Tone.Copper);
        for (int i = 0; i < count; i++, x += width)
        {
            int current = view.Wide ? i : (branch - 1 + i + branches.Length) % branches.Length;
            string name = branches[current].Name;
            if (current == branch)
            {
                name = $"‹{name}›";
                view.Screen.Fill(x, 1, width, 1, Tone.Rust);
            }
            view.Screen.Text(x, 1, width, name, current == branch ? Tone.Gold : Tone.Dim, true);
        }
        view.Screen.Put(x + 1, 1, '→', Tone.Copper);
        var id = branches[branch].Nodes[view.Choice];
        var other = Talents.Rule(id).Excludes;
        string impact = other is { } pair
            ? $"{(Hero.Has(pair) ? "Уже выбран" : Hero.Has(id) ? "Исключён" : "Исключит")}: {Talents.Describe(pair).Name}"
            : "ЭФФЕКТ И ПУТЬ";
        view.ListAndDetails(view.Bottom >= 22 ? 3 : 2, "3 или 4  ·  5 или 6", impact);
    }

    private int Learn(int branch)
    {
        var branches = Talents.Branches;
        while (!Menu.Exiting)
        {
            var page = Branch(branch);
            int start = 0;
            while (start < page.Options.Count && page.Options[start].Blocked != null) start++;
            int selected = Menu.Choose(() => page, start < page.Options.Count ? start : 0, (_, delta) =>
            {
                branch = (branch + delta + branches.Length) % branches.Length;
                page = Branch(branch);
            });
            if (selected < 0) break;
            var nodes = branches[branch].Nodes;
            var id = nodes[selected];
            if (Talents.Rule(id).Excludes is { } excluded)
            {
                var node = Talents.Describe(id);
                string text = $"{node.Effect} До сброса талантов «{Talents.Describe(excluded).Name}» будет недоступен.";
                if (!Menu.Confirm(node.Name, text, "Изучить")) continue;
            }
            session.Play(new Decision.Learn(id));
            if (Hero.Points == 0 || !nodes.Any(t => Talents.CanReach(t, Hero.Learned))) break;
        }
        return branch;
    }

    public void Specialize()
    {
        var current = Talents.Describe(Hero.Path);
        if (Hero.Path != Ascendancy.None)
        {
            Menu.Show(current.Name, new Panel { current.Effect, "Специализация выбрана до конца похода." });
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
            return panel;
        })
        { Header = Labels.Overview(Hero) });
        if (choice < 0) return;
        var node = Talents.Describe(paths[choice]);
        if (Menu.Confirm(node.Name, $"{node.Effect} Это решение необратимо.", "Выбрать"))
            session.Play(new Decision.Specialize(paths[choice]));
    }
}
