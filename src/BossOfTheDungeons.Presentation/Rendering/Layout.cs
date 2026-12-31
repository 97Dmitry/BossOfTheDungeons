namespace BossOfTheDungeons.Presentation.Rendering;

internal readonly record struct Frame(string Text, int MaxScroll, int Left = 0, int Top = 0, int Columns = 1);

internal sealed class Layout
{
    public const int MinimumWidth = 42;
    public const int MinimumHeight = 16;
    private const int MaxWidth = 146;
    private const int MaxHeight = 46;
    private const int HeadingMargins = 8;

    public Page Page { get; }
    public Canvas Screen { get; }
    public int Width => Screen.Width;
    public bool Wide => Width >= 75;
    public int ResultWidth => Width - HeadingMargins - (Page.CompactTitle ?? Page.Title).Length;
    public int Choice { get; }
    public int Columns { get; set; } = 1;
    public int Bottom => Screen.Height - (Page.Notice == null ? 1 : 2);
    public int Phase { get; }
    public BattleReel? Playing => Page.PlayImpact && Phase is >= 1 and <= BattleImpact.Frames &&
        Page.Reel is { } reel && (uint)Page.Segment < reel.Count ? reel : null;
    public string? Controls { get; set; }
    private readonly int _scroll;
    private int _maxScroll;

    private Layout(Page page, Canvas screen, int choice, int scroll, int phase)
    {
        Page = page;
        Screen = screen;
        Choice = choice;
        _scroll = scroll;
        Phase = phase;
    }

    public static Frame Render(Page page, int choice, int scroll, int width, int height, bool color,
        bool trueColor = false, bool ascii = false, int phase = 0)
    {
        if (width < MinimumWidth || height < MinimumHeight)
        {
            var message = Clip("Увеличьте окно до 42×16 · Q выход", width - 1);
            return new Frame(ascii ? new string(message.Select(Canvas.Plain).ToArray()) : message, 0);
        }
        var canvas = new Canvas(Math.Min(MaxWidth, width - 1), Math.Min(MaxHeight, height), color && !ascii);
        var layout = new Layout(page, canvas, choice, scroll, ascii ? 0 : phase);
        if (layout.Playing is { Ending: true } ending && layout.Wide && height >= 18)
            ending.Finale(layout);
        else if (page.Draw == null) layout.Standard();
        else page.Draw(layout);
        layout.Footer();
        return new Frame(canvas.Encode(color, trueColor, ascii), layout._maxScroll,
            (width - canvas.Width) / 2, (height - canvas.Height) / 2, layout.Columns);
    }

    public void Heading(string? result = null)
    {
        Screen.Fill(0, 0, Width, 1, Tone.Raised);
        int available = Width - (result == null ? 4 : result.Length + HeadingMargins);
        string title = Page.Title.Length > available ? Page.CompactTitle ?? Page.Title : Page.Title;
        // Drop the ornament and padding before losing a contract timer or the last outcome.
        if (title.Length > available && (result == null || title.Length + 1 + result.Length <= Width))
        {
            Screen.Text(0, 0, Width, title, Tone.Gold, result == null);
            if (result != null) Screen.Text(Width - result.Length, 0, result.Length, result, Tone.Paper);
            return;
        }
        Screen.Put(1, 0, '◆', Tone.Ember);
        Screen.Text(3, 0, Width - 4, title, Tone.Gold);
        string tag = result ?? Page.Tag;
        if (title.Length + tag.Length + HeadingMargins <= Width)
            Screen.Text(Width - tag.Length - 2, 0, tag.Length, tag, result == null ? Tone.Dim : Tone.Paper);
    }

    public int Header(int y)
    {
        foreach (var line in Page.Header)
            Screen.Text(2, y++, Width - 4, line.Fit(Width - 4), line.Color, line.Center);
        return y;
    }

    public void Caption(int x, int y, int width, string label, Tone tone = Tone.Copper)
    {
        Screen.Text(x, y, width, label, tone);
        if (label.Length + 2 < width)
            Screen.Rule(x + label.Length + 1, y, width - label.Length - 1);
    }

    private void Standard()
    {
        Heading();
        int y = Header(Page.Header.Count > 0 && Bottom >= 22 ? 2 : 1);
        if (Bottom >= 22 && Page.Header.Count > 0) y++;
        ListAndDetails(y);
    }

