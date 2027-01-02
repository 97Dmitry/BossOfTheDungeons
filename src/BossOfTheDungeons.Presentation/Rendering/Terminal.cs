using System.Globalization;
using System.Text;

namespace BossOfTheDungeons.Presentation.Rendering;

internal enum Key
{
    Ignore, Up, Down, Left, Right, First, Last, ScrollUp, ScrollDown, Pick, Back, Help, Quit, Text, Erase, Delete,
    E, F, R, X, C, M, N, T, G, U, O, K, V, Refresh
}

internal readonly record struct Input(Key Key, int? Index = null, string? Text = null, int MaxScroll = 0, int Columns = 1)
{
    public Input On(Frame frame) => this with { MaxScroll = frame.MaxScroll, Columns = frame.Columns };

    public static Input Parse(string value) => value.Trim().ToLowerInvariant() switch
    {
        "w" or "ц" or "up" => new(Key.Up),
        "s" or "ы" or "down" => new(Key.Down),
        "a" or "ф" or "left" => new(Key.Left),
        "d" or "в" or "right" => new(Key.Right),
        "[" or "х" => new(Key.ScrollUp),
        "]" or "ъ" => new(Key.ScrollDown),
        "0" or "b" or "и" or "esc" => new(Key.Back),
        "q" or "й" or "quit" => new(Key.Quit),
        "?" or "h" or "р" => new(Key.Help),
        "e" or "у" => new(Key.E),
        "f" or "а" => new(Key.F),
        "r" or "к" => new(Key.R),
        "x" or "ч" => new(Key.X),
        "c" or "с" => new(Key.C),
        "m" or "ь" => new(Key.M),
        "n" or "т" => new(Key.N),
        "t" or "е" => new(Key.T),
        "g" or "п" => new(Key.G),
        "u" or "г" => new(Key.U),
        "o" or "щ" or "map" => new(Key.O),
        "k" or "л" or "links" => new(Key.K),
        "v" or "м" or "available" => new(Key.V),
        "" or "enter" => new(Key.Pick),
        var text when int.TryParse(text, out int number) && number > 0 => new(Key.Pick, number - 1),
        _ => new(Key.Ignore)
    };
}

internal interface ITerminal
{
    Input Read(Page page, int selected, int scroll, bool editing = false);

    Input ReadUntil(Page page, int selected, int scroll, bool editing, Func<bool>? interrupted) =>
        Read(page, selected, scroll, editing);
}

internal sealed class Terminal : ITerminal, IDisposable
{
    private readonly bool _interactive;
    private readonly bool _color;
    private readonly bool _previousControl;
    private readonly bool _trueColor;
    private readonly bool _ascii;
    private readonly bool _still;
    private (int Width, int Height) _lastSize;
    private string[] _lastRows = [];

    // Filenames and OS diagnostics may contain terminal commands or change text direction.
    public static string SafeText(string value) =>
        new(value.Select(c => char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator ? '�' : c).ToArray());

    public Terminal(bool plain, bool ascii, bool still)
    {
        _ascii = ascii;
        _still = still || ascii;
        _interactive = !plain && !Console.IsInputRedirected && !Console.IsOutputRedirected &&
            Environment.GetEnvironmentVariable("TERM") != "dumb";
        _color = _interactive && Environment.GetEnvironmentVariable("NO_COLOR") == null;
        _trueColor = Environment.GetEnvironmentVariable("COLORTERM") is "truecolor" or "24bit";
        if (!_interactive) return;
        _previousControl = Console.TreatControlCAsInput;
        Console.TreatControlCAsInput = true;
        Console.Write("\u001b[?1049h\u001b[?25l");
    }

    public Input Read(Page page, int selected, int scroll, bool editing = false) =>
        ReadUntil(page, selected, scroll, editing, null);

