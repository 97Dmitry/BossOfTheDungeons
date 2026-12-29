namespace BossOfTheDungeons.Presentation.Battles;

// The stage and the written forecast always use the same projected turn.
internal sealed class BattleScene(Character hero, Battle battle, HeroStats stats, int target, int[] alive,
    PlayedTurn? previous, bool interrupt, bool empower = false)
{
    public void Draw(Layout view, Forecast? turn, Panel written, int commands)
    {
        var after = turn?.Next;
        view.Heading(view.Wide ? Result(view.ResultWidth) : null);
        if (view.Page.Options[view.Choice].Blocked is { } reason)
            written.Insert(0, new Line($"× {reason}", Tone.Red));
        int y = view.Wide ? Stage(view, turn) : Roster(view, turn);
        if (battle.CanEmpower(hero))
        {
            string toggle = empower ? "F отмена" : "F усилить";
            string cancel = view.Page.Shortcuts.Contains(Key.X) ? interrupt ? " X отмена" : " X срыв" : "";
            string targetKey = view.Page.Adjust != null ? " ←→" : "";
            view.Controls = $"↑↓{targetKey} {toggle}{cancel} Enter [ ] ?";
        }
        string title = view.Choice == commands ? "ЦЕЛЬ" : view.Choice > commands ? "ЖУРНАЛ" : "ПРОГНОЗ";
        if (battle.Tactical && view.Choice < commands) title = "ПРОГНОЗ · ВАШ ХОД";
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

    private string? Result(int width)
    {
        if (previous != null) return Outcome(previous, width);
        if (!battle.Tactical || battle.HeroActions != 0 || battle.Drank || battle.OpeningEvents.Count == 0) return null;
        var hit = battle.OpeningEvents.FirstOrDefault(e => e.Kind == EventKind.EnemyStrike);
        return hit.Kind == EventKind.EnemyStrike
            ? Layout.Clip($"До хода: {battle.Enemies[hit.Subject].Name} −{hit.Amount}", width)
            : Layout.Clip("До хода · см. журнал боя", width);
    }

    // Compare settled states: damage events also include hits absorbed by the barrier.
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

    private string Danger(Forecast? turn, int width)
    {
        bool collapse = battle.Round >= Battle.RoundLimit - 2;
        var hazards = battle.Room.Hazards.Select(h => Dungeon.Describe(h).Name);
        if (battle.Tactical)
        {
            string Until(int tick) => TacticalInfo.Time(tick * Initiative.Tick - battle.Time);
            if (battle.NextWave is int tick)
            {
                string waveTime = $"До волны {Until(tick)} т.";
                if (collapse) return $"{waveTime} · обвал {Until(Battle.RoundLimit)} т.";
                return $"{waveTime} · −{Crossing.WaveDamage(stats.Life)}";
            }
            return collapse ? $"До обвала {Until(Battle.RoundLimit)} т." : string.Join(" · ", hazards);
        }
        if (battle.NextWave is not int round)
            return collapse ? $"Ходов до обвала: {Battle.RoundLimit - battle.Round + 1}" : string.Join(" · ", hazards);

        int damage = Crossing.WaveDamage(stats.Life);
        bool now = round == battle.Round;
        bool stopped = now && turn?.Events.Any(e => e.Kind == EventKind.WaveStopped) == true;
        string wave = !now ? $"Волна: ход {round} · −{damage}"
            : turn?.Next.Won == true ? "Победа гасит волну"
            : stopped ? "Волна погашена"
            : $"Волна сейчас: −{damage}";
        // A guard now can leave the hero exposed on the next paid turn.
        bool exposed = now ? battle.Guarded && !stopped && turn?.Next.Won != true
            : turn?.Next is { Over: false, Guarded: true } next && next.Round == round;
        if (exposed) wave += " · без защиты";
        string info = collapse ? $"Обвал: {Battle.RoundLimit - battle.Round + 1} х." : string.Join(", ", hazards);
        if (wave.Length + info.Length + 3 <= width && info.Length > 0) return $"{wave} · {info}";
        if (collapse) return $"{wave} !{Battle.RoundLimit - battle.Round + 1}";
        return wave;
    }

    private string Condition(Enemy enemy)
    {
        var parts = new List<string>();
        if (battle.Tactical)
        {
            if (enemy.Marked) parts.Add("Метка срыва");
            if (enemy.Blocking) parts.Add("Блок");
            if (enemy.BoostUntil > battle.Time) parts.Add(enemy.Kind == EnemyKind.Kiln ? "Жар" : "Набат ×1,25");
            if (enemy.AllySource is int ally)
                parts.Add(battle.Enemies[ally].Kind == EnemyKind.Oracle ? "Оракул +25%" : "Вестник −2 м.");
            if (enemy.Slows.Percent > 0) parts.Add($"И −{enemy.Slows.Percent}%");
        }
        if (enemy.Catalyst != Catalyst.None) parts.Add($"◆ {Bestiary.Aura(enemy.Catalyst).Name}");
        if (enemy.Inherited is { } inherited) parts.Add($"Наследие: {Labels.StatusName(inherited)}");
        if (enemy.Resonance is { } type) parts.Add($"−50% {Labels.Damage(type)}");
        if (enemy.Stoked) parts.Add("+40% силы");
        if (enemy.Effects.Active.Count > 0) parts.Add(Labels.ShortEffects(enemy.Effects));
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

    private int Stage(Layout view, Forecast? turn)
    {
        var after = turn?.Next;
        var c = view.Screen;
        bool gate = battle.Enemies[target].Boss;
        int left = alive.Length switch { 1 => c.Width / 2, 2 => c.Width / 3, _ => c.Width * 27 / 100 };
        string danger = Danger(turn, c.Width - 6);
        if (danger.Length > 0) c.Text(0, 1, c.Width, $"◆  {danger}  ◆", Tone.Red, true);
        // Reserve the whole command list. Use spare lines for the scene only if a full sprite fits.
        int limit = view.Bottom - view.Page.Options.Count - 1;
        int top = limit < 14 && danger.Length == 0 ? 1 : 2;
        bool illustrate = limit >= top + 12;
        int y = illustrate ? Math.Clamp(view.Bottom - 10, top + 12, 23) : top + 4;
        if (gate && !illustrate) y++;
        int baseline = y - 2;
        int room = baseline - top - 3;
        int scale = room >= 14 && (c.Width - left) / alive.Length >= 34 && left >= 32 ? 2 : 1;
        if (illustrate)
        {
            if (c.HalfColors) Arcade(c, top + 4, baseline);
            c.Rule(0, baseline + 1, c.Width, Tone.Mist);
            c.Text(left - 2, baseline - 2, 5, "╲ ╱", Tone.Copper, true);
            c.Put(left, baseline - 1, '╳', Tone.Gold);
            c.Text(left - 2, baseline, 5, "╱ ╲", Tone.Copper, true);
            Sprites.Hero(hero.Class).Paint(c, left / 2, baseline, Sprites.Accent(hero.Class), Tone.Gold, scale);
        }
        string label = Labels.Identity(hero);
        string power = Power();
        bool wounds = battle.Wounds.Active.Count > 0;
        bool showPowerInTitle = wounds || hero.ActiveSet.Aura != Aura.None;
        if (showPowerInTitle) label = $"{hero.Name} · {power}";
        if (battle.Tactical) label = TacticalInfo.Readiness(battle.HeroInitiative, battle.HeroReadiness);
        c.Text(1, top, left - 2, label.Length <= left - 2 ? label : showPowerInTitle ? power : hero.Name,
            showPowerInTitle ? Tone.Gold : Tone.Teal, true);
        Health(c, 1, top + 1, left - 2, battle.Life, stats.Life, after?.Life, Tone.Teal);
        string mana = $"Мана {battle.Mana}/{stats.Mana}  Барьер {battle.Barrier}";
        if (mana.Length > left - 2) mana = $"М {battle.Mana}/{stats.Mana}  Б {battle.Barrier}";
        c.Text(1, top + 2, left - 2, mana, Tone.Blue, true);
        string status = wounds ? Labels.ShortEffects(battle.Wounds) :
            showPowerInTitle ? Auras.Describe(hero.ActiveSet.Aura).Name : power;
        if (battle.Provoker != null) status = "Провокация";
        else if (battle.Slows.Percent > 0) status = $"Замедление −{stats.EffectiveSlow(battle.Slows.Percent)}%";
        c.Text(1, top + 3, left - 2, status, wounds ? Tone.Red : showPowerInTitle ? Tone.Violet : Tone.Gold, true);
        if (gate) GuardianMoves.Charge(view, y - 1, left, battle.InterruptSpent, interrupt);
        for (int i = 0; i < alive.Length; i++)
        {
            int slot = alive[i];
            int x = left + (c.Width - left) * i / alive.Length;
            int w = left + (c.Width - left) * (i + 1) / alive.Length - x;
            var enemy = battle.Enemies[slot];
            bool active = slot == target;
            string phase = enemy.Boss ? " " + TacticalInfo.Phase(enemy) : "";
            if (active) c.Fill(x, top, w, 1, Tone.Rust);
            c.Text(x, top, w, (active ? "▸ " : "") + enemy.Name + phase, active ? Tone.Gold : Tone.Paper, true);
            Health(c, x + 1, top + 1, w - 2, enemy.Health, enemy.MaxHealth, after?.Enemies[slot].Health, Tone.Red);
            bool stopped = interrupt && active && GuardianMoves.Stopped(turn, slot);
            string intent = stopped ? "Срыв · урон 0" : Labels.MoveText(battle, slot, stats.Defense, w, after);
            c.Text(x, top + 2, w, intent, battle.Tactical || stopped ? Tone.Teal : Tone.Red, true);
            c.Text(x, top + 3, w, Condition(enemy), Tone.Violet, true);
            if (illustrate)
            {
                Sprites.Monster(enemy.Kind).Paint(c, x + w / 2, baseline, Sprites.Accent(enemy.Kind),
                    enemy.Boss ? Tone.Gold : Tone.Red, scale);
                if (active && !gate) c.Rule(x + 2, baseline + 1, w - 4, Tone.Copper, '━');
            }
            if (gate && !battle.Tactical) GuardianMoves.Order(c, x, y - 1, w, enemy, slot, turn, active);
            else if (gate && active)
                c.Text(x, y - 1, w, interrupt ? "Метка на одно действие" : $"Фаза {TacticalInfo.Phase(enemy)}", Tone.Gold, true);
        }
        if (illustrate && view.Page.PlayImpact && view.Phase > 0 && previous != null)
            BattleImpact.Draw(c, previous, alive, left, baseline, view.Phase);
        return y;
    }

    // Keep scenery below all status lines. In monochrome a dark background would
    // become a bright wall of characters behind the combatants.
    private void Arcade(Canvas c, int top, int floor)
    {
        int bays = Math.Max(3, (c.Width + 10) / 22);
        int region = (battle.Room.Depth - 1) / Dungeon.BossInterval;
        var glow = region switch
        {
            0 => Tone.Copper,
            1 => Tone.Steel,
            2 => Tone.Wine,
            _ => Tone.Violet
        };
        int rise = Math.Clamp((floor - top) / 2, 2, 5);
        for (int i = 0; i <= bays; i++)
        {
            int x = 1 + (c.Width - 3) * i / bays;
            int y = top + rise;
            c.Fill(x - 1, y, 3, floor - y + 1, Tone.Slate);
            c.Fill(x - 2, y, 5, 1, Tone.Raised);
            c.Fill(x - 2, floor, 5, 1, Tone.Raised);
            c.Put(x, y + 1, '▄', glow);
            c.Put(x, y + 2, '╵', Tone.Edge);
            if (i == bays) continue;
            int span = 1 + (c.Width - 3) * (i + 1) / bays - x;
            for (int j = 0; j < span; j++)
            {
                int distance = Math.Abs(2 * j - span);
                int roof = distance * distance * rise / (span * span);
                c.Fill(x + j, top, 1, roof, Tone.Slate);
                c.Put(x + j, top + roof, '▀', Tone.Raised);
            }
        }
    }

    private static void Health(Canvas c, int x, int y, int w, int hp, int max, int? next, Tone ink)
    {
        string text = $"{hp}/{max}";
        int length = Math.Min(26, w - text.Length - 1);
        x += (w - text.Length - length - 1) / 2;
        c.Meter(x, y, length, hp, max, ink, next);
        c.Text(x + length + 1, y, text.Length, text, ink);
    }

    private int Roster(Layout view, Forecast? turn)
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
        if (battle.Tactical) resource = $"{TacticalInfo.Readiness(battle.HeroInitiative, battle.HeroReadiness)} · {resource}";
        c.Text(1, y++, c.Width - 2, resource, Tone.Gold);
        if (Danger(turn, c.Width - 4) is { Length: > 0 } danger) c.Text(1, y++, c.Width - 2, $"◆ {danger}", Tone.Red);
        if (battle.Wounds.Active.Count > 0)
            c.Text(1, y++, c.Width - 2, $"Раны: {Labels.ShortEffects(battle.Wounds)}", Tone.Red);
        // Keep the outcome, two choices, forecast heading and two forecast rows visible.
        var result = Result(c.Width - 2);
        int statusRows = view.Bottom - y - alive.Length - 6 - (gate && result != null ? 1 : 0);
        foreach (int slot in alive)
        {
            var e = battle.Enemies[slot];
            string phase = e.Boss ? " " + TacticalInfo.Phase(e) : "";
            string action = Labels.MoveText(battle, slot, stats.Defense, c.Width - 27, after);
            if (!battle.Tactical && e.Boss && Intent.IsHeavy(e.Intent))
                action = GuardianMoves.Stopped(turn, slot) ? "×" + Intent.NameOf(e.Intent) : "!" + action;
            string name = e.Catalyst == Catalyst.None ? e.Name : $"◆{e.Name}";
            string label = Layout.Clip(name, c.Width - action.Length - phase.Length - 12) + phase;
            if (slot == target) c.Fill(0, y, c.Width, 1, Tone.Rust);
            c.Text(1, y++, c.Width - 2, $"{(slot == target ? "▸" : " ")} {label} {e.Health} → {action}",
                slot == target ? Tone.Gold : Tone.Paper);
            string condition = Condition(e);
            if (condition != "" && (statusRows >= alive.Length || slot == target && statusRows > 0))
                c.Text(3, y++, c.Width - 4, condition, Tone.Violet);
        }
        if (gate)
        {
            const int charge = 13;
            GuardianMoves.Charge(view, y, charge, battle.InterruptSpent, interrupt);
            if (battle.Tactical)
                c.Text(charge, y++, c.Width - charge, interrupt ? "Метка на одно действие" : "Ставка на тяжёлый приём", Tone.Gold, true);
            else GuardianMoves.Order(c, charge, y++, c.Width - charge, battle.Enemies[target], target, turn, true);
        }
        if (result != null)
        {
            c.Fill(0, y, c.Width, 1, Tone.Slate);
            c.Text(1, y++, c.Width - 2, result, Tone.Paper);
        }
        return y;
    }
}
