using System.Text;

namespace BossOfTheDungeons.Presentation.Rendering;

// All coordinates are terminal cells. ANSI is applied once, after clipping and composition.
internal sealed class Canvas(int width, int height, bool halfColors)
{
    private readonly record struct Cell(char Glyph, Tone Ink, Tone Back);
    private readonly Cell[] _cells = new Cell[width * height];
    public int Width => width;
    public int Height => height;
    public bool HalfColors => halfColors;

    public void Put(int x, int y, char glyph, Tone ink, Tone? back = null)
    {
        if ((uint)x >= width || (uint)y >= height) return;
        ref var cell = ref _cells[y * width + x];
        cell = new Cell(glyph, ink, back ?? cell.Back);
    }

    public void Light(int center, int y, int radius, Tone back)
    {
        if ((uint)y >= height) return;
        int right = Math.Min(width - 1, center + radius);
        for (int x = Math.Max(0, center - radius); x <= right; x++)
        {
            ref var cell = ref _cells[y * width + x];
            cell = cell with { Back = back };
        }
    }

    public void Fill(int x, int y, int w, int h, Tone tone)
    {
        int left = Math.Max(0, x);
        int right = Math.Min(width, x + w);
        if (right <= left) return;
        for (int row = Math.Max(0, y); row < Math.Min(height, y + h); row++)
            Array.Fill(_cells, new Cell(' ', tone, tone), row * width + left, right - left);
    }

    public void Text(int x, int y, int w, string text, Tone ink = Tone.Paper, bool center = false)
    {
        if (w <= 0) return;
        text = Layout.Clip(text, w);
        if (center) x += (w - text.Length) / 2;
        for (int i = 0; i < text.Length; i++) Put(x + i, y, text[i], ink);
    }

    public void Rule(int x, int y, int w, Tone ink = Tone.Edge, char glyph = '─')
    {
        for (int i = 0; i < w; i++) Put(x + i, y, glyph, ink);
    }

    public void Meter(int x, int y, int w, int value, int max, Tone ink, int? next = null)
    {
        int Scale(int n) => n <= 0 ? 0 : Math.Clamp((n * w + max - 1) / max, 1, w);
        if (w < 1 || max < 1) return;
        int now = Scale(value), after = Scale(next ?? value);
        Rule(x, y, w, Tone.Edge, '░');
        Rule(x, y, Math.Min(now, after), ink, '█');
        if (after < now) Rule(x + after, y, now - after, Tone.Ember, '▒');
        if (after > now) Rule(x + now, y, after - now, Tone.Green, '▓');
    }

    public string Encode(bool color, bool trueColor, bool ascii)
    {
        var text = new StringBuilder((width + 1) * height);
        var palette = trueColor ? Palette.Rgb : Palette.Indexed;
        for (int y = 0; y < height; y++)
        {
            if (y > 0) text.Append('\n');
            Tone? ink = null, back = null;
            for (int x = 0; x < width; x++)
            {
                var cell = _cells[y * width + x];
                char glyph = cell.Glyph == '\0' ? ' ' : cell.Glyph;
                if (ascii) glyph = Plain(glyph);
                if (color)
                {
                    if (back != cell.Back)
                    {
                        text.Append("\u001b[48;").Append(palette[(int)cell.Back]).Append('m');
                        back = cell.Back;
                    }
                    if (glyph != ' ' && ink != cell.Ink)
                    {
                        text.Append("\u001b[38;").Append(palette[(int)cell.Ink]).Append('m');
                        ink = cell.Ink;
                    }
                }
                text.Append(glyph);
            }
            if (color) text.Append("\u001b[0m");
        }
        return text.ToString();
    }

    internal static char Plain(char c) => c switch
    {
        <= '~' or >= '\u0400' and <= '\u052f' => c,
        '─' or '━' or '–' or '—' or '−' => '-',
        '║' or '│' or '┊' or '╷' or '╵' or '▏' => '|',
        '╱' => '/',
        '╲' => '\\',
        '◀' or '◂' or '←' or '‹' => '<',
        '▶' or '▸' or '→' or '›' or '↳' => '>',
        '↑' => '^',
        '↓' => 'v',
        '×' or '╳' => 'x',
        '№' => '#',
        '✓' => '+',
        '◆' or '✦' or '♜' => '*',
        '◈' => '@',
        '●' => '+',
        '○' or '◇' => 'o',
        '█' => '#',
        '▓' => '=',
        '▀' => '^',
        '▄' => '_',
        '▒' or '░' => c == '▒' ? ':' : '.',
        '·' or '•' or '…' => '.',
        '«' or '»' => '"',
        'Ⅰ' => 'I',
        'Ⅱ' => '2',
        _ => '+'
    };
}

internal static class Palette
{
    // Keep the indexed palette distinct even in terminals with a customized base 16.
    private static readonly (int Rgb, int Index)[] Colors = Enum.GetValues<Tone>().Select(t => t switch
    {
        Tone.Night => (0x100f16, 233),
        Tone.Slate => (0x1b1a23, 234),
        Tone.Raised => (0x27232d, 235),
        Tone.Rust => (0x513326, 52),
        Tone.Edge => (0x534551, 239),
        Tone.Copper => (0xbf7952, 173),
        Tone.Paper => (0xe8ded0, 253),
        Tone.Dim => (0xada2a2, 246),
        Tone.Gold => (0xffcf83, 222),
        Tone.Teal => (0x79d3c6, 80),
        Tone.Red => (0xff8075, 210),
        Tone.Green => (0xb3d68c, 150),
        Tone.Blue => (0x8fbeed, 111),
        Tone.Violet => (0xceb0f0, 183),
        Tone.Ember => (0xf78942, 208),
        Tone.Wine => (0x983c3b, 131),
        Tone.Mist => (0x393443, 237),
        Tone.Steel => (0x786f82, 243),
        Tone.Coal => (0x09090e, 232),
        Tone.Grotto => (0x12212c, 17),
        Tone.Patina => (0x28505b, 23),
        Tone.Indigo => (0x392547, 53),
        Tone.Cobalt => (0x3e6ba2, 67),
        _ => throw new ArgumentOutOfRangeException(nameof(t))
    }).ToArray();

    public static readonly string[] Rgb = Colors.Select(c =>
        $"2;{c.Rgb >> 16};{c.Rgb >> 8 & 255};{c.Rgb & 255}").ToArray();
    public static readonly string[] Indexed = Colors.Select(c => $"5;{c.Index}").ToArray();
}
