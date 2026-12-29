namespace BossOfTheDungeons.Presentation.Guidebook;

internal static class GuardianMoves
{
    public static void Describe(Panel panel, Enemy enemy, Battle battle)
    {
        var order = Enumerable.Range(0, enemy.Pattern.Length)
            .Select(i => Label(enemy.Pattern[(enemy.Step + i) % enemy.Pattern.Length]));
        panel.Add("Сейчас и далее: " + string.Join(" → ", order), Tone.Gold);
        if (!enemy.Enraged)
            panel.Add("С половины жизни, после ответа: " +
                string.Join(" → ", enemy.Type.SecondPhase.Select(Label)), Tone.Violet);
        if (battle.InterruptSpent) panel.Hint("Срыв уже использован в этом бою.");
        else
        {
            string limit = battle.Room.TwinGate ? " Один заряд на двоих. Срыв действует только на цель." : " Один раз за бой.";
            panel.Hint($"! Тяжёлый приём. X добавит срыв к атаке за {Battle.InterruptCost} маны.{limit}");
        }
    }

    private static string Label(Move move)
    {
        string name = move switch
        {
            Move.Block => "Блок",
            Move.Siphon => "Сглаз",
            Move.Bleed => "Рана",
            _ => Intent.NameOf(move)
        };
        return Intent.IsHeavy(move) ? "!" + name : name;
    }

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

    public static bool Stopped(Forecast? turn, int slot) =>
        turn != null && turn.Events.Any(e => e.Kind == EventKind.Interrupted && e.Subject == slot);

    // Only a projected response can change the phase. A flask leaves the current
    // move pending, and later moves describe the pattern, not predicted damage.
    public static void Order(Canvas c, int x, int y, int width, Enemy enemy, int slot, Forecast? turn, bool selected)
    {
        var after = turn?.Next;
        var next = after?.Enemies[slot];
        bool stopped = Stopped(turn, slot);
        string now = stopped ? "×" + Intent.NameOf(enemy.Intent) : Label(enemy.Intent);
        string tail = "";
        if (next is { Alive: false }) tail = " → повержен";
        else if (after is not { Over: true })
        {
            bool advanced = next != null && after is { Drank: false };
            var source = advanced ? next! : enemy;
            int first = source.Step + (advanced ? 0 : 1);
            string phase = source.Enraged != enemy.Enraged ? "II " : "";
            tail = " → " + phase + Label(source.Pattern[first % source.Pattern.Length]);
            string later = " → " + Label(source.Pattern[(first + 1) % source.Pattern.Length]);
            if (now.Length + tail.Length + later.Length <= width) tail += later;
        }
        c.Fill(x, y, width, 1, selected ? Tone.Raised : Tone.Slate);
        x += Math.Max(0, (width - now.Length - tail.Length) / 2);
        var ink = stopped ? Tone.Teal : Intent.IsHeavy(enemy.Intent) ? Tone.Red : Tone.Gold;
        c.Text(x, y, now.Length, now, ink);
        c.Text(x + now.Length, y, width - now.Length, tail, selected ? Tone.Paper : Tone.Dim);
    }
}
