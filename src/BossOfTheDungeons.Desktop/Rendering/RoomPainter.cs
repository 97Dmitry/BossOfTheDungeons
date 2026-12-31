using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Network;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Expeditions;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

// A room is authoritative. Never run a guessed party simulation to stage an effect.
internal sealed class RoomPainter(BattlePainter actors, Canvas c)
{
    public const int Height = 492;
    public const int Rows = 5;
    public static Rectangle Option(int row) => new(35, 510 + row * 50, 604, 46);
    public static Rectangle Accept => new(1040, 674, 362, 58);
    public static Rectangle Preview => new(666, 674, 350, 58);
    public static Rectangle Back => new(1184, 746, 218, 48);
    public static int First(int selection, int total) => Math.Clamp(selection - 2, 0, Math.Max(total - Rows, 0));

    private readonly PartyMotion _motion = new();
    public RoomBattle? Ending => _motion.Ending;
    public void Skip() => _motion.Skip();

    public void Update(RoomView? view, float delta, bool still, FeedbackTrack? feedback = null) =>
        _motion.Update(view, delta, still, feedback);

    public void Draw(NetworkSession net, RoomBattle battle, float time, bool still)
    {
        int heroes = battle.Heroes.Length, foes = battle.Enemies.Length;
        // A high volley or a wide afterglow must not cover the public HUD.
        _motion.Draw(actors, battle, time, still);
        c.Fill(0, 0, Stage.Width, 62, Ink * .95f);
        c.Fill(0, 61, Stage.Width, 1, Gold);
        string title = battle.District is { } district ? Atlas.Describe(district).Name :
            battle.Enemies is [{ Kind: EnemyKind.Tollkeeper }] ? Dungeon.Describe(Route.Secret, battle.Depth).Name :
            battle.Atlas ? "Атлас" : Dungeon.Region(battle.Depth);
        c.Label(title, 36, 11, 34, Gold, 430, title: true);
        string who = Ending != null ? "Завершение боя" : battle.ActiveSeat is not { } active ? "Отряд" :
            active == net.Room!.Seat ? "Ваш ход" : $"Ходит {battle.Heroes[active].Name}";
        c.Label(who, 720, 15, 29, Teal, 465, true, true);
        c.Label($"Место {net.Room!.Seat + 1}   ·   Такт {battle.Round}/{Battle.RoundLimit}", 1190, 17, 26, Paper, 400, true);

        foreach (var h in battle.Heroes)
        {
            int x = PartyMotion.Left(h.Seat, heroes);
            string state = !h.Online ? "Нет связи" : h.Life == 0 ? "Пал" : $"Мана {h.Mana} · Б {h.Barrier}";
            Panel(x, 668 / heroes - 9, h.Name, h.Life, h.MaxLife, h.Initiative, h.Readiness,
                h.Guarded ? "Защита · " + state : state, h.Effects, h.Seat == battle.ActiveSeat);
        }

        foreach (var e in battle.Enemies)
        {
            int x = PartyMotion.Right(e.Index, foes);
            Panel(x, Math.Min(340, 668 / foes - 9), e.Name, e.Health, e.MaxHealth, e.Initiative,
                e.Readiness, e.Blocking ? "Блок" : e.Health <= 0 ? "Пал" : $"Стадия {e.Phase}", e.Effects, false);
        }
        c.Fill(0, Height, Stage.Width, Stage.Height - Height, Ink);
        c.Fill(0, Height, Stage.Width, 2, Brass);
        if (Ending != null)
        {
            string outcome = battle.Heroes.Any(h => h.Life > 0) ? "Победа отряда" :
                battle.Events.Any(e => e.Kind == EventKind.Prayer) ? "Молитва о возврате" : "Поражение отряда";
            c.Label(outcome, Stage.Width / 2, 568, 48, Gold, 940, true, true);
            c.Label("Нажмите, чтобы пропустить", Stage.Width / 2, 648, 26, Muted, 488, true);
            return;
        }
        int start = First(net.Selected, net.Choices.Count);
        for (int i = start; i < Math.Min(net.Choices.Count, start + Rows); i++)
        {
            var box = Option(i - start);
            if (i == net.Selected)
            {
                c.Fill(box.X, box.Y, box.Width, box.Height, new Color(65, 42, 27));
                c.Frame(box, Gold);
            }
            c.Label($"{i + 1:D2}    {net.Choices[i].Name}", box.X + 11, box.Y + 9, 25,
                i == net.Selected ? Gold : Paper, box.Width - 22);
        }
        c.Label(c.Hints($"↑ ↓   Выбор    {net.Selected + 1} / {net.Choices.Count}      Enter   Подтвердить"), 42, 767, 22, Muted, 576);
        var current = net.Choices[net.Selected];
        c.Paragraph(current.Detail, 675, 518, 714, 25, Paper, 142);
        if (net.ActionId != null) c.Button(Preview, "P   Прогноз", false);
        else if (net.ClipboardText != null) c.Button(Preview, "Ctrl+C   Скопировать", false);
        c.Button(Accept, net.Busy ? "Подождите…" : "Подтвердить", true);
        c.Button(Back, "Esc   Назад", false);
    }

    private void Panel(int x, int w, string name, int hp, int max, float speed, int ready, string state, RoomEffect[] effects, bool active)
    {
        int left = x - w / 2;
        c.Fill(left, 76, w, 114, Ink * .9f);
        c.Frame(new Rectangle(left, 76, w, 114), active ? Gold : Brass);
        c.Label(name, x, 79, 24, active ? Gold : Paper, w - 12, true, true);
        c.Fill(left + 6, 106, (int)((w - 12) * (double)hp / max), 24, new Color(152, 40, 54));
        c.Label($"{hp} / {max}", x, 105, 22, Paper, w - 12, true);
        c.Label(state, x, 132, 22, Teal, w - 12, true);
        c.Label($"И {speed:0.##}  ·  Г {Math.Clamp(ready * 100L / Initiative.Threshold, 0, 100)}%", x, 158, 21, Muted, w - 12, true);
        if (effects.Length == 0) return;
        c.Fill(left, 445, w, 30, Ink * .93f);
        c.Label(string.Join(" · ", effects.Select(s => $"{Journey.EffectName(s.Kind)} {s.Turns}")),
            x, 448, 20, Coral, w - 12, true);
    }
}
