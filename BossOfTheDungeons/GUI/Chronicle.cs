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
    private static (int Index, Key Key) Browse(Menu menu, Page page, int selected, Func<int, Character> hero)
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
        return menu.Select(Build, selected, (_, delta) => section = (section + delta + count) % count);
    }

    public static void OpenCurrent(Campaign run, Menu menu) =>
        ShowTurns(new BattleReview(run, run.Depth), menu);

    public static void ReadOnly(Campaign run, Menu menu)
    {
        if (run.State is CampaignState.Fighting or CampaignState.Camp or CampaignState.Crossroads) Open(run, menu);
        else End(run, menu, readOnly: true);
    }

    public static EndAction End(Campaign run, Menu menu, bool readOnly = false)
    {
        var last = run.State == CampaignState.Fallen ? new BattleReview(run, run.Depth) : null;
        while (!menu.Exiting)
        {
            var action = TitleScreen.End(menu, run, last?.Defeat, readOnly);
            if (action == EndAction.Defeat) DefeatScreen.Open(last!, menu);
            else if (action == EndAction.Review) Open(run, menu, last);
            else return action;
        }
        return EndAction.Close;
    }

    public static void Open(Campaign run, Menu menu, BattleReview? last = null)
    {
        var battles = run.History.OfType<Decision.Enter>().ToArray();
        if (battles.Length == 0)
        {
            menu.Show("Разбор боёв", new Panel { "В этом походе ещё нет боёв." });
            return;
        }
        var options = new List<Option>();
        void Add(string name, bool lost)
        {
            int number = options.Count + 1;
            bool active = run.Battle?.Room.Depth == number && !lost;
            options.Add(new Option($"{number:00}  {name}", active ? "в бою" : lost ? "×" : "✓",
                active ? Tone.Gold : lost ? Tone.Red : Tone.Teal));
        }
        foreach (var battle in battles)
            Add(Dungeon.Describe(battle.Route, options.Count + 1).Name,
                run.State == CampaignState.Fallen && options.Count == run.Cleared);
        if (run.Atlas is { } city)
            foreach (var visit in city.Visits)
                Add($"{visit.Name} {visit.Position}", city.Losses.Contains(options.Count + 1));
        int selected = options.Count - 1;
        var reviews = new BattleReview?[options.Count];
        reviews[^1] = last;
        BattleReview Review(int i) => reviews[i] ??= new BattleReview(run, i + 1);
        Panel Details(int i)
        {
            var review = Review(i);
            var room = review.Opening.Room;
            var panel = new Panel();
            panel.Title(room.Visit is { } visit
                ? $"{Labels.Encounter(room)} · Круг {visit.Rank} · {(visit.Peril ? "Пролом" : "Дозор")}"
                : $"{Labels.Floor(room.Depth)} · {Dungeon.Region(room.Depth)}");
            if (room.Visit is { } crossing)
            {
                if (review.Defeat != null) panel.Add("Поражение · добыча вылазки утрачена", Tone.Red);
                panel.Hint($"Тревога {crossing.Alarm}/{Atlas.MaxAlarm} · Оберег: {Keepsakes.Describe(review.Hero.Keepsake).Name}");
            }
            var lastState = review.Turns.Count == 0 ? review.Opening : review.Turns[^1].Result.Next;
            if (lastState.Contract is { } contract)
                panel.Add($"{ContractScreen.Status(contract)} · {contract.Reward.Name}", contract.Broken ? Tone.Red : Tone.Violet);
            panel.Add(Labels.Identity(review.Hero));
            panel.Hint(string.Join(" · ", review.Hero.Skills.Select(id => Skill.Get(id).Name)));
            panel.Space();
            foreach (var enemy in room.Enemies) panel.Add($"{enemy.Name}  ·  {enemy.Health} жизни");
            if (review.Turns.Count > 0)
            {
                int played = review.Turns.Count(t => t.Command.Kind != ActionKind.Flask);
                panel.Space();
                panel.Add($"Ходов: {played}  ·  Жизнь {review.Opening.Life} → {lastState.Life}",
                    lastState.Won ? Tone.Green : lastState.Over ? Tone.Red : Tone.Gold);
            }
            panel.Space();
            panel.Hint(review.Turns.Count == 0 ? "В этом бою ещё нет действий."
                : "Enter — разобрать ходы. Вы сможете сравнить другие действия, сохранив исход похода.");
            return panel;
        }
        var page = new Page("Разбор боёв", options, Details)
        {
            Tag = Labels.Seed(run.Seed, compact: true),
            Aside = i => Illustrations.Target(Review(i).Opening.Enemies[0])
        };
        while (!menu.Exiting)
        {
            selected = Browse(menu, page, selected, i => Review(i).Hero).Index;
            if (selected < 0) return;
            ShowTurns(Review(selected), menu);
        }
    }

    internal static void ShowTurns(BattleReview review, Menu menu)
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
            string target = turn.Command.TargetsEnemy()
                ? $" → {before.Enemies[turn.Command.Target].Name}" : "";
            panel.Title(Labels.ActionName(turn.Command) + target);
            panel.Add($"Жизнь {before.Life} → {after.Life}  ·  Барьер {before.Barrier} → {after.Barrier}");
            panel.Add($"Мана {before.Mana} → {after.Mana}  ·  Фляги {before.Flasks} → {after.Flasks}");
            panel.Add($"{Rhythm.For(review.Hero.Class).Resource} {before.Charge} → {after.Charge}  ·  Усиление {after.BuffTurns} х.", Tone.Gold);
            ContractScreen.AppendStatus(panel, after);
            panel.Hint("Enter — сравнить с другими действиями.");
            panel.Space();
            BattleLog.Append(panel, turn.Result);
            return panel;
        }
        bool failedTrip = review.Opening.Room.Visit != null && review.Defeat is { Escapes.IsEmpty: false };
        var page = new Page($"Разбор боя · {Labels.Encounter(review.Opening.Room)}", options, Details)
        {
            Tag = "БЕЗ ИЗМЕНЕНИЙ",
            Shortcuts = failedTrip ? [Key.C] : [],
            Footer = failedTrip ? "C причина  Enter сравнить  Esc назад" : null,
            Aside = _ => Illustrations.Hero(review.Hero.Class)
        };
        int selected = turns.Count - 1;
        while (!menu.Exiting)
        {
            var result = Browse(menu, page, selected, _ => review.Hero);
            selected = result.Index;
            if (selected < 0) return;
            if (result.Key == Key.C)
            {
                DefeatScreen.Open(review, menu);
                continue;
            }
            Compare(review, turns[selected], menu);
        }
    }

    internal static void Compare(BattleReview review, PlayedTurn turn, Menu menu, RoundChoice? suggestion = null,
        PlayedTurn? opening = null)
    {
        var start = suggestion?.Move ?? turn;
        // Selecting either log entry of a flask + attack compares the same completed round.
        var actual = turn.Command.Kind == ActionKind.Flask
            ? review.Turns.Last(t => t.Before.Round == turn.Before.Round) : turn;
        CompareFrom(review, actual, menu, start.Before, start.Command, suggestion?.Flask, opening);
    }

    private static void CompareFrom(BattleReview review, PlayedTurn turn, Menu menu, Battle before,
        Command initial, Forecast? flask, PlayedTurn? opening)
    {
        var view = new BattleView(review.Hero, before, review.Seed, initial.Target, review: true,
            interrupt: initial.Kind == ActionKind.Interrupt, empower: initial.Kind == ActionKind.Empower);
        var playedOpening = opening == null ? null : review.Turns.Last(t => t.Before.Round == opening.Before.Round);
        int selected = view.IndexOfAction(initial);
        while (!menu.Exiting)
        {
            selected = view.Choose(menu, selected);
            if (selected < 0) return;
            if (selected == view.Commands.Length)
            {
                view.Inspect(menu);
                continue;
            }
            var command = view.Commands[selected];
            var alternative = view.Combat.Preview(command)!;
            if (command.Kind == ActionKind.Flask)
            {
                // Drinking doesn't end the round. Compare only after the enemies get a response.
                CompareFrom(review, turn, menu, alternative.Next, Command.Attack(SkillId.Basic, view.Target), alternative, opening);
                continue;
            }
            var actual = turn.Result.Next;
            var other = alternative.Next;
            var panel = new Panel();
            Sequence(panel, "Было", Tone.Dim, playedOpening, turn.Before, turn.Command);
            if (turn.Command.Kind == ActionKind.Flask)
                panel.Hint("Здесь прервана запись. Враги ещё не ответили.");
            panel.Add($"Жизнь {actual.Life}  ·  Барьер {actual.Barrier}  ·  Мана {actual.Mana}");
            ContractScreen.AppendStatus(panel, actual);
            panel.Space();
            Sequence(panel, "Вариант", Tone.Gold, opening, before, command);
            panel.Add($"Жизнь {other.Life}  ·  Барьер {other.Barrier}  ·  Мана {other.Mana}");
            ContractScreen.AppendStatus(panel, other);
            panel.Space();
            panel.Hint("Жизнь врагов: было → вариант");
            for (int i = 0; i < other.Enemies.Count; i++)
                if (turn.Before.Enemies[i].Alive || before.Enemies[i].Alive)
                    panel.Add($"{other.Enemies[i].Name}: {actual.Enemies[i].Health} → {other.Enemies[i].Health}");
            panel.Space();
            if (opening != null) panel.Title($"События хода {before.Round} · вариант");
            if (flask != null) BattleLog.Append(panel, flask);
            BattleLog.Append(panel, alternative);
            // Carry this alternative into one more recorded round. A free flask alone
            // is not a completed round, and neither branch can continue past combat.
            var followUp = opening == null && !other.Over && !actual.Over
                ? review.Turns.LastOrDefault(t => t.Before.Round == before.Round + 1 && t.Command.Kind != ActionKind.Flask)
                : null;
            string title = opening == null ? "Сравнение  ·  один ход" :
                $"Сравнение  ·  ходы {opening.Before.Round}–{before.Round}";
            if (followUp == null)
                menu.Show(title, panel);
            else if (menu.Choose(new Page(title, [new("Назад"), new($"Проверить ход {other.Round}", Color: Tone.Teal)],
                         _ => panel)) == 1)
                CompareFrom(review, followUp, menu, other, followUp.Command, null, new(before, command, alternative));
        }
    }

    private static void Sequence(Panel panel, string title, Tone color, PlayedTurn? opening, Battle before, Command command)
    {
        static string Move(Battle state, Command action) =>
            (state.Drank ? "Фляга → " : "") + Labels.ActionName(action) +
            (action.TargetsEnemy() ? $" → {state.Enemies[action.Target].Name}" : "");

        if (opening == null)
        {
            panel.Add($"{title}: {Move(before, command)}", color);
            return;
        }
        panel.Add(title, color);
        panel.Add($"{opening.Before.Round}: {Move(opening.Before, opening.Command)}", color);
        panel.Add($"{before.Round}: {Move(before, command)}", color);
    }
}