    public Input ReadUntil(Page page, int selected, int scroll, bool editing, Func<bool>? interrupted)
    {
        if (!_interactive) return ReadLine(page, selected, scroll, editing);
        long start = Environment.TickCount64;
        while (true)
        {
            var size = (Width: Console.WindowWidth, Height: Console.WindowHeight);
            bool small = size.Width < Layout.MinimumWidth || size.Height < Layout.MinimumHeight;
            long now = Environment.TickCount64;
            long elapsed = now - start;
            int segment = (int)(elapsed / BattleImpact.Duration);
            int burst = !_still && page.PlayImpact && segment < (page.Reel?.Count ?? 0)
                ? BattleImpact.Frame(elapsed % BattleImpact.Duration) : 0;
            if (burst != 0 && segment != page.Segment) page = page with { Segment = segment };
            // The one-shot impact and the slower ambient animation share a phase.
            // Retire the impact before resuming the ambient clock, even after resize.
            if (burst == 0 && page.PlayImpact) page = page with { PlayImpact = false };
            bool animate = !_still && (page.Animated || burst != 0);
            long next = burst > 0 ? start + segment * BattleImpact.Duration + burst * BattleImpact.FrameTime
                : now + 480 - now % 480;
            var frame = Layout.Render(page, selected, scroll, size.Width, size.Height, _color, _trueColor, _ascii,
                burst > 0 ? burst : animate ? (int)(now / 480 % 90) : 0);
            Paint(frame, size != _lastSize);
            _lastSize = size;

            while (!Console.KeyAvailable && size == (Console.WindowWidth, Console.WindowHeight)
                && (!animate || small || Environment.TickCount64 < next))
            {
                if (interrupted?.Invoke() == true) return new Input(Key.Ignore);
                Thread.Sleep(burst == 0 ? 25 : 10);
            }
            if (!Console.KeyAvailable) continue;
            var key = Console.ReadKey(intercept: true);
            if (key.KeyChar is '\u0003' or '\u0004') return new Input(Key.Quit);
            if (small)
            {
                if (Input.Parse(key.KeyChar.ToString()).Key == Key.Quit) return new Input(Key.Quit);
                continue;
            }
            // A finishing blow replaces the field before the next menu. Skip
            // with any key without also buying or accepting the first option.
            if (burst != 0 && page.Reel is { Ending: true } && size.Width >= 76 && size.Height >= 18)
            {
                if (Input.Parse(key.KeyChar.ToString()).Key == Key.Quit) return new Input(Key.Quit);
                page = page with { PlayImpact = false };
                continue;
            }
            if (key.Key == ConsoleKey.Escape) return new Input(Key.Back);
            if (key.Key == ConsoleKey.Enter) return new Input(Key.Pick);
            var input = key.Key switch
            {
                ConsoleKey.LeftArrow => new Input(Key.Left),
                ConsoleKey.RightArrow => new Input(Key.Right),
                ConsoleKey.Home => new Input(Key.First),
                ConsoleKey.End => new Input(Key.Last),
                ConsoleKey.Backspace when editing => new Input(Key.Erase),
                ConsoleKey.Delete when editing => new Input(Key.Delete),
                _ when editing => (page.FreeText ? Printable(key.KeyChar) : Character.IsNameCharacter(key.KeyChar))
                    ? new Input(Key.Text, Text: key.KeyChar.ToString()) : new Input(Key.Ignore),
                ConsoleKey.UpArrow => new Input(Key.Up),
                ConsoleKey.DownArrow => new Input(Key.Down),
                ConsoleKey.Tab => new Input(Key.Right),
                ConsoleKey.PageUp => new Input(Key.ScrollUp),
                ConsoleKey.PageDown => new Input(Key.ScrollDown),
                ConsoleKey.F1 => new Input(Key.Help),
                ConsoleKey.Backspace => new Input(Key.Back),
                _ => Input.Parse(key.KeyChar.ToString())
            };
            return input.On(frame);
        }
    }

    internal static bool Printable(char c) =>
        c == ' ' || char.IsLetterOrDigit(c) || char.IsPunctuation(c) || char.IsSymbol(c);

    private void Paint(Frame frame, bool resized)
    {
        var rows = frame.Text.Split('\n');
        var output = new StringBuilder();
        if (resized)
        {
            if (_color)
            {
                var palette = _trueColor ? Palette.Rgb : Palette.Indexed;
                output.Append("\u001b[48;").Append(palette[(int)Tone.Night]).Append('m');
            }
            output.Append("\u001b[2J");
            if (_color) output.Append("\u001b[0m");
        }
        for (int i = 0; i < rows.Length; i++)
        {
            if (!resized && i < _lastRows.Length && rows[i] == _lastRows[i]) continue;
            output.Append("\u001b[").Append(frame.Top + i + 1).Append(';').Append(frame.Left + 1).Append('H').Append(rows[i]);
        }
        if (output.Length > 0) Console.Write(output.ToString());
        _lastRows = rows;
    }

    private Input ReadLine(Page page, int selected, int scroll, bool editing)
    {
        if (!editing && page.Footer == null)
            page = page with { Footer = "Номер / Enter · W/S выбор · A/D смена · [ ] текст · 0 назад · ? справка · Q выход" };
        var frame = Layout.Render(page, selected, scroll, 100, 25, false, ascii: _ascii);
        Console.WriteLine(frame.Text);
        string? line = Console.ReadLine();
        if (line == null) return new Input(Key.Quit);
        if (editing) return line == (page.FreeText ? "/esc" : "0") ? new Input(Key.Back) : new Input(Key.Pick, Text: line);
        return Input.Parse(line).On(frame);
    }

    public void Dispose()
    {
        if (!_interactive) return;
        Console.Write("\u001b[0m\u001b[?25h\u001b[?1049l");
        Console.TreatControlCAsInput = _previousControl;
    }
}
