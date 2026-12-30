namespace BossOfTheDungeons.Presentation.Battles;

// Only the space between the status lines and the fighters' feet belongs to the backdrop.
// Keep the focal point in the gap between the teams, even as the number of enemies changes.
internal static class BattleBackdrop
{
    public static void Draw(Canvas c, Dungeon room, int top, int floor, int center, int phase)
    {
        switch ((room.Depth - 1) / Dungeon.BossInterval)
        {
            case 0:
                Gates(c, top, floor, center, phase);
                break;
            case 1:
                Bridges(c, top, floor, center, phase);
                break;
            case 2:
                Mines(c, top, floor, phase);
                break;
            default:
                Cathedral(c, top, floor, center, phase);
                break;
        }
    }

    private static void Gates(Canvas c, int top, int floor, int center, int phase)
    {
        int height = floor - top + 1;
        int radius = height / 2 + 5;
        int bay = 2 * radius + 1;
        for (int x = 0; x < c.Width; x++)
        {
            int dx = (Math.Abs(x - center) + radius) % bay - radius;
            int edge = Math.Abs(dx);
            int rise = edge * edge * (height / 2) / (radius * radius);
            c.Fill(x, top, 1, height, Tone.Slate);
            if (edge >= radius - 1)
            {
                c.Put(x, top + rise, '▀', Tone.Mist);
                c.Put(x, floor, '▄', Tone.Mist);
                continue;
            }

            c.Fill(x, top + rise, 1, height - rise, Tone.Grotto);
            c.Put(x, top + rise, '▀', Tone.Patina);
            if (dx % 3 != 0) continue;
            int tip = top + Math.Max(1, height / 4) + rise / 2;
            for (int y = top + rise; y < tip; y++) c.Put(x, y, '║', Tone.Coal);
            c.Put(x, tip, '▼', Tone.Rust);
        }
        // Chains and hanging lamps on both sides of the raised portcullis.
        for (int x = center % bay - radius; x < c.Width; x += bay)
        {
            int lamp = top + height / 2;
            for (int y = top; y < lamp; y++) c.Put(x, y, (y & 1) == 0 ? '○' : '│', Tone.Edge);
            c.Put(x, lamp, '╥', Tone.Copper);
            c.Put(x, lamp + 1, '♦', (x + phase) % 2 == 0 ? Tone.Ember : Tone.Gold, Tone.Rust);
            c.Put(x, lamp + 2, '╹', Tone.Copper);
        }
    }

    private static void Bridges(Canvas c, int top, int floor, int center, int phase)
    {
        int height = floor - top + 1;
        int span = c.Width / 4;
        for (int x = 0; x < c.Width; x++)
        {
            int dx = Math.Abs(x - center) % span;
            int sag = dx * (span - dx) * (height - 3) * 2 / (span * span);
            int deck = top + height / 3 + sag;
            c.Put(x, deck, '▀', Tone.Patina);
            c.Put(x, deck - 2, '─', Tone.Mist);
            if (dx % 4 == 0) c.Put(x, deck - 1, '│', Tone.Mist);
            if (dx == 0)
                c.Fill(x - 1, top, 3, height, Tone.Slate);
        }

        for (int side = 0; side < 2; side++)
        {
            int X(int offset) => side == 0 ? offset : c.Width - 1 - offset;
            for (int d = 0; d < height; d++)
            {
                c.Put(X(d), top + d, side == 0 ? '╲' : '╱', Tone.Mist);
                c.Put(X(3 * d), top + d, '─', Tone.Mist);
                for (int ring = 4; ring < height * 2; ring += 4)
                {
                    if (d >= ring) continue;
                    c.Put(X(ring - d), top + d, side == 0 ? '╱' : '╲', Tone.Mist);
                }
            }
        }
        // Keep the spider above the crossed swords in short windows.
        int spider = top + 1 + Math.Abs(phase % 6 - 3) * Math.Min(3, height - 5) / 3;
        for (int y = top; y < spider; y++) c.Put(center, y, '┊', Tone.Edge);
        c.Text(center - 2, spider, 5, "╱╲◆╱╲", Tone.Patina);
        c.Put(center, spider, '◆', Tone.Green);
    }

    private static void Mines(Canvas c, int top, int floor, int phase)
    {
        int height = floor - top + 1;
        c.Fill(0, floor - 2, c.Width, 3, Tone.Rust);
        for (int x = 0; x < c.Width; x++)
        {
            int ridge = Math.Min(x % 11, 11 - x % 11);
            int ceiling = Math.Max(1, height * (6 - ridge) / 17);
            c.Fill(x, top, 1, ceiling, Tone.Raised);
            c.Put(x, top + ceiling, '▀', Tone.Mist);
            if (ridge == 0)
                c.Fill(x, top, 1, height, Tone.Slate);
            else if (ridge == 1)
                c.Fill(x, top, 1, height, Tone.Rust);
            else if (ridge == 2)
                c.Fill(x, top + ceiling, 1, height - ceiling, Tone.Wine);
            if (ridge > 1)
                c.Put(x, floor - 1, (x + phase) % 5 == 0 ? '▀' : '▄', Tone.Copper);
            if (x % 7 == 2)
            {
                int rise = (x + phase) % (height - 1);
                c.Put(x, floor - 1 - rise, '·', rise < 3 ? Tone.Gold : Tone.Ember);
            }
        }
    }

    private static void Cathedral(Canvas c, int top, int floor, int center, int phase)
    {
        int radius = (floor - top) / 2 + 2;
        int span = 2 * radius + 6;
        for (int x = 0; x < c.Width; x++)
        {
            int dx = (Math.Abs(x - center) + span / 2) % span - span / 2;
            if (Math.Abs(dx) > radius) continue;
            Tone Glass(int y)
            {
                int dy = y - radius;
                int distance = dx * dx + dy * dy;
                if (distance > radius * radius) return Tone.Slate;
                if (distance > (radius - 1) * (radius - 1)) return Tone.Edge;
                if (dx == 0 || dy == 0 || Math.Abs(dx) == Math.Abs(dy)) return Tone.Mist;
                return Math.Abs(dx) > Math.Abs(dy) ? Tone.Indigo : Tone.Patina;
            }
            for (int y = 0; y <= radius; y++)
                Sprite.Pair(c, x, top + y, Glass(2 * y), Glass(2 * y + 1));
            if (dx == 0)
                c.Put(x, top + radius / 2, '✦', (phase + x) % 2 == 0 ? Tone.Violet : Tone.Steel);
            if (dx % 4 == 0)
                c.Fill(x, top + radius + 1, 1, floor - top - radius, Tone.Indigo);
        }
    }
}
