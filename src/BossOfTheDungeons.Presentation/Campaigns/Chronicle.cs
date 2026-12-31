namespace BossOfTheDungeons.Presentation.Campaigns;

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
    private static int Browse(Menu menu, Page page, int selected, Func<int, Character> hero, Campaign? run)
    {
        int section = 0;
        int count = Sections.Length + 1;
        var stories = run?.Story ?? [];
        Page Build()
        {
            string label = section == 0 ? "← →  Сборка перед боем"
                : $"← {section + 1}/{count}  ·  Перед боем: {Sections[section - 1].Name} →";
            return page with
            {
                Header = [.. page.Header, new Line(label, Tone.Teal)],
                Adjust = "сборка",
                Shortcuts = run == null ? [] : stories.Length > 0 ? [Key.R, Key.N] : [Key.R],
                Footer = run == null ? page.Footer : stories.Length > 0 ? "R книга  N имена  ←→ сборка  [ ]  Esc"
                    : "R Энциклопедия · ←→ Сборка · Esc Назад",
                Details = section == 0 ? page.Details : i => Sections[section - 1].Show(hero(i))
            };
        }
        while (!menu.Exiting)
        {
            var result = menu.Select(Build, selected, (_, delta) => section = (section + delta + count) % count);
            if (result.Key is not (Key.R or Key.N)) return result.Index;
            selected = result.Index;
            if (result.Key == Key.N) NameScreen.Read(menu, stories);
            else menu.OpenEncyclopedia(run!);
        }
        return -1;
    }

    public static void OpenCurrent(Campaign run, Menu menu) =>
        ShowTurns(new BattleReview(run, run.Encounters[^1]), menu, run);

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
            if (action == EndAction.Defeat) DefeatScreen.Open(last!, menu, run);
            else if (action == EndAction.Names) NameScreen.Read(menu, run.Story);
            else if (action == EndAction.Review) Open(run, menu, last);
            else return action;
        }
        return EndAction.Close;
    }

    public static void Open(Campaign run, Menu menu, BattleReview? last = null)
    {
        var battles = run.Encounters;
        if (battles.Count == 0)
        {
            var empty = new Page("Разбор боёв", [new("Назад"), new("Энциклопедия")],
                _ => new Panel { "В этом походе ещё нет боёв." })
            {
                Shortcuts = run.Story.Length == 0 ? [Key.R] : [Key.R, Key.N],
                Footer = run.Story.Length == 0 ? null : "N имена  R книга  Esc назад"
            };
            while (!menu.Exiting)
            {
                var (index, key) = menu.Select(() => empty, 0);
                if (key == Key.N) NameScreen.Read(menu, run.Story);
                else if (index == 1 || key == Key.R) menu.OpenEncyclopedia(run);
                else break;
            }
            return;
        }
        var options = new List<Option>();
        // A prayer can return the player to the same floor or crossing. Each
        // attempt keeps its own row and points to its original decision.
        foreach (var entry in battles)
        {
            var room = entry.Room;
            string name = room.Visit is not { } visit ? Dungeon.Describe(room.Route, room.Depth).Name :
                visit.Trial ? $"Испытание {visit.Position}" : $"{visit.Name} {visit.Position}";
            bool lastEntry = options.Count == battles.Count - 1;
            bool active = lastEntry && run.Battle != null;
            bool lost = lastEntry && run.State == CampaignState.Fallen || run.Atlas?.Losses.Contains(room.Depth) == true;
            options.Add(new Option($"{room.Depth:00}  {name}",
                entry.Returned ? "Возврат" : active ? "в бою" : lost ? "×" : "✓",
                entry.Returned ? Tone.Violet : active ? Tone.Gold : lost ? Tone.Red : Tone.Teal));
        }
        int selected = options.Count - 1;
        var reviews = new BattleReview?[options.Count];
        reviews[^1] = last;
        BattleReview Review(int i) => reviews[i] ??= new BattleReview(run, battles[i]);
        Panel Details(int i)
        {
            var review = Review(i);
            var room = review.Opening.Room;
            var panel = new Panel();
            panel.Title(room.Visit is { } visit
                ? $"{Labels.Encounter(room)} · Круг {visit.Rank} · {(visit.Peril ? "Пролом" : "Дозор")}"
                : $"{Labels.Floor(room.Depth)} · {Dungeon.Region(room.Depth)}");
            var lastState = review.Turns.Count == 0 ? review.Opening : review.Turns[^1].Result.Next;
            if (review.Returned)
            {
                panel.Add("Возврат · потрачена одна молитва", Tone.Violet);
                panel.Hint("Вы вернулись к выбору боя. Остальные запасы восстановлены.");
            }
            else PrayerScreen.Status(panel, lastState.Prayer, lastState.PrayerTriggered, lastState.Over);
            if (room.Visit is { } crossing)
            {
                if (!review.Returned && lastState.Life == 0) panel.Add("Поражение · добыча вылазки утрачена", Tone.Red);
                if (crossing.Trial && !crossing.TrialOrder.IsEmpty)
                    panel.Add("Побеждены: " + string.Join(" → ", crossing.TrialOrder.Select(id => Bestiary.Get(Atlas.Ruler(id)).Name)));
                if (!crossing.Trial && crossing.District != District.Heart)
                    panel.Add(Labels.AtlasRoute(crossing.Route), Tone.Copper);
                panel.Hint($"Тревога {crossing.Alarm}/{Atlas.MaxAlarm} · Оберег: {Keepsakes.Describe(review.Hero.Keepsake).Name}");
            }
            if (!review.Returned && lastState.Contract is { } contract)
                panel.Add($"{ContractScreen.Status(contract)} · {contract.Reward.Name}", contract.Broken ? Tone.Red : Tone.Violet);
            panel.Add(Labels.Identity(review.Hero));
            panel.Hint(string.Join(" · ", review.Hero.Skills.Select(id => Skill.Get(id).Name)));
            panel.Space();
            foreach (var enemy in room.Enemies) panel.Add($"{enemy.Name}  ·  {enemy.Health} жизни");
            BattleLog.Opening(panel, review.Opening);
            if (review.Turns.Count > 0)
            {
                int played = review.Turns.Count(t => t.Command.Kind != ActionKind.Flask);
                panel.Space();
                panel.Add($"Ходов: {played}  ·  Жизнь {review.Opening.Life} → {lastState.Life}",
                    lastState.Won ? Tone.Green : lastState.Over ? Tone.Red : Tone.Gold);
            }
            panel.Space();
            panel.Hint(review.Turns.Count == 0 ? "В этом бою ещё нет действий."
                : "Нажмите Enter, чтобы разобрать ходы и сравнить варианты. Исход похода не изменится.");
            return panel;
        }
        var page = new Page("Разбор боёв", options, Details)
        {
            Tag = Labels.Seed(run.Seed, compact: true),
            Aside = i => Illustrations.Target(Review(i).Opening.Enemies[0], Review(i).Opening.Time)
        };
        while (!menu.Exiting)
        {
            selected = Browse(menu, page, selected, i => Review(i).Hero, run);
            if (selected < 0) return;
            ShowTurns(Review(selected), menu, run);
        }
    }

    internal static void ShowTurns(BattleReview review, Menu menu, Campaign? run = null, string? recordingTitle = null)
    {
        var turns = review.Turns;
        var room = review.Opening.Room;
        if (turns.Count == 0)
        {
            if (recordingTitle != null)
            {
                var battle = review.Opening;
                var panel = new Panel();
                panel.Title(review.Returned ? "Возврат · потрачена одна молитва" :
                    battle.Over ? "Герой пал до первого хода." : "Герой ещё не сделал ход.");
                panel.Add($"Жизнь {battle.Life} · Барьер {battle.Barrier} · Мана {battle.Mana}");
                foreach (var enemy in battle.Enemies) panel.Add($"{enemy.Name} · {enemy.Health} жизни");
                BattleLog.Opening(panel, battle);
                var entry = new Page(recordingTitle, [new("Закрыть запись")], _ => panel)
                {
                    Header = new Panel { Labels.BattleLocation(room) },
                    Tag = "ТОЛЬКО ЧТЕНИЕ"
                };
                Browse(menu, entry, 0, _ => review.Hero, null);
            }
            else if (review.Opening.OpeningEvents.Count != 0)
            {
                var opening = new Panel();
                BattleLog.Opening(opening, review.Opening);
                menu.Show(Labels.Encounter(review.Opening.Room), opening);
            }
            return;
        }
        var options = turns.Select(t =>
        {
            int change = t.Result.Next.Life - t.Before.Life;
            string time = TacticalInfo.Time(t.Before.Time);
            return new Option($"{time}  {Labels.ActionName(t.Command)}", $"{change:+0;-0;·}",
                change < 0 ? Tone.Red : change > 0 ? Tone.Green : Tone.Paper,
                Marker: t.Result.Events.Any(e => e.Kind == EventKind.Prayer) ? "◆" : null);
        }).ToArray();
        Panel Details(int i)
        {
            var turn = turns[i];
            var before = turn.Before;
            var after = turn.Result.Next;
            var panel = new Panel();
            string target = turn.Command.TargetsEnemy()
                ? $" → {before.Enemies[turn.Command.Target].Name}" : "";
            if (i == 0) BattleLog.Opening(panel, review.Opening);
            panel.Title(Labels.ActionName(turn.Command) + target);
            panel.Add($"Время {TacticalInfo.Time(before.Time)} → {TacticalInfo.Time(after.Time)} т.", Tone.Teal);
            panel.Add($"Жизнь {before.Life} → {after.Life}  ·  Барьер {before.Barrier} → {after.Barrier}");
            if (recordingTitle != null)
                foreach (var enemy in after.Enemies) panel.Add($"{enemy.Name} · {enemy.Health} жизни");
            panel.Add($"Мана {before.Mana} → {after.Mana}  ·  Фляги {before.Flasks} → {after.Flasks}");
            panel.Add($"{Rhythm.For(review.Hero.Class).Resource} {before.Charge} → {after.Charge}  ·  Усиление {after.BuffTurns} х.", Tone.Gold);
            if (review.Returned && i == turns.Count - 1)
                panel.Add("Возврат · потеряна только молитва", Tone.Violet);
            else
            {
                ContractScreen.AppendStatus(panel, after);
                PrayerScreen.Status(panel, after.Prayer, after.PrayerTriggered, after.Over);
            }
            panel.Hint(recordingTitle == null ? "Enter — сравнить своё действие с другим." : "Enter — сравнить действия.");
            panel.Space();
            var own = new Combat(review.Hero, before, review.Seed).Preview(turn.Command)!;
            panel.Title(recordingTitle == null ? "Ваше действие" : "Действие героя");
            BattleLog.Append(panel, own);
            if (turn.Result.Events.Count > own.Events.Count)
            {
                panel.Title("Затем в бою");
                BattleLog.Append(panel, after, turn.Result.Events.Skip(own.Events.Count));
            }
            return panel;
        }
        var page = new Page(recordingTitle ?? $"Разбор боя · {Labels.Encounter(room)}", options, Details)
        {
            Tag = "БЕЗ ИЗМЕНЕНИЙ",
            Header = recordingTitle == null ? [] : new Panel { Labels.BattleLocation(room) },
            Footer = recordingTitle == null ? null : "↑↓ ход Enter сравнить ←→ сборка [ ] Esc",
            Aside = _ => Illustrations.Hero(review.Hero.Class)
        };
        int selected = recordingTitle == null ? turns.Count - 1 : 0;
        while (!menu.Exiting)
        {
            selected = Browse(menu, page, selected, _ => review.Hero, run);
            if (selected < 0) return;
            Compare(review, turns[selected], menu);
        }
    }

    internal static void Compare(BattleReview review, PlayedTurn turn, Menu menu)
    {
        var before = turn.Before;
        var initial = turn.Command;
        var view = new BattleView(review.Hero, before, review.Seed, initial.Target, review: true,
            interrupt: initial.Kind == ActionKind.Interrupt, empower: initial.Kind == ActionKind.Empower);
        // Both branches stop at the hero's action, even though the journal also has enemy actions.
        var actual = view.Combat.Preview(initial)!.Next;
        string Describe(Command action) =>
            (before.Drank ? "Фляга → " : "") + Labels.ActionName(action) +
            (action.TargetsEnemy() ? $" → {before.Enemies[action.Target].Name}" : "");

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
            var other = alternative.Next;
            var panel = new Panel { { $"Было: {Describe(initial)}", Tone.Dim } };
            panel.Hint("Только свои действия, без ответа врагов.");
            panel.Add($"Жизнь {actual.Life}  ·  Барьер {actual.Barrier}  ·  Мана {actual.Mana}");
            ContractScreen.AppendStatus(panel, actual);
            panel.Space();
            panel.Add($"Вариант: {Describe(command)}", Tone.Gold);
            panel.Add($"Жизнь {other.Life}  ·  Барьер {other.Barrier}  ·  Мана {other.Mana}");
            ContractScreen.AppendStatus(panel, other);
            panel.Space();
            panel.Hint("Жизнь врагов: было → вариант");
            for (int i = 0; i < other.Enemies.Count; i++)
                if (before.Enemies[i].Alive)
                    panel.Add($"{other.Enemies[i].Name}: {actual.Enemies[i].Health} → {other.Enemies[i].Health}");
            panel.Space();
            BattleLog.Append(panel, alternative);
            menu.Show("Сравнение  ·  один ход", panel);
        }
    }
}
