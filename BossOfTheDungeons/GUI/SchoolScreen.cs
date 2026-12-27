namespace BossOfTheDungeons.GUI;

internal static class SchoolScreen
{
    public static string? Available(Campaign run) => run.Hero switch
    {
        { Path: Ascendancy.None } when run.Cleared >= Dungeon.BossInterval => "специализация",
        { School: Discipline.None } when run.Cleared >= Schools.SchoolFloor => "школа",
        { Mastery: Discipline.None } when run.Cleared >= Schools.MasteryFloor => "мастерство",
        _ => null
    };

    public static void Append(Panel panel, Character hero, bool details)
    {
        Add("Школа", hero.School, Schools.SchoolFloor);
        Add("Мастерство", hero.Mastery, Schools.MasteryFloor);

        void Add(string title, Discipline choice, int floor)
        {
            if (choice == Discipline.None) panel.Hint($"{title}: после этажа {floor}");
            else
            {
                var node = Schools.Describe(choice);
                panel.Add($"{title}: {node.Name}", Tone.Teal);
                if (details) panel.Add(node.Effect);
            }
        }
    }

    public static void Open(Session session)
    {
        var hero = session.Hero;
        var choices = Schools.For(hero.Path);
        int selected = hero.School != Discipline.None && hero.Mastery == Discipline.None
            && session.Run.Cleared >= Schools.MasteryFloor ? 2 : 0;
        while (!session.Menu.Exiting)
        {
            var options = choices.Select(choice =>
            {
                bool current = Schools.Current(hero, choice) == choice;
                int price = Schools.Price(hero, choice);
                int floor = Schools.Mastery(hero.Path, choice) ? Schools.MasteryFloor : Schools.SchoolFloor;
                string cost = session.Run.Cleared < floor ? $"эт. {floor}" : current ? "ваше" : price == 0 ? "дар" : $"{price} з.";
                return new Option(Schools.Describe(choice).Name, cost, current ? Tone.Teal : Tone.Paper,
                    Schools.Blocked(hero, choice, session.Run.Cleared), current ? "✓" : null);
            }).ToArray();
            var page = new Page($"{Talents.Describe(hero.Path).Name} · Золото {hero.Gold}", options,
                i => Details(hero, choices[i], choices[i ^ 1]))
            {
                Header = new Panel { { "Школа: 1 или 2 · Мастерство: 3 или 4", Tone.Violet } },
                Tag = "ДВЕ СТУПЕНИ"
            };
            selected = session.Menu.Choose(page, selected);
            if (selected < 0) return;
            var pick = choices[selected];
            var node = Schools.Describe(pick);
            var confirm = new Panel { { node.Name, Tone.Teal } };
            var current = Schools.Current(hero, pick);
            if (current != Discipline.None)
            {
                confirm.Add($"Утрата: {Schools.Describe(current).Name}", Tone.Red);
                confirm.Title($"Цена: {Schools.Price(hero, pick)} золота");
            }
            else confirm.Title("Первый выбор бесплатный");
            confirm.Add(node.Effect);
            if (session.Menu.Confirm("Обучение", confirm, "Изучить"))
                session.Play(new Decision.Train(pick));
        }
    }

    private static Panel Details(Character hero, Discipline choice, Discipline alternative)
    {
        var node = Schools.Describe(choice);
        var panel = new Panel { { node.Name, Tone.Gold }, node.Effect };
        bool respec = Schools.Price(hero, choice) > 0;
        panel.Add($"{(respec ? "Заменит" : "Другой выбор")}: {Schools.Describe(alternative).Name}",
            respec ? Tone.Red : Tone.Violet);
        if (respec) panel.Hint(Schools.Describe(alternative).Effect);
        panel.Hint($"Действует в обоих наборах. Смена одной ступени стоит {Schools.RetrainPrice} золота.");
        return panel;
    }
}
