namespace BossOfTheDungeons.Presentation.Camp;

internal static class CampScene
{
    public static void Draw(Layout view, Campaign run, Battle entrance, StoryPage[] story)
    {
        bool scouting = view.Choice == 0;
        bool split = view.Wide && view.Bottom >= 17;
        bool gate = entrance.Room.Route == Route.Boss;
        string guardian = Labels.Guardian(run.DisplayDepth);
        view.Heading(split ? guardian : null);
        string? offer = !view.Page.Shortcuts.Contains(Key.X) ? null
            : run.DisplayDepth == CampTrade.Floor ? "X обмен" : "X тайник";
        if (scouting)
        {
            string pick = gate ? "" : " ←→ зал";
            string enter = gate ? "разведка" : "сравнить";
            bool contract = view.Page.Shortcuts.Contains(Key.C);
            bool sets = view.Page.Shortcuts.Contains(Key.F);
            string extra = (sets ? "F наборы " : "") + (contract ? "C контракт  " : "") + (offer != null ? offer + "  " : "");
            string names = story.Length == 0 ? "" : "N имена  ";
            string controls = $"M план  ↑↓ выбор {pick}  Enter {enter}  E в бой  {names}{extra}[ ] текст  ?  Esc  Q";
            view.Controls = controls.Length <= view.Width - 2 ? controls
                : contract || offer != null ? $"M план{pick} E бой {extra.TrimEnd()}"
                : sets && story.Length > 0 ? $"M план{pick} E бой F наборы N имена"
                : story.Length > 0 ? $"M план{pick} Enter E бой N имена [ ]"
                : sets ? $"M план{pick} Enter E бой F наборы"
                : $"M план{pick} Enter обзор E бой [ ] Esc";
        }
        else view.Controls = offer != null ? $"M план  {offer}  Enter  [ ]  Esc" : "M план  ↑↓ выбор  Enter  [ ] текст  Esc";
        string title = !scouting ? view.Page.Options[view.Choice].Label.ToUpperInvariant()
            : gate ? "ОБЯЗАТЕЛЬНЫЙ БОЙ"
            : run.SecretUnlocked && run.DisplayDepth == Dungeon.SecretDepth ? "ВЫБЕРИТЕ ОДИН ИЗ ЧЕТЫРЁХ ЗАЛОВ"
            : "ВЫБЕРИТЕ ОДИН ИЗ ТРЁХ ЗАЛОВ";
        if (!split)
        {
            var actor = run.Hero;
            var state = actor.Stats();
            string stock = $"Золото {actor.Gold} · Осколки {actor.Shards} · {Flask(actor)}";
            view.Screen.Fill(0, 1, view.Width, 1, Tone.Slate);
            view.Screen.Text(1, 1, view.Width - 2, stock, Tone.Gold, true);
            string health = $"ЖЗ {actor.Health}/{state.Life} · Б {state.Barrier} · Таланты +{actor.Points}";
            string identity = Labels.Identity(actor);
            view.Screen.Text(1, 2, view.Width - 2, identity.Length + health.Length + 5 <= view.Width
                ? $"{identity}   {health}" : health, Tone.Teal, true);
            int y = 3;
            if (run.Rules.HasGoal)
                view.Screen.Text(1, y++, view.Width - 2, $"Цель · {run.Rules.Goal}", Tone.Ember, true);
            if (scouting && view.Bottom >= 22)
                y = Map(view, run, story, 0, y, view.Width, spread: false);
            view.ListAndDetails(y, view.Wide ? guardian : "МЕНЮ", title);
            if (!view.Wide)
                view.Screen.Text(view.Width - guardian.Length - 3, y, guardian.Length + 1, " " + guardian, Tone.Copper);
            return;
        }

        var c = view.Screen;
        int left = Math.Clamp(c.Width * 39 / 100, 32, 50);
        var hero = run.Hero;
        var stats = hero.Stats();
        c.Fill(0, 1, left, view.Bottom - 1, Tone.Slate);
        c.Text(1, 2, left - 2, Labels.Identity(hero), Tone.Gold, true);
        string hp = $"{hero.Health}/{stats.Life}";
        int bar = left - hp.Length - 6;
        c.Meter(2, 3, bar, hero.Health, stats.Life, hero.Health * 3 <= stats.Life ? Tone.Red : Tone.Teal);
        c.Text(3 + bar, 3, hp.Length, hp, Tone.Teal);
        c.Text(1, 4, left - 2, $"Барьер {stats.Barrier}  ·  {Flask(hero)}", Tone.Blue, true);
        c.Fill(0, 5, left, 1, Tone.Raised);
        c.Text(1, 5, left - 2, Labels.Wallet(hero), Tone.Gold, true);
        int step = view.Bottom >= 34 ? 2 : 1;
        int menu = view.Bottom - view.Page.Options.Count * step;
        if (menu >= 13)
        {
            int floor = (menu + 11) / 2;
            BattlePoses.Portrait(c, hero.Class, left / 2 - 7, floor, view.Phase);
            Sprites.Fire(c, left / 2 + 7, floor, view.Phase);
            if (floor + 1 < menu - 1) c.Rule(2, floor + 1, left - 4, Tone.Edge);
        }
        else if (menu >= 9)
            c.Text(0, 6, left, "·  ╱╲  ·", Tone.Ember, true);
        view.Choices(0, menu, left, view.Bottom - menu, step);

        int x = left + 1, w = c.Width - x;
        int start = 2;
        if (run.Rules.HasGoal)
            c.Text(x + 2, 1, w - 4, $"Цель · {run.Rules.Goal}", Tone.Ember);
        if (scouting) start = Map(view, run, story, x, start, w, view.Bottom >= 24) + 1;
        view.Caption(x + 2, start, w - 4, title);
        int rows = view.Bottom - start - 1;
        if (rows >= 11)
        {
            string level = hero.Level == Character.LevelCap ? "Высший уровень" :
                $"До уровня {hero.Level + 1}: {hero.NextLevel - hero.Experience} опыта";
            c.Text(x + 2, view.Bottom - 1, w - 4, level, Tone.Dim);
            if (hero.Level < Character.LevelCap)
                c.Meter(x + 3 + level.Length, view.Bottom - 1, w - level.Length - 5,
                    hero.Experience, hero.NextLevel, Tone.Violet);
            rows -= 2;
        }
        int used = view.Details(x, start + 1, w, rows);
        if (scouting && rows - used >= 3)
            FirstMoves(view, entrance, x + 2, start + used + 2, w - 4, rows - used - 1);
    }

