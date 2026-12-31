namespace BossOfTheDungeons.Presentation.Battles;

internal static partial class BattleImpact
{
    private static void Strike(Canvas c, Stroke style, int from, int to, int y, int frame, int amount, int scale)
    {
        int d = Math.Sign(to - from);
        int x = from + (to - from) * Math.Min(4, frame) / 4;
        bool contact = frame is >= 3 and <= 6;
        switch (style)
        {
            case Stroke.Bow or Stroke.Volley when frame <= 4:
                int count = style == Stroke.Volley ? 1 : 0;
                for (int i = -count; i <= count; i++)
                {
                    int rise = frame == 2 ? 1 : 0;
                    c.Text(x - 4 - d * i * i, y + i * 2 - rise, 9, d > 0 ? "››─────▶" : "◀─────‹‹", Tone.Gold);
                }
                break;
            case Stroke.Fire when frame <= 4:
                int h = y - (frame == 2 ? 2 : 1);
                c.Text(d > 0 ? x - 6 : x, h, 7, d > 0 ? "·─░▒▓▓█" : "█▓▓▒░─·", Tone.Ember);
                c.Text(x - 1, h - 1, 3, "▄▄▄", Tone.Ember);
                c.Text(x - 1, h + 1, 3, "▀▀▀", Tone.Ember);
                c.Put(x, h, '✦', Tone.Paper, Tone.Ember);
                break;
            case Stroke.Breath when frame <= 5:
                int start = from - 5 * scale;
                for (int i = start; i >= x; i--)
                {
                    int spread = Math.Min(2, (start - i) / 6);
                    c.Put(i, y, '━', Tone.Paper, Tone.Gold);
                    for (int j = 1; j <= spread; j++)
                    {
                        char flame = "▓▒░"[(i + frame + j) % 3];
                        c.Put(i, y + j, flame, Tone.Ember, Tone.Rust);
                        c.Put(i, y - j, flame, Tone.Gold, Tone.Wine);
                    }
                }
                break;
            case Stroke.Storm when frame <= 5:
                for (int i = 0; i <= 5; i++)
                {
                    int at = to + (i * 3 + frame) % 5 - 2;
                    c.Text(at - 1, y - 3 + i, 3, i % 2 == 0 ? "╲ϟ╱" : "╱ϟ╲", i % 2 == 0 ? Tone.Blue : Tone.Paper);
                }
                break;
            case Stroke.Poison or Stroke.Drain when frame <= 5:
                var hue = style == Stroke.Drain ? Tone.Red : Tone.Green;
                for (int i = 0; i < 9; i++)
                {
                    int pos = from + (to - from) * i / 8;
                    int wave = (i + frame * (style == Stroke.Drain ? 1 : -1) + 10) % 5 - 2;
                    c.Put(pos, y + wave, '·', hue);
                    c.Put(pos, y - wave, i % 3 == 0 ? '●' : '○', hue);
                }
                break;
            case Stroke.Web or Stroke.Hex or Stroke.Bells or Stroke.Frost when frame <= 5:
                var ink = style switch { Stroke.Web => Tone.Green, Stroke.Bells => Tone.Gold, Stroke.Hex => Tone.Violet, _ => Tone.Blue };
                int edge = Math.Abs(frame - 4) + 2;
                for (int side = -1; side <= 1; side += 2)
                {
                    c.Put(to + side * edge, y, side < 0 ? '╞' : '╡', ink);
                    for (int i = 1; i <= 3; i++)
                    {
                        int col = to + side * (edge + 1 - i);
                        c.Put(col, y - i, side < 0 ? '╱' : '╲', ink);
                        c.Put(col, y + i, side < 0 ? '╲' : '╱', ink);
                    }
                }
                string sigil = style switch { Stroke.Web => "╳╬╳", Stroke.Bells => "╭◆╮", Stroke.Hex => "◈✦◈", _ => "╲┼╱" };
                c.Text(to - 1, y, 3, sigil, Tone.Paper);
                break;
            case Stroke.Claws when contact:
                int cut = Math.Min(5, 2 * (frame - 2));
                for (int i = 0; i < cut; i++)
                    for (int claw = -1; claw <= 1; claw++)
                        c.Put(to + claw * 3 + 2 - i, y - 2 + i, '╱', i == cut - 1 ? Tone.Paper : Tone.Red, Tone.Wine);
                break;
            case Stroke.Fangs when contact:
                int jaw = Math.Abs(frame - 4) + 1;
                c.Text(to - 3, y - jaw, 7, "╲▾─▾─▾╱", Tone.Paper);
                c.Text(to - 3, y + jaw, 7, "╱▴─▴─▴╲", Tone.Red);
                break;
            case Stroke.Hook when frame <= 5:
                int hook = frame == 5 ? from + (to - from) / 2 : x;
                c.Rule(Math.Min(from, hook), y, Math.Abs(from - hook), Tone.Copper, '◦');
                c.Text(hook - 1, y - 1, 3, "╭─╮", Tone.Paper);
                c.Text(hook - 1, y, 3, d > 0 ? "━╯ " : " ╰━", Tone.Paper);
                break;
            case Stroke.Slash or Stroke.Cross when contact:
                for (int i = -2; i <= Math.Min(2, 2 * (frame - 3)); i++)
                {
                    c.Put(to - d * i, y + i, d > 0 ? '╱' : '╲', Tone.Paper, Tone.Copper);
                    if (style == Stroke.Cross && frame >= 4)
                        c.Put(to + d * i, y + i, d > 0 ? '╲' : '╱', Tone.Gold, Tone.Rust);
                }
                break;
            case Stroke.Maul when contact:
                c.Text(to - 3, y - 2, 7, "╲  ┃  ╱", Tone.Gold);
                c.Text(to - 3, y - 1, 7, " ╲ ┃ ╱ ", Tone.Paper);
                c.Text(to - 3, y, 7, "━━━╋━━━", Tone.Gold);
                break;
            case Stroke.Thrust when contact:
                c.Text(to - 4, y, 9, d > 0 ? "━━━╋════▶" : "◀════╋━━━", Tone.Paper);
                break;
        }

        if (frame < 4) return;
        int radius = style == Stroke.Claws ? Math.Min(6, frame + 1) : frame - 2;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            c.Put(to + sign * radius, y + radius / 2, '✦', Tone.Ember);
            c.Put(to - sign * radius * 2, y - radius / 2, '·', Tone.Gold);
        }
        string value = $"−{amount}";
        int startX = to - value.Length / 2;
        int top = style == Stroke.Claws ? y - 3 : y - Math.Min(3, frame - 3);
        c.Fill(startX - 1, top, value.Length + 2, 1, Tone.Coal);
        c.Text(startX, top, value.Length, value, d > 0 ? Tone.Gold : Tone.Red);
    }

    private static void Ward(Canvas c, int center, int mid, int scale, int frame, bool drink)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            int x = center + side * (6 * scale + frame % 2);
            if (drink)
            {
                c.Put(x, mid + 3 - (frame - 1), '+', Tone.Green);
                c.Put(x - side * 3, mid + 1 - frame / 2, '·', Tone.Teal);
                continue;
            }
            c.Put(x, mid - 1, side < 0 ? '╭' : '╮', Tone.Blue);
            c.Put(x, mid, '┃', Tone.Teal);
            c.Put(x, mid + 1, side < 0 ? '╰' : '╯', Tone.Blue);
            for (int i = 1; i < 4; i++)
                c.Put(x - side * i, mid - 1 - (i + 1) / 2, side < 0 ? '╱' : '╲', Tone.Teal);
        }
        if (!drink) c.Put(center, mid, '◆', Tone.Paper, Tone.Patina);
    }

    private static void Illuminate(Canvas c, Stroke style, int from, int to, int mid, int frame, int scale)
    {
        var glow = style switch
        {
            Stroke.Fire or Stroke.Breath => (Tone.Wine, Tone.Rust),
            Stroke.Storm or Stroke.Frost => (Tone.Cobalt, Tone.Grotto),
            Stroke.Hex or Stroke.Drain => (Tone.Indigo, Tone.Raised),
            Stroke.Bells => (Tone.Rust, Tone.Raised),
            Stroke.Poison or Stroke.Web => (Tone.Patina, Tone.Grotto),
            _ => (Tone.Night, Tone.Night)
        };
        if (glow.Item1 == Tone.Night || frame == 7) return;
        int x = style is Stroke.Breath or Stroke.Fire ? from + (to - from) * Math.Min(4, frame) / 4 : to;
        int radius = (8 - Math.Abs(4 - frame)) * scale;
        for (int j = -3 * scale; j <= 3 * scale; j++)
        {
            int width = radius * radius - j * j * 4;
            if (width <= 0) continue;
            int edge = (int)Math.Sqrt(width);
            c.Light(x, mid + j, edge, glow.Item2);
            if (Math.Abs(j) <= scale) c.Light(x, mid + j, edge / 2, glow.Item1);
        }
    }

    private static void Entrance(Canvas c, EnemyKind kind, int center, int width, int floor, int scale, int frame)
    {
        if (frame >= 7) return;
        int edge = Math.Min(14 * scale, width / 2 - 1);
        int gap = edge * (frame - 1) / 5;
        int top = floor - 7 * scale + 1;
        var accent = Sprites.Accent(kind);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            int door = center + gap * sign;
            for (int j = top; j <= floor; j++)
            {
                int start = sign < 0 ? center - edge : door;
                c.Fill(start, j, edge - gap, 1, Tone.Slate);
                c.Rule(start, j, edge - gap, Tone.Edge, j % 3 == 0 ? '━' : '┊');
                c.Put(door, j, '║', accent);
            }
            c.Put(door, top + (floor - top) / 2, '◆', Tone.Gold);
        }
        if (frame < 5)
        {
            string name = Bestiary.Get(kind).Name;
            string banner = name.Length + 4 <= edge * 2 ? $"◆ {name} ◆" : name;
            c.Fill(center - edge, floor - 1, edge * 2, 1, Tone.Coal);
            c.Text(center - edge, floor - 1, edge * 2, banner, Tone.Gold, true);
        }
    }
}
