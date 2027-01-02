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
        var nodes = PathTalents.For(path);
        for (int i = 0; i < nodes.Length; i += 2)
        {
            var first = PathTalents.Describe(nodes[i]);
            var next = PathTalents.Describe(nodes[i + 1]);
            panel.Add($"{first.Name} → {next.Name}", Tone.Violet);
            panel.Add($"{first.Name}: {first.Effect}");
            panel.Add($"{next.Name}: {next.Effect}");
        }
    }

    public static void Open(Session session)
    {
        var hero = session.Hero;
        var choices = PathTalents.For(hero.Path);
        int selected = 0;
        while (!session.Menu.Exiting)
        {
            var options = choices.Select((id, i) =>
            {
                string? blocked = PathTalents.Blocked(hero, id);
                bool learned = hero.Has(id);
                return new Option(PathTalents.Describe(id).Name, i % 2 == 0 ? "" : $"от {i}",
                    learned ? Tone.Teal : Tone.Paper, blocked, learned ? "●" : blocked == null ? "◇" : "·");
            }).ToArray();
            var page = new Page(Talents.Describe(hero.Path).Name, options, i => Details(hero, choices[i]))
            {
                Tag = $"Очки: {hero.PathPoints}",
                Shortcuts = [Key.R],
                Draw = view =>
                {
                    view.Heading();
                    view.Controls = "1–6  R сброс  [ ] текст  Esc назад";
                    view.ListAndDetails(1, "1→2  ·  3→4  ·  5→6", "ТАЛАНТ ПОДКЛАССА");
                }
            };
            var (index, key) = session.Menu.Select(() => page, selected);
            if (index < 0) return;
            selected = index;
            if (key == Key.R)
            {
                Refund(session);
                continue;
            }
            var pick = choices[index];
            if (session.Menu.Confirm(PathTalents.Describe(pick).Name, Details(hero, pick), "Изучить за 1 очко"))
                session.Play(new Decision.Train(pick));
        }
    }

    private static Panel Details(Character hero, Discipline id)
    {
        var node = PathTalents.Describe(id);
        var panel = new Panel { { node.Name, Tone.Gold }, node.Effect };
        if (TalentPreview.Caution(hero, id) is { } warning) panel.Add(warning, Tone.Red);
        if (hero.PreviewLearning(id) is { } candidate)
        {
            GearInfo.CompareBuild(panel, hero, candidate, hero.Stats(), candidate.Stats(), [.. hero.Inventory.Equipped.Values]);
            panel.Add("Цена: 1 очко подкласса.", Tone.Teal);
        }
        panel.Hint("Талант действует в обоих наборах. За прохождение этажей 4, 8, 12 и 16 вы получите по очку подкласса.");
        panel.Hint($"R — вернуть очки подкласса за {PathTalents.RefundPrice} золота.");
        return panel;
    }

    private static void Refund(Session session)
    {
        const int price = PathTalents.RefundPrice;
        const string title = "Сброс талантов подкласса";
        var hero = session.Hero;
        if (hero.Disciplines.Count == 0 || hero.Gold < price)
        {
            session.Menu.Show(title, new Panel { hero.Disciplines.Count == 0
                ? "Вы ещё не изучили таланты подкласса." : $"Нужно {price} золота. У вас {hero.Gold}." });
            return;
        }
        var confirm = new Panel
        {
            $"Вернуть {hero.Disciplines.Count} очк. за {price} золота?",
            "Сбросятся только эти таланты."
        };
        foreach (var id in PathTalents.For(hero.Path).Where(hero.Has))
            confirm.Add($"Утрата: {PathTalents.Describe(id).Name}", Tone.Red);
        if (session.Menu.Confirm(title, confirm, "Сбросить")) session.Play(new Decision.RefundPath());
    }
}
