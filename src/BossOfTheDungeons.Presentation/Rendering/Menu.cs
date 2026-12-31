namespace BossOfTheDungeons.Presentation.Rendering;

internal sealed partial class Menu(ITerminal terminal)
{
    public bool Exiting { get; private set; }
    public Discoveries Knowledge { get; set; } = Discoveries.Empty;
    public void OpenEncyclopedia(Campaign run) => Encyclopedia.Show(this, Knowledge.Include(run));
    public string? Warning { get; set; }
    public BattleReel? Ending { get; set; }

    public int Choose(Page page, int start = 0) => Choose(() => page, start);

    public int Choose(Func<Page> create, int start, Action<int, int>? adjust = null) =>
        Select(create, start, adjust).Index;

    public (int Index, Key Key) Select(Func<Page> create, int start, Action<int, int>? adjust = null,
        bool playImpact = false, Func<bool>? refresh = null)
    {
        int selected = start, scroll = 0;
        var page = create();
        while (!Exiting)
        {
            int count = page.Options.Count;
            selected = Math.Clamp(selected, 0, count - 1);
            var screen = page with
            {
                Notice = Warning ?? page.Notice,
                PlayImpact = playImpact || Ending != null,
                Reel = Ending ?? page.Reel
            };
            if (refresh?.Invoke() == true) return (selected, Key.Refresh);
            bool changed = false;
            var input = refresh == null
                ? terminal.Read(screen, selected, scroll)
                : terminal.ReadUntil(screen, selected, scroll, false, () => changed = refresh());
            // A plain terminal may have been blocked on a line while the list changed.
            if (changed || (input.Key is not (Key.Quit or Key.Back) && refresh?.Invoke() == true))
                return (selected, Key.Refresh);
            Ending = null;
            playImpact = false;
            switch (input.Key)
            {
                case Key.Quit:
                    Exiting = true;
                    return (-1, input.Key);
                case Key.Back:
                    return (-1, input.Key);
                case Key.Pick:
                    int index = input.Index ?? selected;
                    if (index < 0 || index >= count) continue;
                    if (page.Options[index].Blocked == null) return (index, Key.Pick);
                    selected = index;
                    break;
                case Key.First: selected = 0; break;
                case Key.Last: selected = count - 1; break;
                case Key.Up: selected = (selected + count - input.Columns) % count; break;
                case Key.Down: selected = (selected + input.Columns) % count; break;
                case Key.Left or Key.Right when adjust != null:
                    adjust(selected, input.Key == Key.Left ? -1 : 1);
                    page = create();
                    break;
                case Key.Left or Key.Right when page.Horizontal:
                    selected = (selected + count + (input.Key == Key.Left ? -1 : 1)) % count;
                    break;
                case Key.ScrollDown: scroll = Math.Min(input.MaxScroll, scroll + 2); continue;
                case Key.ScrollUp: scroll = Math.Max(0, Math.Min(input.MaxScroll, scroll) - 2); continue;
                case Key.Help when page.CanHelp: Guide.Show(this); continue;
                case var key when page.Shortcuts.Contains(key):
                    return (selected, key);
                default: continue;
            }
            scroll = 0;
        }
        return (-1, Key.Back);
    }

    public bool Confirm(string title, string question, string action) =>
        Confirm(title, new Panel { question }, action);

    public bool Confirm(string title, Panel question, string action) =>
        Choose(new Page(title, [new("Отмена"), new(action, Color: Tone.Red)], _ => question)
        { Draw = Sanctuary.Prompt }) == 1;

    public void Show(string title, Panel content, string close = "Понятно") =>
        Choose(new Page(title, [new(close, Color: Tone.Teal)], _ => content));

    public string? Name(string fallback)
    {
        string text = "";
        int cursor = 0;
        string? error = null;
        while (!Exiting)
        {
            var page = new Page("Имя героя", [new("В путь", Color: Tone.Gold)], _ => new Panel
            {
                $"До {Character.NameLimit} знаков. Можно использовать буквы, цифры, пробелы, дефис, апостроф и _.",
                "",
                { $"Оставьте поле пустым, чтобы взять имя «{fallback}».", Tone.Dim }
            })
            {
                Header = new Panel { { "› " + text.Insert(cursor, "▏"), Tone.Teal } },
                Draw = Sanctuary.Prompt,
                Footer = "Введите имя · Enter начать · Esc назад",
                Notice = error
            };
            var key = terminal.Read(page, 0, 0, editing: true);
            error = null;
            switch (key.Key)
            {
                case Key.Quit: Exiting = true; return null;
                case Key.Back: return null;
                case Key.Left when cursor > 0: cursor--; break;
                case Key.Right when cursor < text.Length: cursor++; break;
                case Key.First: cursor = 0; break;
                case Key.Last: cursor = text.Length; break;
                case Key.Erase when cursor > 0:
                    cursor--;
                    text = text.Remove(cursor, 1);
                    break;
                case Key.Delete when cursor < text.Length:
                    text = text.Remove(cursor, 1);
                    break;
                case Key.Text when key.Text is { } part && part.Length + text.Length <= Character.NameLimit:
                    text = text.Insert(cursor, part);
                    cursor += part.Length;
                    break;
                case Key.Pick:
                    string name = (key.Text ?? text).Trim();
                    if (name.Length == 0) return fallback;
                    if (Character.ValidName(name)) return name;
                    error = "Имя слишком длинное или содержит недопустимые символы.";
                    break;
            }
        }
        return null;
    }
}