    public void ListAndDetails(int y, string? title = null, string? subtitle = null)
    {
        int left = Wide ? Math.Clamp(Width * 37 / 100, 31, 46) : Width;
        int available = Bottom - y - 1;
        int choices = Wide ? available : Math.Min(Page.Options.Count, Math.Max(1, (available - 1) / 2));
        int rows = Wide ? available : available - choices - 1;
        int right = Wide ? left + 1 : 0;
        int start = Wide ? y : y + choices + 1;
        if (Wide) Screen.Fill(0, y, left, Bottom - y, Tone.Slate);
        string counter = Page.Options.Count <= choices ? "" : $" {Choice + 1}/{Page.Options.Count}";
        Caption(2, y, left - 4, (title ?? "ВЫБОР") + counter);
        Choices(0, y + 1, left, choices);
        Caption(right + 2, start, Width - right - 4, subtitle ?? "ПОДРОБНОСТИ");
        Details(right, start + 1, Width - right, rows);
        int free = choices - Page.Options.Count;
        if (Wide && free > 0 && Page.Aside?.Invoke(Choice) is { } art)
        {
            int caption = art.Caption is { Count: > 0 } ? art.Caption.Count + 1 : 0;
            int scale = art.Image.Height * 2 + caption + 2 <= free && art.Image.Width * 2 <= left - 4 ? 2 : 1;
            int height = art.Image.Height * scale;
            if (free < height + 1) return;
            if (free < height + caption + 1) caption = 0;
            int baseline = Bottom - 1 - caption - (free - height - caption) / 2;
            var pose = art.Image;
            if (Page.Animated && Screen.HalfColors && art.Motion?.Invoke(Phase) is { } frame &&
                frame.Width * scale <= left - 4 && baseline - frame.Height * scale >= y + Page.Options.Count)
                pose = frame;
            pose.Paint(Screen, left / 2, baseline, art.Accent, art.Light, scale);
            if (caption > 0 && art.Caption != null) Lines(0, baseline + 2, left, art.Caption);
        }
    }

    public void Choices(int x, int y, int width, int rows, int step = 1)
    {
        int capacity = (rows + step - 1) / step;
        int first = Math.Clamp(Choice - capacity / 2, 0, Math.Max(0, Page.Options.Count - capacity));
        int rowWidth = capacity < Page.Options.Count ? width - 1 : width;
        for (int n = 0; n < capacity && first + n < Page.Options.Count; n++)
            ChoiceRow(first + n, x, y + step * n, rowWidth);
        if (capacity < 1) return;
        if (first > 0) Screen.Put(x + width - 1, y, '↑', Tone.Gold);
        if (first + capacity < Page.Options.Count)
            Screen.Put(x + width - 1, y + (capacity - 1) * step, '↓', Tone.Gold);
    }

    public void ChoiceRow(int index, int x, int y, int width, bool center = false)
    {
        var option = Page.Options[index];
        bool active = index == Choice;
        if (active)
        {
            Screen.Fill(x, y, width, 1, Tone.Rust);
            Screen.Put(x + 1, y, '▸', Tone.Gold);
        }
        string key = index < 99 ? $"{index + 1}" : "·";
        string? marker = option.Marker ?? (option.Blocked == null ? null : "×");
        string label = marker == null ? option.Label : $"{marker} {option.Label}";
        string value = option.Value;
        if (value.Length > (width - 5) / 2) value = "";
        int size = width - (value.Length > 0 ? value.Length + 2 : 1) - 5;
        int offset = center && value.Length == 0 ? Math.Max(0, (size - label.Length - 2) / 2) : 0;
        var ink = active ? Tone.Gold : option.Blocked != null ? Tone.Dim : option.Color;
        Screen.Text(x + 4 + offset - key.Length, y, key.Length, key, active ? Tone.Gold : Tone.Copper);
        Screen.Text(x + 5 + offset, y, size, label, ink);
        Screen.Text(x + width - value.Length - 1, y, value.Length, value, active ? Tone.Gold : Tone.Dim);
    }

    public IEnumerable<Line> Description()
    {
        var current = Page.Options[Choice];
        if (current.Blocked is { } reason)
            yield return new Line($"{current.Marker ?? "×"} {reason}", current.Marker == null ? Tone.Red : current.Color);
        foreach (var line in Page.Details(Choice)) yield return line;
    }

