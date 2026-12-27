namespace BossOfTheDungeons.GUI;

internal static class CampScene
{
    public static void Draw(Layout view, Campaign run, Battle entrance)
    {
        view.Heading();
        bool atlas = view.Choice == 0;
        if (atlas)
        {
            string pick = entrance.Room.Route == Route.Boss ? "" : " ←→ путь";
            view.Controls = view.Wide ? $"↑↓ выбор {pick}  Enter разведка  E в бой  [ ] текст  ?  Esc  Q"
                : $"↑↓{pick} Enter обзор E бой [ ] ? Esc";
            if (view.Page.Shortcuts.Contains(Key.C))
                view.Controls = view.Wide ? $"↑↓ выбор {pick}  Enter разведка  E в бой  C контракт  [ ]  ?  Esc"
                    : "←→ путь Enter обзор E бой C контракт";
        }
        if (!view.Wide || view.Bottom < 17)
        {
            int y = view.Header(1);
            if (atlas && view.Bottom >= 22)
                y = Map(view, run, 0, y, view.Width, spread: false);
            view.ListAndDetails(y, "ЛАГЕРЬ", atlas ? "СПУСК" : view.Page.Options[view.Choice].Label.ToUpperInvariant());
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
        c.Text(1, 4, left - 2, $"Барьер {stats.Barrier}  ·  Фляга {hero.Flasks}/{Character.MaxFlasks}", Tone.Blue, true);
        int step = view.Bottom >= 34 ? 2 : 1;
        int menu = view.Bottom - view.Page.Options.Count * step;
        if (menu >= 13)
        {
            int floor = (menu + 9) / 2;
            Sprites.Hero(hero.Class).Paint(c, left / 2 - 7, floor, Sprites.Accent(hero.Class), Tone.Gold);
            Sprites.Fire(c, left / 2 + 7, floor, view.Phase);
            if (floor + 1 < menu - 1) c.Rule(2, floor + 1, left - 4, Tone.Edge);
        }
        else if (menu >= 9)
            c.Text(0, 6, left, "·  ╱╲  ·", Tone.Ember, true);
        c.Text(1, menu - 1, left - 2, Labels.Wallet(hero), Tone.Gold, true);
        view.Choices(0, menu, left, view.Bottom - menu, step);

        int x = left + 1, w = c.Width - x;
        int start = 2;
        if (atlas) start = Map(view, run, x, start, w, view.Bottom >= 24) + 1;
        string title = atlas ? $"СПУСК   {run.Depth:00}" : view.Page.Options[view.Choice].Label.ToUpperInvariant();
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
        if (atlas && rows - used >= 3)
            FirstMoves(view, entrance, stats.Defense, x + 2, start + used + 2, w - 4, rows - used - 1);
    }

    private static void FirstMoves(Layout view, Battle entrance, Defense defense, int x, int y, int w, int h)
    {
        var c = view.Screen;
        int count = entrance.Enemies.Count;
        bool portraits = h >= 11 && w / count >= 18;
        if (!portraits && h <= count) return;
        view.Caption(x, y, w, "ПЕРВЫЙ ХОД ВРАГОВ");
        for (int i = 0; i < count; i++)
        {
            var foe = entrance.Enemies[i];
            if (!portraits)
            {
                int space = w - foe.Name.Length - 3;
                var action = Labels.MoveText(foe, entrance.Wounds, defense, space);
                c.Text(x, y + i + 1, w, $"{foe.Name} → {action}", Tone.Red);
                continue;
            }
            int left = x + i * w / count;
            int width = (i + 1) * w / count - i * w / count;
            int floor = y + (h + 5) / 2;
            Sprites.Monster(foe.Kind).Paint(c, left + width / 2, floor, Sprites.Accent(foe.Kind),
                foe.Boss ? Tone.Gold : Tone.Red);
            c.Text(left, floor + 1, width, foe.Name, Tone.Paper, true);
            c.Text(left, floor + 2, width, Labels.MoveText(foe, entrance.Wounds, defense, width), Tone.Red, true);
        }
    }

    private static int Map(Layout view, Campaign run, int x, int y, int w, bool spread)
    {
        var c = view.Screen;
        int first = run.EnteredEcho ? Dungeon.CampaignDepth + 1 : 1;
        int last = run.EnteredEcho ? Dungeon.FinalDepth : Dungeon.CampaignDepth;
        int step = spread ? 2 : 1;
        int gap = Math.Clamp((w - 24) / 4, 3, 7);
        view.Caption(x + 2, y++, w - 4, run.EnteredEcho ? "ЭХО СОБОРА" : "ДОРОГА К ЗВОНАРЮ");
        for (int row = 0; first <= last; first += Dungeon.BossInterval, row++)
        {
            int end = first + Dungeon.BossInterval - 1;
            bool here = first <= run.Depth && run.Depth <= end;
            int left = x + 3, distance = gap * (Dungeon.BossInterval - 1);
            c.Rule(left, y, distance, here ? Tone.Copper : Tone.Edge);
            for (int d = first; d <= end; d++)
            {
                int col = left + gap * (row % 2 == 0 ? d - first : end - d);
                bool done = d <= run.Cleared, next = d == run.Depth;
                char glyph = done ? '●' : next ? '◈' : d == end ? '◆' : '○';
                c.Put(col, y, glyph, next ? Tone.Gold : done ? Tone.Teal : d == end ? Tone.Red : Tone.Dim);
                if (d == end && d < last && spread) c.Put(col, y + 1, '│', Tone.Edge);
            }
            int label = left + distance + 3;
            c.Text(label, y, x + w - label - 1, (here ? "› " : "  ") + Dungeon.Region(first), here ? Tone.Gold : Tone.Dim);
            y += step;
        }
        return y;
    }

    public static void Scout(Layout view, Dungeon[] rooms)
    {
        view.Heading();
        int first = view.Header(1);
        int height = Math.Min(view.Bottom / 2, 14);
        var c = view.Screen;
        bool images = height >= 10 && c.Width / rooms.Length >= 18;
        int y = images ? first + height - 2 : first + 1;
        for (int i = 0; i < rooms.Length; i++)
        {
            int x = i * c.Width / rooms.Length;
            int width = (i + 1) * c.Width / rooms.Length - x - 1;
            var room = rooms[i];
            if (i == view.Choice) c.Fill(x, first, width, y - first + 2, Tone.Slate);
            if (images)
            {
                int n = room.Enemies.Count;
                int shown = n * 16 <= width ? n : 1;
                for (int j = 0; j < shown; j++)
                {
                    var enemy = room.Enemies[j];
                    Sprites.Monster(enemy.Kind).Paint(c, x + width * (2 * j + 1) / (shown * 2), y - 1,
                        Sprites.Accent(enemy.Kind), enemy.Boss ? Tone.Gold : Tone.Red);
                }
            }
            if (width >= 22) view.ChoiceRow(i, x, y, width, center: true);
            else
            {
                string name = room.Route switch { Route.Shelter => "Ход", Route.Treasury => "Клад", _ => "Алтарь" };
                c.Text(x, y, width, $"{(i == view.Choice ? "▸" : " ")}{i + 1} {name}", view.Page.Options[i].Color, true);
            }
            string foes = width < 22 ? $"{room.Enemies.Count} вр." : $"Врагов: {room.Enemies.Count}";
            c.Text(x, y + 1, width, foes, Tone.Dim, true);
        }
        int info = y + 3;
        int panel = Math.Min(92, c.Width);
        view.Details((c.Width - panel) / 2, info, panel, view.Bottom - info);
    }
}
