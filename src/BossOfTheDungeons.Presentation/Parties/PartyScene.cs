namespace BossOfTheDungeons.Presentation.Parties;

// A room snapshot is already settled by the host. A terminal frame never
// reconstructs a battle, looks up private equipment or predicts another seat.
internal static class PartyScene
{
    internal static void Draw(Layout view, RoomBattle battle, int seat)
    {
        view.Heading($"Такт {battle.Round}/{Battle.RoundLimit}");
        int top = view.Header(1);
        int count = battle.Heroes.Length + battle.Enemies.Length;
        int cell = view.Width / count;
        if (!view.Wide || view.Bottom < 18 || cell < 13)
        {
            view.ListAndDetails(top);
            return;
        }

        int floor = top + 12;
        bool illustrate = view.Bottom >= floor + 10 &&
            battle.Heroes.All(h => Sprites.Hero(h.Class).Width < cell) &&
            battle.Enemies.All(e => Sprites.Monster(e.Kind).Width < cell);
        var canvas = view.Screen;
        int middle = view.Width * battle.Heroes.Length / count;
        if (illustrate && canvas.HalfColors)
            BattleBackdrop.Draw(canvas, battle.Depth, battle.Atlas, battle.Trial, top + 5, floor, middle, view.Phase,
                flooded: battle.Enemies is [{ Kind: EnemyKind.Tollkeeper }]);

        void Fighter(int n, string label, int hp, int max, float speed, int ready, RoomEffect[] effects,
            string note, Sprite sprite, Tone accent, Tone ink, bool active)
        {
            int x = view.Width * n / count;
            int width = view.Width * (n + 1) / count - x;
            if (active) canvas.Fill(x, top, width, 1, Tone.Rust);
            canvas.Text(x, top, width, (active ? "▸ " : "") + label, active ? Tone.Gold : ink, true);
            canvas.Meter(x + 1, top + 1, width - 2, hp, max, ink);
            canvas.Text(x, top + 2, width, hp == 0 ? "пал" : $"{hp}/{max}", hp == 0 ? Tone.Dim : Tone.Paper, true);
            if (hp == 0) return;
            string meter = TacticalInfo.Readiness(speed, ready);
            if (meter.Length > width) meter = $"{TacticalInfo.Speed(speed)} · {Math.Min(100, ready * 100 / Initiative.Threshold)}%";
            canvas.Text(x, top + 3, width, meter, Tone.Teal, true);
            string summary = effects.Length == 0 ? note : string.Join(" ", effects.Select(e => Labels.StatusName(e.Kind)).Distinct());
            canvas.Text(x, top + 4, width, summary, effects.Length > 0 ? Tone.Violet : Tone.Copper, true);
            if (illustrate) sprite.Paint(canvas, x + width / 2, floor, accent, ink);
        }

        foreach (var h in battle.Heroes)
        {
            string note = !h.Online ? "нет связи" : h.Guarded ? "защита" : $"М {h.Mana}  Б {h.Barrier}";
            string name = (h.Seat == seat ? "Вы · " : "") + h.Name;
            Fighter(h.Seat, name, h.Life, h.MaxLife, h.Initiative, h.Readiness, h.Effects, note,
                Sprites.Hero(h.Class), Sprites.Accent(h.Class), Tone.Teal, h.Seat == battle.ActiveSeat);
        }
        foreach (var e in battle.Enemies)
        {
            string note = e.Blocking ? "блок" : Bestiary.Get(e.Kind).Boss ? $"Фаза {e.Phase}" : "";
            Fighter(battle.Heroes.Length + e.Index, $"{e.Index + 1} {e.Name}", e.Health, e.MaxHealth,
                e.Initiative, e.Readiness, e.Effects, note, Sprites.Monster(e.Kind), Sprites.Accent(e.Kind), Tone.Red, false);
        }
        int rule = illustrate ? floor + 1 : top + 5;
        canvas.Rule(0, rule, canvas.Width, Tone.Mist);
        canvas.Put(middle, rule, '◆', Tone.Gold);
        view.ListAndDetails(rule + 1);
    }
}