    private static string Flask(Character hero) =>
        hero.Rules.NoFlask ? "Без фляги" : $"Фляга {hero.Flasks}/{Character.MaxFlasks}";

    private static void FirstMoves(Layout view, Battle entrance, int x, int y, int w, int h)
    {
        var c = view.Screen;
        int count = entrance.Enemies.Count;
        bool portraits = h >= 11 && w / count >= 18;
        if (!portraits && h <= count) return;
        view.Caption(x, y, w, "ИНИЦИАТИВА ВРАГОВ");
        for (int i = 0; i < count; i++)
        {
            var foe = entrance.Enemies[i];
            if (!portraits)
            {
                var action = Labels.Readiness(foe);
                c.Text(x, y + i + 1, w, $"{foe.Name} → {action}", Tone.Red);
                continue;
            }
            int left = x + i * w / count;
            int width = (i + 1) * w / count - i * w / count;
            int floor = y + (h + 5) / 2;
            Sprites.Monster(foe.Kind).Paint(c, left + width / 2, floor, Sprites.Accent(foe.Kind),
                foe.Boss ? Tone.Gold : Tone.Red);
            c.Text(left, floor + 1, width, foe.Name, Tone.Paper, true);
            c.Text(left, floor + 2, width, Labels.Readiness(foe), Tone.Red, true);
        }
    }