    public int Details(int x, int y, int w, int h, IEnumerable<Line>? content = null)
    {
        if (h <= 0) return 0;
        var lines = Wrap(content ?? Description(), w - 4).ToList();
        _maxScroll = Math.Max(0, lines.Count - h);
        int from = Math.Clamp(_scroll, 0, _maxScroll);
        Lines(x, y, w, lines.Skip(from).Take(h));
        if (from > 0) Screen.Put(x + w - 1, y, '↑', Tone.Gold);
        if (from < _maxScroll) Screen.Put(x + w - 1, y + h - 1, '↓', Tone.Gold);
        return Math.Min(lines.Count, h);
    }

    private void Lines(int x, int y, int width, IEnumerable<Line> lines)
    {
        foreach (var line in lines)
            Screen.Text(x + 2, y++, width - 4, line.Text, line.Color, line.Center);
    }

    public void Compare(int y, Panel current, Panel candidate, Panel changes)
    {
        if (!Wide)
        {
            Panel stacked = new() { { "НАДЕТО", Tone.Copper } };
            stacked.AddRange(current);
            stacked.Add("ПРИМЕРКА", Tone.Copper);
            stacked.AddRange(candidate);
            stacked.AddRange(changes);
            Details(0, y, Width, Bottom - y, stacked);
            return;
        }

        int middle = Width / 2;
        Caption(2, y, middle - 4, "НАДЕТО");
        Caption(middle + 2, y, middle - 4, "ПРИМЕРКА", Tone.Teal);
        var left = Wrap(current, middle - 4).ToArray();
        var right = Wrap(candidate, Width - middle - 4).ToArray();
        var summary = Wrap(changes, Width - 4).ToArray();
        int height = Math.Max(left.Length, right.Length);
        y++;
        int available = Bottom - y;
        _maxScroll = Math.Max(0, height + summary.Length - available);
        int from = Math.Clamp(_scroll, 0, _maxScroll);
        int rows = Math.Clamp(height - from, 0, available);
        Screen.Fill(middle, y, Width - middle, rows, Tone.Slate);
        Lines(0, y, middle, left.Skip(from).Take(rows));
        Lines(middle, y, Width - middle, right.Skip(from).Take(rows));
        Lines(0, y + rows, Width, summary.Skip(Math.Max(0, from - height)).Take(available - rows));
        if (from > 0) Screen.Put(Width - 1, y, '↑', Tone.Gold);
        if (from < _maxScroll) Screen.Put(Width - 1, Bottom - 1, '↓', Tone.Gold);
    }

    private void Footer()
    {
        if (Page.Notice is { } notice)
            Screen.Text(1, Bottom, Width - 2, notice, Tone.Red);
        int y = Screen.Height - 1;
        Screen.Fill(0, y, Width, 1, Tone.Raised);
        string adjust = Page.Adjust == null ? "" : $"  ←→ {Page.Adjust}";
        string pages = _maxScroll > 0 ? "  [ ] текст" : "";
        string help = Page.CanHelp ? "  ? помощь" : "";
        string arrows = Page.Horizontal ? "←→" : "↑↓";
        string keys = arrows + " выбор  Enter / 1–9" + adjust + pages + help + "  Esc назад  Q выход";
        if (keys.Length > Width - 2)
            keys = $"{arrows} Enter" + adjust + (_maxScroll > 0 ? "  [ ]" : "") + "  Esc" + (Page.CanHelp ? "  ?" : "") + "  Q";
        if (Page.Footer is { } footer && footer.Length <= Width - 2) keys = footer;
        if (Controls is { } controls && controls.Length <= Width - 2) keys = controls;
        Screen.Text(1, y, Width - 2, keys, Tone.Dim, true);
    }

    internal static IEnumerable<Line> Wrap(IEnumerable<Line> panel, int columns)
    {
        foreach (var line in panel)
        {
            string rest = line.Fit(columns);
            while (rest.Length > columns)
            {
                int end = rest.LastIndexOf(' ', columns);
                if (end < 1) end = columns;
                yield return line with { Text = rest[..end] };
                rest = rest[end..].TrimStart();
            }
            yield return line with { Text = rest };
        }
    }

    internal static string Clip(string text, int length) =>
        length <= 0 ? "" : text.Length <= length ? text : text[..(length - 1)] + "…";
}
