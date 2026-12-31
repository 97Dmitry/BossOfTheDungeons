namespace BossOfTheDungeons.Presentation.Rendering;

internal sealed partial class Menu
{
    // A quit from a child page still has to go through the editor's unsaved-changes prompt.
    public bool CanLeave(Func<bool> confirm)
    {
        bool quit = Exiting;
        Exiting = false;
        bool accepted = confirm();
        if (accepted && quit) Exiting = true;
        return accepted || Exiting;
    }

    public string? Edit(string title, string current, int limit, string hint)
    {
        string text = current;
        int cursor = text.Length;
        bool replace = true;
        string? error = null;
        while (!Exiting)
        {
            var page = new Page(title, [new("Применить")], _ => new Panel
            {
                hint,
                { replace ? "Печатайте для замены. Стрелки откроют правку текста." :
                    "Home и End перемещают курсор.", Tone.Dim }
            })
            {
                CanHelp = false,
                FreeText = true,
                Notice = error,
                Footer = "Enter принять  Esc или /esc отменить",
                Draw = layout =>
                {
                    layout.Heading($"{text.Length}/{limit}");
                    int y = 2;
                    layout.Caption(2, y++, layout.Width - 4, replace ? "ТЕКУЩЕЕ ЗНАЧЕНИЕ" : "НОВОЕ ЗНАЧЕНИЕ");
                    string value = replace ? text : text.Insert(cursor, "▏");
                    foreach (var line in Layout.Wrap([new(value)], layout.Width - 4))
                        layout.Screen.Text(2, y++, layout.Width - 4, line.Text, replace ? Tone.Gold : Tone.Teal);
                    y++;
                    layout.Details(0, y, layout.Width, layout.Bottom - y);
                }
            };
            var key = terminal.Read(page, 0, 0, editing: true);
            error = null;
            switch (key.Key)
            {
                case Key.Quit: Exiting = true; return null;
                case Key.Back: return null;
                case Key.Left: cursor = Math.Max(0, cursor - 1); break;
                case Key.Right: cursor = Math.Min(text.Length, cursor + 1); break;
                case Key.First: cursor = 0; break;
                case Key.Last: cursor = text.Length; break;
                case Key.Erase or Key.Delete when replace:
                    text = "";
                    cursor = 0;
                    break;
                case Key.Erase when cursor > 0: text = text.Remove(--cursor, 1); break;
                case Key.Delete when cursor < text.Length: text = text.Remove(cursor, 1); break;
                case Key.Text when key.Text is { } part && part.All(Terminal.Printable):
                    if (replace) { text = ""; cursor = 0; }
                    if (text.Length + part.Length > limit) { error = $"Не больше {limit} знаков."; break; }
                    text = text.Insert(cursor, part);
                    cursor += part.Length;
                    break;
                case Key.Pick:
                    var value = (key.Text ?? text).Trim();
                    if (value.Length == 0) return null;
                    if (value.Length <= limit && value.All(Terminal.Printable)) return value;
                    error = $"До {limit} печатных знаков.";
                    continue;
                default: continue;
            }
            replace = false;
        }
        return null;
    }
}
