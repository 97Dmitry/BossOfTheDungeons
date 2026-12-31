namespace BossOfTheDungeons.Presentation.Battles;

// Only the space between the status lines and the fighters' feet belongs to the backdrop.
// Keep the focal point in the gap between the teams, even as the number of enemies changes.
internal static class BattleBackdrop
{
    public static void Draw(Canvas c, Dungeon room, int top, int floor, int center, int phase) =>
        Draw(c, room.Depth, room.Visit != null, room.Visit?.Trial == true, top, floor, center, phase,
            flooded: room.Route == Route.Secret);

    public static void Draw(Canvas c, int depth, bool atlas, bool trial, int top, int floor, int center, int phase,
        bool flooded = false)
    {
        if (flooded)
        {
            FloodedCrypt(c, top, floor, center, phase);
            return;
        }
        if (atlas)
        {
            AtlasSky(c, top, floor, center, phase, trial);
            return;
        }
        switch ((depth - 1) / Dungeon.BossInterval)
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
            case 4:
                Crypt(c, top, floor, center, phase);
                break;
            case 5:
                Cathedral(c, top, floor, center, phase);
                Echo(c, top, floor, center, phase);
                break;
            default:
                Cathedral(c, top, floor, center, phase);
                break;
        }
    }

    private static void FloodedCrypt(Canvas c, int top, int floor, int center, int phase)
    {
        int height = floor - top + 1;
        int water = floor - Math.Max(1, height / 4);
        int radius = Math.Clamp(height, 7, 13);
        int bay = 2 * radius + 1;
        c.Fill(0, top, c.Width, water - top, Tone.Slate);
        c.Fill(0, water, c.Width, floor - water + 1, Tone.Indigo);
        for (int x = 0; x < c.Width; x++)
        {
            int edge = Math.Abs((Math.Abs(x - center) + radius) % bay - radius);
            int arch = top + edge * (water - top) / (radius * 2 - edge);
            if (edge < radius)
            {
                c.Fill(x, arch, 1, water - arch, Tone.Grotto);
                c.Put(x, arch, '▀', Tone.Patina);
                if (edge % 4 == 2)
                    for (int y = arch + 1; y < water; y++) c.Put(x, y, '│', Tone.Coal);
            }
            else
                for (int y = top; y < water; y++) c.Put(x, y, '║', Tone.Mist);

            for (int y = water; y <= floor; y++)
            {
                int wave = (x + y * 5 + phase * (1 + y % 2)) % 11;
                if (wave < 3) c.Put(x, y, wave == 0 ? '≈' : '─', y == water ? Tone.Patina : Tone.Cobalt);
            }
        }
        // A lantern in each bay casts a broken reflection across the ripples.
        for (int x = center % bay; x < c.Width; x += bay)
        {
            int lantern = top + (water - top) / 2;
            for (int y = top + 1; y < lantern; y++) c.Put(x, y, '┊', Tone.Edge);
            c.Put(x, lantern, '♦', (x + phase) % 3 == 0 ? Tone.Ember : Tone.Gold, Tone.Rust);
            for (int y = water; y <= floor; y++)
                c.Put(x + (phase + y) % 3 - 1, y, '─', y == water ? Tone.Copper : Tone.Rust);
        }
    }

    private static void Crypt(Canvas c, int top, int floor, int center, int phase)
    {
        int height = floor - top + 1;
        for (int x = center % 13; x < c.Width; x += 13)
        {
            int y = top + Math.Abs(center - x) / 13 % 3;
            c.Fill(x - 3, y + 1, 7, floor - y, Tone.Slate);
            c.Text(x - 3, y, 7, "╭──◇──╮", Tone.Steel);
            for (int row = y + 1; row < floor; row++)
            {
                c.Put(x - 3, row, '│', Tone.Edge);
                c.Put(x + 3, row, '│', Tone.Edge);
                if ((row - y) % 3 == 2) c.Text(x - 2, row, 5, "─ ───", Tone.Mist);
            }
            int mote = (x + phase) % height;
            c.Put(x + 5, floor - mote, '✧', Tone.Teal);
        }
    }

    private static void Echo(Canvas c, int top, int floor, int center, int phase)
    {
        int radius = 3 + phase % 8;
        for (int i = 0; i < 3; i++)
        {
            int y = top + (floor - top) / 3 + i;
            if (y >= floor) break;
            int spread = radius + i * 6;
            c.Put(center - spread, y, '‹', Tone.Violet);
            c.Put(center + spread, y, '›', Tone.Violet);
        }
    }

    private static void AtlasSky(Canvas c, int top, int floor, int center, int phase, bool trial)
    {
        int height = floor - top + 1;
        var accent = trial ? Tone.Gold : Tone.Teal;
        for (int x = 1; x < c.Width; x += 4)
        {
            int y = top + (x * 19 + x * x / 11) % height;
            c.Put(x, y, (phase + x) % 5 == 0 ? '✦' : '·', (x + phase) % 3 == 0 ? accent : Tone.Steel);
        }
        int radius = Math.Min(6, height / 2);
        for (int i = -radius; i <= radius; i++)
        {
            int offset = (radius - Math.Abs(i)) * 2;
            c.Put(center - offset, top + radius + i, '◇', accent);
            c.Put(center + offset, top + radius + i, '◇', accent);
        }
        c.Put(center, top + radius, trial ? '♛' : '✦', Tone.Gold);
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