    private static int Map(Layout view, Campaign run, StoryPage[] story, int x, int y, int w, bool spread)
    {
        var c = view.Screen;
        int first = run.EnteredEcho ? Dungeon.CampaignDepth + 1 : 1;
        int last = run.EnteredEcho ? Dungeon.FinalDepth : Dungeon.CampaignDepth;
        int step = spread ? 2 : 1;
        // Keep gates in one column, with their mark visible even when cleared or selected.
        int gap = Math.Clamp((w - 25) / (Dungeon.BossInterval - 1), 5, 12);
        bool names = story.Length != 0 && !run.EnteredEcho;
        view.Caption(x + 1, y++, w - 2, names ? "✓ пройдено ◈ впереди ◆ хранитель N имя"
            : "✓ пройдено   ◈ впереди   ◆ хранитель");
        for (; first <= last; first += Dungeon.BossInterval)
        {
            int end = first + Dungeon.BossInterval - 1;
            bool here = first <= run.DisplayDepth && run.DisplayDepth <= end;
            int left = x + 2;
            for (int d = first; d <= end; d++)
            {
                int col = left + gap * (d - first);
                bool done = d <= run.Cleared, next = d == run.DisplayDepth;
                string floor = $"{(done ? '✓' : next ? '◈' : ' ')}{d}";
                c.Text(col, y, gap, floor, next ? Tone.Gold : done ? Tone.Teal : here ? Tone.Paper : Tone.Dim);
                if (d == end) c.Put(col + floor.Length, y, '◆', done ? Tone.Teal : Tone.Red);
                else c.Rule(col + floor.Length + 1, y, gap - floor.Length - 1, here ? Tone.Copper : Tone.Edge);
                if (names && d == first && story.FirstOrDefault(page => page.Floor == d) is { } entry)
                {
                    if (entry.Options.Length > 0) c.Text(col + floor.Length, y, 2, "N!", Tone.Gold);
                    else c.Put(col + floor.Length, y, 'N', Tone.Teal);
                }
            }
            int label = left + gap * (Dungeon.BossInterval - 1) + 5;
            c.Text(label, y, x + w - label - 1, Dungeon.Region(first), here ? Tone.Gold : Tone.Dim);
            y += step;
        }
        return y;
    }

    public static void Scout(Layout view, Dungeon[] rooms)
    {
        view.Heading();
        int first = view.Header(1);
        string pick = rooms.Length > 1 ? "←→ зал  " : "";
        string contract = view.Page.Shortcuts.Contains(Key.C) ? "C контракт  " : "";
        view.Controls = view.Wide
            ? $"{pick}Enter начать бой  {contract}[ ] текст  ? помощь  Esc назад"
            : $"{pick}Enter бой  {contract}[ ] Esc";
        // Four complete reward cards need at least 24 characters each.
        bool cards = view.Wide && (rooms.Length == 1 || view.Width / rooms.Length >= 25);
        bool compare = cards && rooms.Length > 1;
        var room = rooms[view.Choice];
        var details = new Panel();
        details.Title(Dungeon.Describe(room.Route, room.Depth).Name);
        if (!compare) details.AddRange(Labels.Prize(room));
        details.AddRange(view.Description());
        if (!cards)
        {
            view.Choices(0, first, view.Width, rooms.Length);
            int start = first + rooms.Length + 1;
            view.Details(0, start, view.Width, view.Bottom - start, details);
            return;
        }

        var c = view.Screen;
        // Keep four rows for the selected hall, including warnings about a broken contract.
        int cardRows = compare ? 5 : 2;
        int space = Math.Min(9, view.Bottom - first - cardRows - 1 - 4);
        bool images = space >= 7;
        int y = images ? first + space : first;
        for (int i = 0; i < rooms.Length; i++)
        {
            int x = i * c.Width / rooms.Length;
            int width = (i + 1) * c.Width / rooms.Length - x - 1;
            var candidate = rooms[i];
            if (i == view.Choice) c.Fill(x, first, width, y - first + 2, Tone.Slate);
            if (images)
            {
                int n = candidate.Enemies.Count;
                int shown = n * 16 <= width ? n : 1;
                for (int j = 0; j < shown; j++)
                {
                    var enemy = candidate.Enemies[j];
                    Sprites.Monster(enemy.Kind).Paint(c, x + width * (2 * j + 1) / (shown * 2), y - 1,
                        Sprites.Accent(enemy.Kind), enemy.Boss ? Tone.Gold : Tone.Red);
                }
            }
            var option = view.Page.Options[i];
            bool selected = i == view.Choice;
            if (selected) c.Fill(x, y, width, 1, Tone.Rust);
            c.Text(x, y, width, $"{(selected ? '▸' : ' ')}{i + 1} {option.Label}", selected ? Tone.Gold : option.Color, true);
            c.Text(x, y + 1, width, $"Врагов: {candidate.Enemies.Count} · {option.Value}", Tone.Dim, true);
            if (compare)
            {
                int row = y + 2;
                foreach (var line in Labels.Prize(candidate, column: true))
                    c.Text(x, row++, width, line.Text, line.Color, true);
            }
        }
        int info = y + cardRows + 1;
        int panel = Math.Min(92, c.Width);
        view.Details((c.Width - panel) / 2, info, panel, view.Bottom - info, details);
    }
}
