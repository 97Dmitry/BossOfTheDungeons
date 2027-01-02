namespace BossOfTheDungeons.Presentation.Battles;

// The stage and the written forecast always use the same projected turn.
internal sealed class BattleScene(Character hero, Battle battle, HeroStats stats, int target, int[] alive,
    PlayedTurn? previous, bool interrupt, bool empower = false)
{
    private readonly Line? _note = BattleNotes.Solo(battle, previous);
    private const int CompactCharge = 13;

    public void Draw(Layout view, Forecast? turn, Panel written, int commands)
    {
        var after = turn?.Next;
        view.Heading(view.Wide ? LatestOutcome(view.ResultWidth) : null);
        if (view.Page.Options[view.Choice].Blocked is { } reason)
            written.Insert(0, new Line($"× {reason}", Tone.Red));
        var cue = view.Choice <= commands ? _note : null;
        // A single guardian already owns the row beside the interrupt charge.
        // Use it first, without hiding the armed interrupt or the turn totals.
        int space = view.Wide ? view.Width - view.Width / 2 : view.Width - CompactCharge;
        bool besideCharge = alive.Length == 1 && battle.Enemies[target].Boss && !interrupt &&
            cue is { } notice && notice.Fit(space).Length <= space;
        var inline = besideCharge ? cue : null;
        int y = view.Wide ? Stage(view, turn, inline) : Roster(view, turn, inline);
        if (!besideCharge && cue is { } note)
        {
            view.Screen.Fill(0, y, view.Width, 1, Tone.Raised);
            view.Screen.Text(1, y++, view.Width - 2, note.Fit(view.Width - 2), note.Color, true);
        }
        if (battle.CanEmpower(hero))
        {
            string toggle = empower ? "F отмена" : "F усилить";
            string cancel = view.Page.Shortcuts.Contains(Key.X) ? interrupt ? " X отмена" : " X срыв" : "";
            string targetKey = view.Page.Adjust != null ? " ←→" : "";
            view.Controls = $"↑↓{targetKey} {toggle}{cancel} Enter [ ] ?";
        }
        string title = view.Choice == commands ? "ЦЕЛЬ" : view.Choice > commands ? "ЖУРНАЛ" : "ПРОГНОЗ";
        if (view.Choice < commands) title = "ПРОГНОЗ · ВАШ ХОД";
        if (hero.Rules.NoFlask && view.Choice == commands - 1) title = "ФЛЯГА НЕДОСТУПНА";
        var tone = Tone.Copper;
        if (after is { Over: true })
        {
            title += after.Won ? "  ·  ПОБЕДА" : "  ·  ГИБЕЛЬ";
            tone = after.Won ? Tone.Green : Tone.Red;
        }
        else if (after != null)
        {
            int damage = alive.Sum(i => battle.Enemies[i].Health - after.Enemies[i].Health);
            if (damage > 0) title += $"  ·  −{damage} врагам";
            int lost = battle.Life - after.Life;
            if (lost > 0) title += $"  ·  −{lost} вам";
            if (lost < 0) title += $"  ·  +{-lost} вам";
        }
        var c = view.Screen;
        int w = view.Wide ? Math.Clamp(view.Width / 3, 30, 42) : view.Width;
        int rows = view.Bottom - y - 1;
        if (view.Wide)
        {
            c.Fill(0, y, w, rows + 1, Tone.Slate);
            int count = view.Page.Options.Count;
            string attacks = interrupt ? "АТАКИ СО СРЫВОМ" : empower ? "УСИЛЕННЫЕ АТАКИ" : "ПРИЁМ";
            view.Caption(2, y, w - 4, rows >= count ? attacks : $"{attacks}   {view.Choice + 1}/{count}");
            view.Choices(0, y + 1, w, rows, rows >= count * 2 - 1 ? 2 : 1);
            view.Caption(w + 2, y, c.Width - w - 4, title, tone);
            view.Details(w, y + 1, c.Width - w, rows, written);
        }
        else
        {
            int count = Math.Min(view.Page.Options.Count, Math.Max(1, rows / 2));
            view.Choices(0, y, w, count);
            view.Caption(1, y + count, w - 2, title, tone);
            view.Details(0, y + count + 1, w, rows - count, written);
        }
    }

    private string? LatestOutcome(int width)
    {
        if (previous != null) return Outcome(previous, width);
        if (battle.HeroActions != 0 || battle.Drank || battle.OpeningEvents.Count == 0) return null;
        var hit = battle.OpeningEvents.FirstOrDefault(e => e.Kind == EventKind.EnemyStrike);
        return hit.Kind == EventKind.EnemyStrike
            ? Layout.Clip($"До хода · {battle.Enemies[hit.Subject].Name} наносит вам {hit.Amount}", width)
            : Layout.Clip("До хода · откройте журнал боя", width);
    }

    // Damage events include absorbed hits. The final health change excludes them.
    private static string Outcome(PlayedTurn turn, int width)
    {
        static string Signed(int value) => $"{value:+0;−0;0}";
        var before = turn.Before;
        var after = turn.Result.Next;
        string move = Labels.ActionName(turn.Command);
        if (turn.Command.Kind == ActionKind.Flask)
        {
            string drink = $"Итог: {move}  ·  {BattleLog.FlaskChanges(turn.Result)}";
            if (drink.Length <= width) return drink;
            string changes = BattleLog.FlaskChanges(turn.Result, brief: true);
            string brief = $"Итог: {move}  {changes}";
            return brief.Length <= width ? brief : Layout.Clip($"Итог: {changes}", width);
        }
        int enemies = after.Enemies.Sum(e => e.Health) - before.Enemies.Sum(e => e.Health);
        int life = after.Life - before.Life;
        int barrier = after.Barrier - before.Barrier;
        string Stats(bool brief)
        {
            var deltas = new List<string>();
            if (enemies != 0) deltas.Add($"врагам {Signed(enemies)}");
            if (life != 0) deltas.Add($"{(brief ? "Ж" : "жизнь")} {Signed(life)}");
            if (barrier != 0) deltas.Add($"{(brief ? "Б" : "барьер")} {Signed(barrier)}");
            if (deltas.Count > 0) return string.Join("  ", deltas);
            int mana = after.Mana - before.Mana;
            return mana == 0 ? "без потерь" : $"мана {Signed(mana)}";
        }
        string full = $"Итог: {move}  ·  {Stats(false)}";
        if (full.Length <= width) return full;
        string shortStats = Stats(true);
        string compact = $"Итог: {move}  {shortStats}";
        if (compact.Length <= width) return compact;
        string deltas = $"Итог: {shortStats}";
        return deltas.Length <= width ? deltas : deltas.Replace("  ", " ");
    }

    private string Danger()
    {
        bool collapse = battle.Round >= Battle.RoundLimit - 2;
        var hazards = battle.Room.Hazards.Select(h => Dungeon.Describe(h).Name);
        string Until(int tick) => TacticalInfo.Time(tick * Initiative.Tick - battle.Time);
        if (battle.NextWave is int tick)
        {
            string waveTime = $"До волны {Until(tick)} т.";
            if (collapse) return $"{waveTime} · обвал {Until(Battle.RoundLimit)} т.";
            return $"{waveTime} · −{Crossing.WaveDamage(stats.Life)}";
        }
        return collapse ? $"До обвала {Until(Battle.RoundLimit)} т." : string.Join(" · ", hazards);
    }

    private string Condition(Enemy enemy, int width)
    {
        var parts = new List<string>();
        if (enemy.Marked) parts.Add("Метка срыва");
        if (enemy.Blocking) parts.Add("Блок");
        if (enemy.BoostUntil > battle.Time) parts.Add(enemy.Kind == EnemyKind.Kiln ? "Жар" : "Набат ×1,25");
        if (enemy.AllySource is int ally)
            parts.Add(battle.Enemies[ally].Kind == EnemyKind.Oracle ? "Оракул +25%" : "Вестник −2 м.");
        if (enemy.Slows.Percent > 0) parts.Add($"И −{enemy.Slows.Percent}%");
        if (enemy.Catalyst != Catalyst.None) parts.Add($"◆ {Bestiary.Aura(enemy.Catalyst).Name}");
        if (enemy.Inherited is { } inherited) parts.Add($"Наследие: {Labels.StatusName(inherited)}");
        if (enemy.Resonance is { } type) parts.Add($"−50% {Labels.Damage(type)}");
        if (enemy.Stoked) parts.Add("+40% силы");
        if (enemy.Effects.Active.Count > 0)
        {
            int space = width - parts.Sum(part => part.Length + 3);
            parts.Insert(0, Labels.ShortEffects(enemy.Effects.Active.Select(effect => effect.Kind), space));
        }
        if (enemy.Trait != Trait.None) parts.Add(Bestiary.TraitInfo(enemy.Trait).Name);
        return string.Join(" · ", parts);
    }

    private string Power()
    {
        var rule = Rhythm.For(hero.Class);
        if (empower) return $"{rule.Name} ВКЛ";
        if (battle.BuffTurns > 0) return $"{rule.Name} · {battle.BuffTurns} х.";
        if (battle.CanEmpower(hero)) return $"F {rule.Name} · {battle.Charge}/{rule.Limit}";
        return $"{rule.Resource} {battle.Charge}/{rule.Limit}";
    }

    private int Stage(Layout view, Forecast? turn, Line? inline)
    {
        var after = turn?.Next;
        var c = view.Screen;
        bool gate = battle.Enemies[target].Boss;
        string danger = Danger();
        if (danger.Length > 0) c.Text(0, 1, c.Width, $"◆  {danger}  ◆", Tone.Red, true);
        // Reserve the whole command list. Use spare lines for the scene only if a full sprite fits.
        int limit = view.Bottom - view.Page.Options.Count - 1;
        int top = limit < 14 && danger.Length == 0 ? 1 : 2;
        bool illustrate = limit >= top + 12;
        int y = illustrate ? Math.Clamp(view.Bottom - 10, top + 12, 23) : top + 4;
        if (gate && !illustrate) y++;
        int baseline = y - 2;
        int room = baseline - top - 3;
        // Keep names and selection markers over their original slots until
        // the fall has finished, including when a counter follows the kill.
        var slots = illustrate && view.Playing is { } playing ? playing.Slots : alive;
        int left = slots.Length switch { 1 => c.Width / 2, 2 => c.Width / 3, _ => c.Width * 27 / 100 };
        int scale = room >= 14 && (c.Width - left) / slots.Length >= 34 && left >= 32 ? 2 : 1;
        if (illustrate)
        {
            if (c.HalfColors)
                BattleBackdrop.Draw(c, battle.Room, top + 4, baseline, left, view.Page.PlayImpact ? 0 : view.Phase);
            c.Rule(0, baseline + 1, c.Width, Tone.Mist);
            if (view.Playing == null)
            {
                c.Text(left - 2, baseline - 2, 5, "╲ ╱", Tone.Copper, true);
                c.Put(left, baseline - 1, '╳', Tone.Gold);
                c.Text(left - 2, baseline, 5, "╱ ╲", Tone.Copper, true);
                Sprites.Hero(hero.Class).Paint(c, left / 2, baseline, Sprites.Accent(hero.Class), Tone.Gold, scale);
            }
        }
        string power = Power();
        bool wounds = battle.Wounds.Active.Count > 0;
        bool showPowerInTitle = wounds || hero.ActiveSet.Aura != Aura.None || battle.Provoker != null || battle.Slows.Percent > 0;
        string label = TacticalInfo.Readiness(battle.HeroInitiative, battle.HeroReadiness);
        if (showPowerInTitle && label.Length + power.Length + 3 <= left - 2) label += $" · {power}";
        c.Text(1, top, left - 2, label, Tone.Teal, true);
        Health(c, 1, top + 1, left - 2, battle.Life, stats.Life, after?.Life, Tone.Teal);
        string mana = $"Мана {battle.Mana}/{stats.Mana}  Барьер {battle.Barrier}";
        if (mana.Length > left - 2) mana = $"М {battle.Mana}/{stats.Mana}  Б {battle.Barrier}";
        c.Text(1, top + 2, left - 2, mana, Tone.Blue, true);
        string status = battle.Provoker != null ? "Провокация" :
            battle.Slows.Percent > 0 ? $"Замедление −{stats.EffectiveSlow(battle.Slows.Percent)}%" : "";
        if (wounds)
        {
            if (status.Length > 0) status += " · ";
            status += Labels.ShortEffects(battle.Wounds.Active.Select(e => e.Kind), left - 2 - status.Length);
        }
        else if (status.Length == 0)
            status = hero.ActiveSet.Aura != Aura.None ? Auras.Describe(hero.ActiveSet.Aura).Name : power;
        c.Text(1, top + 3, left - 2, status, wounds ? Tone.Red : showPowerInTitle ? Tone.Violet : Tone.Gold, true);
        if (gate) GuardianMoves.Charge(view, y - 1, left, battle.InterruptSpent, interrupt);
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = slots[i];
            int x = left + (c.Width - left) * i / slots.Length;
            int w = left + (c.Width - left) * (i + 1) / slots.Length - x;
            var enemy = battle.Enemies[slot];
            if (!enemy.Alive)
            {
                c.Text(x, top, w, enemy.Name, Tone.Dim, true);
                c.Text(x, top + 1, w, "пал", Tone.Dim, true);
                continue;
            }
            bool active = slot == target;
            string phase = enemy.Boss ? " " + TacticalInfo.Phase(enemy) : "";
            if (active) c.Fill(x, top, w, 1, Tone.Rust);
            string enemyLabel = (active ? "▸ " : "") + enemy.Name + phase;
            if (battle.Enemies.Count > 1 && enemyLabel.Length + 2 <= w) enemyLabel = $"{slot + 1} {enemyLabel}";
            c.Text(x, top, w, enemyLabel, active ? Tone.Gold : Tone.Paper, true);
            Health(c, x + 1, top + 1, w - 2, enemy.Health, enemy.MaxHealth, after?.Enemies[slot].Health, Tone.Red);
            string intent = Labels.Readiness(battle.Enemies[slot]);
            c.Text(x, top + 2, w, intent, Tone.Teal, true);
            c.Text(x, top + 3, w, Condition(enemy, w), Tone.Violet, true);
            if (illustrate)
            {
                if (view.Playing == null)
                    Sprites.Monster(enemy.Kind).Paint(c, x + w / 2, baseline, Sprites.Accent(enemy.Kind),
                        enemy.Boss ? Tone.Gold : Tone.Red, scale);
                if (!gate)
                {
                    if (active) c.Rule(x + 2, baseline + 1, w - 4, Tone.Copper, '━');
                    if (after?.Enemies[slot].Health is int next && next != enemy.Health)
                    {
                        string hp = $" {enemy.Health} → {next} ";
                        if (hp.Length <= w - 2)
                            c.Text(x, baseline + 1, w, hp, next < enemy.Health ? Tone.Gold : Tone.Green, true);
                    }
                }
            }
            if (gate && active)
            {
                string text = interrupt ? "Метка на одно действие" : $"Фаза {TacticalInfo.Phase(enemy)}";
                c.Text(x, y - 1, w, inline?.Fit(w) ?? text, inline?.Color ?? Tone.Gold, true);
            }
        }
        if (illustrate && view.Playing is { } reel)
            BattleImpact.Draw(view, reel, left, baseline, scale);
        return y;
    }

    private static void Health(Canvas c, int x, int y, int w, int hp, int max, int? next, Tone ink)
    {
        string text = $"{hp}/{max}";
        int length = Math.Min(26, w - text.Length - 1);
        x += (w - text.Length - length - 1) / 2;
        c.Meter(x, y, length, hp, max, ink, next);
        c.Text(x + length + 1, y, text.Length, text, ink);
    }

    private int Roster(Layout view, Forecast? turn, Line? inline)
    {
        var after = turn?.Next;
        bool gate = battle.Enemies[target].Boss;
        var c = view.Screen;
        int y = 1;
        string statsLine = $"{battle.Life}/{stats.Life}  Б {battle.Barrier}  М {battle.Mana}/{stats.Mana}" +
            (hero.Rules.NoFlask ? "" : $"  ×{battle.Flasks}");
        int meter = c.Width - statsLine.Length - 3;
        c.Meter(1, y, meter, battle.Life, stats.Life, Tone.Teal, after?.Life);
        c.Text(meter + 2, y++, statsLine.Length, statsLine, Tone.Teal);
        string aura = hero.ActiveSet.Aura == Aura.None ? "" : " · " + Auras.Describe(hero.ActiveSet.Aura).Name;
        string resource = battle.Provoker != null ? "Провокация"
            : battle.Slows.Percent > 0 ? $"Замедление −{stats.EffectiveSlow(battle.Slows.Percent)}%" : Power() + aura;
        resource = $"{TacticalInfo.Readiness(battle.HeroInitiative, battle.HeroReadiness)} · {resource}";
        c.Text(1, y++, c.Width - 2, resource, Tone.Gold);
        if (Danger() is { Length: > 0 } danger) c.Text(1, y++, c.Width - 2, $"◆ {danger}", Tone.Red);
        if (battle.Wounds.Active.Count > 0)
            c.Text(1, y++, c.Width - 2, $"Раны: {Labels.ShortEffects(battle.Wounds.Active.Select(e => e.Kind), c.Width - 8)}", Tone.Red);
        // Keep the outcome, two choices, forecast heading and two forecast rows visible.
        var result = LatestOutcome(c.Width - 2);
        int statusRows = view.Bottom - y - alive.Length - 5 - (gate ? 1 : 0) -
            (result != null ? 1 : 0) - (_note != null && inline == null ? 1 : 0);
        foreach (int slot in alive)
        {
            var e = battle.Enemies[slot];
            string phase = e.Boss ? " " + TacticalInfo.Phase(e) : "";
            string action = Labels.Readiness(battle.Enemies[slot]);
            string name = e.Catalyst == Catalyst.None ? e.Name : $"◆{e.Name}";
            string label = Layout.Clip(name, c.Width - action.Length - phase.Length - 12) + phase;
            if (slot == target) c.Fill(0, y, c.Width, 1, Tone.Rust);
            string row = $"{(slot == target ? "▸" : " ")} {label} {e.Health} → {action}";
            if (battle.Enemies.Count > 1) c.Put(0, y, (char)('1' + slot), Tone.Copper);
            c.Text(1, y++, c.Width - 2, row, slot == target ? Tone.Gold : Tone.Paper);
            string condition = Condition(e, c.Width - 4);
            if (condition != "" && (statusRows >= alive.Length || slot == target && statusRows > 0))
                c.Text(3, y++, c.Width - 4, condition, Tone.Violet);
        }
        if (gate)
        {
            GuardianMoves.Charge(view, y, CompactCharge, battle.InterruptSpent, interrupt);
            int width = c.Width - CompactCharge;
            string text = interrupt ? "Метка на одно действие" : "Срыв тяжёлого приёма";
            c.Text(CompactCharge, y++, width, inline?.Fit(width) ?? text, inline?.Color ?? Tone.Gold, true);
        }
        if (result != null)
        {
            c.Fill(0, y, c.Width, 1, Tone.Slate);
            c.Text(1, y++, c.Width - 2, result, Tone.Paper);
        }
        return y;
    }
}
