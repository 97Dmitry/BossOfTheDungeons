namespace BossOfTheDungeons.GUI;

// Skyline shared by the title and the character prompts. Render back-to-front in half cells.
internal static class Sanctuary
{
    public static void Draw(Layout view, int top, int height)
    {
        if (height < 4) return;
        var c = view.Screen;
        int width = view.Width, center = width / 2;
        int ground = height * 2 - 1;
        int radius = Math.Clamp(height / 2, 3, 8);
        int span = Math.Clamp(width / 12, 6, 10);
        int moon = center + span + radius;
        int[] ridge = [2, 4, 2, 6, 3, 5, 2, 1, 4, 3, 5, 2, 7, 4, 1, 3, 6];

        Tone? Pixel(int x, int y)
        {
            int d = Math.Abs(x - center);
            int altitude = ground - y;
            int dx = x - moon, dy = y - radius - 1;
            Tone? sky = dx * dx + dy * dy <= radius * radius
                ? dy > 1 ? Tone.Wine : Tone.Ember : null;
            int peak = x / 6;
            int heightAtX = (ridge[peak % ridge.Length] * (6 - x % 6) +
                ridge[(peak + 1) % ridge.Length] * (x % 6)) * height / 60;
            if (altitude <= heightAtX) sky = Tone.Mist;
            if (altitude == 0 || d > span * 2 && altitude == 2) return Tone.Steel;
            if (d > span * 2 + 2) return sky;

            int tower = (d + span / 2) / span;
            int distance = Math.Abs(d - tower * span);
            int roof = 1 + tower * height / 3 + tower;
            int half = tower == 0 ? span / 2 : span / 2 - 1;
            if (distance <= half && y >= roof + distance * 2)
            {
                if (y == roof + distance * 2 && y <= roof + half * 2) return Tone.Steel;
                if (tower == 0 && altitude < 6 - distance && distance < 2)
                    return altitude <= 2 ? Tone.Gold : Tone.Ember;
                if (y == roof + half * 2 + 1) return Tone.Copper;
                if (distance == half) return Tone.Mist;
                if (y >= roof + half * 2 + 3 && distance == 1 && altitude > 1 && altitude % 5 < 3)
                    return (x + altitude + view.Phase) % 7 == 0 ? Tone.Gold : Tone.Copper;
                return Tone.Coal;
            }
            if (altitude < 5 && d < span * 2)
                return altitude == 4 ? Tone.Steel : altitude == 2 && d % 3 == 0 ? Tone.Ember : Tone.Coal;
            return sky;
        }

        for (int x = 0; x < width; x++)
        {
            int star = (x * 97 + x * x * 11) % (height * 7);
            if (star < height - 1)
                c.Put(x, top + star, (view.Phase + x) % 9 == 0 ? '✦' : '·', Tone.Dim);
            for (int row = 0; row < height; row++)
                Sprite.Pair(c, x, top + row, Pixel(x, row * 2), Pixel(x, row * 2 + 1));
        }
        c.Put(center, top, '╷', Tone.Copper);
    }

    public static void Title(Layout view)
    {
        var c = view.Screen;
        int width = view.Width;
        int count = view.Page.Options.Count;
        int step = view.Bottom >= 29 ? 2 : 1;
        int menu = count * step;
        int height = Math.Min(17, view.Bottom - menu - 9);
        int start = Math.Max(1, (view.Bottom - height - menu - 8) / 2);
        int wordmark = start + Math.Max(0, height);
        c.Text(0, 0, width, view.Page.Title, Tone.Dim, true);
        Draw(view, start, height);
        if (height < 4 && wordmark > 1)
            c.Text(0, wordmark - 1, width, "◇    ◇    ◆    ◇    ◇", Tone.Copper, true);
        string name = width >= 59 ? "Н  Е  М  О  Й      С  О  Б  О  Р" : "Н Е М О Й   С О Б О Р";
        int wing = (width - name.Length) / 2 - 3;
        c.Rule(2, wordmark, wing - 2, Tone.Rust);
        c.Rule(width - wing, wordmark, wing - 2, Tone.Rust);
        c.Put(wing, wordmark, '◆', Tone.Copper);
        c.Put(width - wing - 1, wordmark, '◆', Tone.Copper);
        c.Text(0, wordmark, width, name, Tone.Gold, true);
        int y = wordmark + (view.Bottom >= 19 ? 2 : 1);
        int w = Math.Min(width - 4, 37);
        view.Choices((width - w) / 2, y, w, menu, step);
        int info = y + menu + (step == 1 && view.Bottom >= 20 ? 1 : 0);
        int lineWidth = Math.Min(width, 84);
        view.Details((width - lineWidth) / 2, info, lineWidth, view.Bottom - info - 1,
            view.Description().Select(l => l with { Center = true }));
        c.Text(0, view.Bottom - 1, width, view.Page.Tag, Tone.Copper, true);
    }

