namespace BossOfTheDungeons.Presentation.Guidebook;

internal static class GuardianMoves
{
    public static void Charge(Layout view, int y, int width, bool spent, bool armed)
    {
        bool available = view.Page.Shortcuts.Contains(Key.X);
        string status = spent ? "Срыв 0/1" : armed ? "Срыв ВКЛ" :
            available ? $"X Срыв −{Battle.InterruptCost} м." : "Срыв 1/1";
        var c = view.Screen;
        c.Fill(0, y, width, 1, armed ? Tone.Rust : Tone.Raised);
        c.Text(0, y, width, status, armed ? Tone.Gold : available ? Tone.Teal : Tone.Dim, true);
        if (!available) return;
        string toggle = armed ? "X отмена" : "X срыв";
        string target = view.Page.Adjust == null ? "" : " ←→ цель";
        string full = $"↑↓ приём {target}   {toggle}   Enter / 1–9 ход   [ ] текст   ?   Esc   Q";
        view.Controls = full.Length <= view.Width - 2 ? full : $"↑↓{target} {toggle} Enter [ ] ? Esc";
    }
}
