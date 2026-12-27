namespace BossOfTheDungeons.GUI;

internal static class Chronicle
{
    private static readonly (string Name, Func<Character, Panel> Show)[] Sections =
    [
        ("Герой", CharacterSheet.Profile),
        ("Умения", CharacterSheet.Skills),
        ("Таланты", CharacterSheet.Learned),
        ("Вещи", CharacterSheet.Equipment)
    ];

    // Keep the selected section when moving up and down between encounters.
    private static int Browse(Menu menu, Page page, int selected, Func<int, Character> hero)
    {
        int section = 0;
        int count = Sections.Length + 1;
        Page Build()
        {
            string label = section == 0 ? "← →  Сборка перед боем"
                : $"← {section + 1}/{count}  ·  Перед боем: {Sections[section - 1].Name} →";
            return page with
            {
                Header = new Panel { { label, Tone.Teal } },
                Adjust = "сборка",
                Details = section == 0 ? page.Details : i => Sections[section - 1].Show(hero(i))
            };
        }
        return menu.Choose(Build, selected, (_, delta) => section = (section + delta + count) % count);
    }

    public static void OpenCurrent(Campaign run, Menu menu) =>
        ShowTurns(new BattleReview(run, run.Depth), menu);

    public static void Open(Campaign run, Menu menu)
    {
        var battles = run.History.OfType<Decision.Enter>().ToArray();
        if (battles.Length == 0) return;
        var options = battles.Select((battle, index) =>
        {
            string name = Dungeon.Describe(battle.Route, index + 1).Name;
            bool won = index < run.Cleared;
            return new Option($"{index + 1:00}  {name}", won ? "✓" : "×", won ? Tone.Teal : Tone.Red);
        }).ToArray();
        int selected = options.Length - 1;
        var reviews = new BattleReview?[options.Length];
        BattleReview Review(int i) => reviews[i] ??= new BattleReview(run, i + 1);
        Panel Details(int i)
        {
            var review = Review(i);
            var room = review.Opening.Room;
            var panel = new Panel();
            panel.Title(Dungeon.Region(room.Depth) + $"  ·  глубина {room.Depth}");
            panel.Add(Labels.Identity(review.Hero));
            panel.Hint(string.Join(" · ", review.Hero.Skills.Select(id => Skill.Get(id).Name)));
            panel.Space();
            foreach (var enemy in room.Enemies) panel.Add($"{enemy.Name}  ·  {enemy.Health} жизни");
            if (review.Turns.Count > 0)
            {
                var after = review.Turns[^1].Result.Next;
                panel.Space();
                panel.Add($"Ходов: {after.Round}  ·  Жизнь {review.Opening.Life} → {after.Life}",
                    after.Won ? Tone.Green : Tone.Red);
            }
            panel.Space();
            panel.Hint("Enter — разобрать ходы. Вы сможете сравнить другие действия, сохранив исход похода.");
            return panel;
        }
        var page = new Page("Разбор боёв", options, Details)
        {
            Tag = $"ЗЕРНО  {run.Seed}",
            Aside = i => Illustrations.Target(Review(i).Opening.Enemies[0])
        };
        while (!menu.Exiting)
        {
            selected = Browse(menu, page, selected, i => Review(i).Hero);
            if (selected < 0) return;
            ShowTurns(Review(selected), menu);
        }
    }

    private static void ShowTurns(BattleReview review, Menu menu)
    {
        var turns = review.Turns;
        if (turns.Count == 0) return;
        var options = turns.Select(t =>
        {
            int change = t.Result.Next.Life - t.Before.Life;
            return new Option($"{t.Before.Round:00}  {Labels.ActionName(t.Command)}", $"{change:+0;-0;·}",
                change < 0 ? Tone.Red : change > 0 ? Tone.Green : Tone.Paper);
        }).ToArray();
        Panel Details(int i)
        {
            var turn = turns[i];
            var before = turn.Before;
            var after = turn.Result.Next;
            var panel = new Panel();
            string target = turn.Command.Kind == ActionKind.Attack
                ? $" → {before.Enemies[turn.Command.Target].Name}" : "";
            panel.Title(Labels.ActionName(turn.Command) + target);
            panel.Add($"Жизнь {before.Life} → {after.Life}  ·  Барьер {before.Barrier} → {after.Barrier}");
            panel.Add($"Фокус {before.Focus} → {after.Focus}  ·  Фляги {before.Flasks} → {after.Flasks}");
            panel.Hint("Enter — сравнить с другими действиями.");
            panel.Space();
            BattleLog.Append(panel, turn.Result);
            return panel;
        }
        var page = new Page($"Разбор боя  ·  глубина {review.Opening.Room.Depth}", options, Details)
        {
            Tag = "БЕЗ ИЗМЕНЕНИЙ",
            Aside = _ => Illustrations.Hero(review.Hero.Class)
        };
        int selected = turns.Count - 1;
        while (!menu.Exiting)
        {
            selected = Browse(menu, page, selected, _ => review.Hero);
            if (selected < 0) return;
            Compare(review, turns[selected], menu);
        }
    }

    private static void Compare(BattleReview review, PlayedTurn turn, Menu menu)
    {
        var view = new BattleView(review.Hero, turn.Before, review.Seed, turn.Command.Target, review: true);
        int selected = Array.IndexOf(view.Commands, turn.Command);
        while (!menu.Exiting)
        {
            selected = menu.Choose(view.Build, selected, view.Adjust);
            if (selected < 0) return;
            if (selected == view.Commands.Length)
            {
                view.Inspect(menu);
                continue;
            }
            var command = view.Commands[selected];
            var alternative = view.Combat.Preview(command)!;
            var actual = turn.Result.Next;
            var other = alternative.Next;
            var panel = new Panel
            {
                { $"Было: {Labels.ActionName(turn.Command)}", Tone.Dim },
                $"Жизнь {actual.Life}  ·  Барьер {actual.Barrier}  ·  Фокус {actual.Focus}",
                "",
                { $"Вариант: {Labels.ActionName(command)}", Tone.Gold },
                $"Жизнь {other.Life}  ·  Барьер {other.Barrier}  ·  Фокус {other.Focus}"
            };
            for (int i = 0; i < other.Enemies.Count; i++)
                if (turn.Before.Enemies[i].Alive)
                    panel.Add($"{other.Enemies[i].Name}: {actual.Enemies[i].Health} → {other.Enemies[i].Health}");
            panel.Space();
            BattleLog.Append(panel, alternative);
            menu.Show("Сравнение  ·  один ход", panel);
        }
    }
}