    public static void Classes(Layout view, HeroStats[] profiles)
    {
        view.Heading();
        int panel = Math.Min(21, view.Bottom - 10);
        int size = panel >= 20 && view.Width >= 90 ? 2 : 1;
        int offset = (view.Bottom - panel - 9) / 2;
        var c = view.Screen;
        int floor = offset + panel - 2;
        int maxLife = profiles.Max(hero => hero.Life);
        int maxFocus = profiles.Max(hero => hero.Focus);
        for (int i = 0; i < profiles.Length; i++)
        {
            var kind = (CharacterClassEnum)i;
            int x = i * view.Width / profiles.Length;
            int w = (i + 1) * view.Width / profiles.Length - x - 1;
            bool active = i == view.Choice;
            if (active) c.Fill(x, offset + 1, w, panel, Tone.Slate);
            var sprite = Sprites.Hero(kind);
            if (panel >= 6 + 7 * size && w >= 21)
            {
                var stats = profiles[i];
                int bar = Math.Min(16, w - 15);
                int start = x + (w - bar - 10) / 2;
                c.Text(start, offset + 2, 9, $"Жизнь {stats.Life,3}", Tone.Teal);
                c.Text(start, offset + 3, 9, $"Фокус {stats.Focus,3}", Tone.Blue);
                c.Meter(start + 10, offset + 2, bar, stats.Life, maxLife, Tone.Teal);
                c.Meter(start + 10, offset + 3, bar, stats.Focus, maxFocus, Tone.Blue);
            }
            if (panel >= 9 && w >= sprite.Width)
                sprite.Paint(c, x + w / 2, floor, Sprites.Accent(kind), Tone.Gold, size);
            else c.Text(x, floor, w, i switch { 0 => "╱╳╲", 1 => "╲◆╱", _ => "✦" }, Tone.Copper, true);
            c.Rule(x, floor + 1, w, active ? Tone.Copper : Tone.Edge);
            view.ChoiceRow(i, x, floor + 2, w, center: true);
        }
        int y = floor + 4;
        int width = Math.Min(86, view.Width);
        view.Details((view.Width - width) / 2, y, width, view.Bottom - y,
            view.Description().Select(l => l with { Center = true }));
    }

    public static void Prompt(Layout view)
    {
        bool editing = view.Page.Header.Count > 0;
        int width = Math.Min(view.Width - 2, 64);
        int height = Math.Min(view.Bottom - 2, editing ? 11 : 12);
        int x = (view.Width - width) / 2;
        int y = (view.Bottom - height) / 2;
        var c = view.Screen;
        c.Fill(x, y, width, height, Tone.Slate);
        c.Rule(x, y, width, Tone.Rust);
        c.Text(x, y + 1, width, $"◇  {view.Page.Title}  ◇", Tone.Gold, true);
        if (editing)
        {
            c.Fill(x + 3, y + 3, width - 6, 1, Tone.Raised);
            c.Text(x + 4, y + 3, width - 8, view.Page.Header[0].Text, Tone.Teal);
        }
        int info = editing ? 5 : 3;
        view.Details(x + 1, y + info, width - 2, height - info - (editing ? 1 : 4),
            view.Description().Select(l => l with { Center = true }));
        if (!editing) view.Choices(x + 2, y + height - 4, width - 4, 2);
        c.Rule(x, y + height - 1, width, Tone.Rust);
    }
}
