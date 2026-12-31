namespace BossOfTheDungeons.Presentation.Parties;

// A room snapshot is already settled by the host. A terminal frame never
// reconstructs a battle, looks up private equipment or predicts another seat.
internal static class PartyScene
{
    private static string Phase(RoomEnemy enemy) =>
        Bestiary.Get(enemy.Kind).Boss ? " " + TacticalInfo.Phase(enemy.Phase) : "";

    private static IEnumerable<string> Signs(RoomBattle battle)
    {
        foreach (var hero in battle.Heroes.Where(h => h.Life > 0 && h.Effects.Length > 0))
            yield return $"Г{hero.Seat + 1}{Labels.ShortEffects(hero.Effects.Select(e => e.Kind), 0)}";
        foreach (var foe in battle.Enemies.Where(e => e.Health > 0))
        {
            string phase = Phase(foe);
            if (foe.Effects.Length > 0 || phase != "")
                yield return $"В{foe.Index + 1}{phase}{Labels.ShortEffects(foe.Effects.Select(e => e.Kind), 0)}";
        }
    }

    internal static void Draw(Layout view, RoomBattle battle, int seat, bool workshop = false)
    {
        view.Heading($"Такт {battle.Round}/{Battle.RoundLimit}");
        int top = view.Header(1);
        if (battle.Signals.Length > 0)
        {
            var targets = string.Join(" ", battle.Signals.Where(s => s.Enemy.HasValue)
                .Select(s => $"Г{s.Seat + 1}→В{s.Enemy + 1}"));
            string ready = string.Join(" ", battle.Signals.Where(s => s.Ready).Select(s => $"Г{s.Seat + 1}"));
            if (targets.Length > 0) view.Screen.Text(2, top++, view.Width - 4, $"Цели · {targets}", Tone.Gold);
            if (ready.Length > 0) view.Screen.Text(2, top++, view.Width - 4, $"Готовы · {ready}", Tone.Teal);
        }
        int count = battle.Heroes.Length + battle.Enemies.Length;
        int cell = view.Width / count;
        if (!view.Wide || view.Bottom < 18 || cell < 13)
        {
            int x = 2;
            foreach (var signs in Signs(battle))
            {
                if (x + signs.Length > view.Width - 2)
                {
                    x = 2;
                    top++;
                }
                // Reserve two choices and their explanation even at 42×16.
                if (top >= view.Bottom - 7) break;
                view.Screen.Text(x, top, signs.Length, signs, Tone.Violet);
                x += signs.Length + 2;
            }
            if (x > 2) top++;
            view.ListAndDetails(top);
            return;
        }

        int floor = top + 12;
        bool illustrate = view.Bottom >= floor + 7 &&
            battle.Heroes.All(h => Sprites.Hero(h.Class).Width < cell) &&
            battle.Enemies.All(e => Sprites.Monster(e.Kind).Width < cell);
        var canvas = view.Screen;
        int middle = view.Width * battle.Heroes.Length / count;
        if (illustrate && canvas.HalfColors)
            BattleBackdrop.Draw(canvas, battle.Depth, battle.Atlas, battle.Trial, top + 5, floor, middle, view.Page.PlayImpact ? 0 : view.Phase,
                flooded: !workshop && battle.Enemies is [{ Kind: EnemyKind.Tollkeeper }]);

        void Fighter(int n, string label, int hp, int max, float speed, int ready, RoomEffect[] effects,
            string note, Sprite sprite, Tone accent, Tone ink, bool active, bool highlighted)
        {
            int x = view.Width * n / count;
            int width = view.Width * (n + 1) / count - x;
            if (active || highlighted) canvas.Fill(x, top, width, 1, Tone.Rust);
            canvas.Text(x, top, width, (active ? "▸ " : highlighted ? "* " : "") + label,
                active || highlighted ? Tone.Gold : ink, true);
            canvas.Meter(x + 1, top + 1, width - 2, hp, max, ink);
            canvas.Text(x, top + 2, width, hp == 0 ? "пал" : $"{hp}/{max}", hp == 0 ? Tone.Dim : Tone.Paper, true);
            if (hp == 0) return;
            string meter = TacticalInfo.Readiness(speed, ready);
            if (meter.Length > width) meter = $"{TacticalInfo.Speed(speed)} · {Math.Min(100, ready * 100 / Initiative.Threshold)}%";
            canvas.Text(x, top + 3, width, meter, Tone.Teal, true);
            string summary = effects.Length == 0 ? note : Labels.ShortEffects(effects.Select(e => e.Kind), width);
            canvas.Text(x, top + 4, width, summary, effects.Length > 0 ? Tone.Violet : Tone.Copper, true);
            if (illustrate && view.Playing == null) sprite.Paint(canvas, x + width / 2, floor, accent, ink);
        }

        foreach (var h in battle.Heroes)
        {
            string note = !h.Online ? "нет связи" : h.Guarded ? "защита" : $"М {h.Mana}  Б {h.Barrier}";
            string name = (h.Seat == seat ? "Вы · " : "") + h.Name;
            if (battle.Signals.Length > 0 || battle.Brace != null) name = $"Г{h.Seat + 1} {name}";
            Fighter(h.Seat, name, h.Life, h.MaxLife, h.Initiative, h.Readiness, h.Effects, note,
                Sprites.Hero(h.Class), Sprites.Accent(h.Class), Tone.Teal, h.Seat == battle.ActiveSeat,
                battle.Brace?.Partner == h.Seat);
        }
        foreach (var e in battle.Enemies)
        {
            string note = e.Blocking ? "блок" : "";
            string phase = Phase(e);
            bool targeted = battle.Signals.Any(s => s.Enemy == e.Index);
            string label = Layout.Clip($"{e.Index + 1} {e.Name}", cell - phase.Length - (targeted ? 2 : 0)) + phase;
            Fighter(battle.Heroes.Length + e.Index, label, e.Health, e.MaxHealth,
                e.Initiative, e.Readiness, e.Effects, note, Sprites.Monster(e.Kind), Sprites.Accent(e.Kind), Tone.Red, false, targeted);
        }
        if (illustrate && view.Playing is { } reel) BattleImpact.Draw(view, reel, middle, floor, 1);
        int rule = illustrate ? floor + 1 : top + 5;
        canvas.Rule(0, rule, canvas.Width, Tone.Mist);
        canvas.Put(middle, rule, '◆', Tone.Gold);
        view.ListAndDetails(rule + 1);
    }
}
