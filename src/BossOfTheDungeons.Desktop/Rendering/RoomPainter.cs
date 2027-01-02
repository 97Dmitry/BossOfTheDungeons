using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Expeditions;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Parties;
using BossOfTheDungeons.Presentation.Battles;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

// A room is authoritative. Never run a guessed party simulation to stage an effect.
internal sealed partial class RoomPainter(BattlePainter actors, Canvas c)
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
    public BossEntrance? Entrance => _motion.Entrance;
    public bool Bracing => _motion.Film?.Current.Gesture == Gesture.Brace;
    public void Skip() => _motion.Skip();

    public void Update(RoomView? view, float delta, bool still, FeedbackTrack? feedback = null) =>
        _motion.Update(view, delta, still, feedback);

    internal static Rectangle Card(int slot, int count)
    {
        int centre = slot < 0 ? PartyMotion.Left(~slot, count) : PartyMotion.Right(slot, count);
        int width = Math.Min(340, 668 / count - 9);
        return new(centre - width / 2, 66, width, 130);
    }

    // Clicks only select commands offered in this exact snapshot. In particular,
    // clicking a partner can never spend mana or answer their vote.
    internal static int CardChoice(RoomView view, Point point)
    {
        if (view.Battle is not { Brace: null } battle) return -1;
        var mine = Array.Find(battle.Signals, s => s.Seat == view.Seat);
        int Find(string id) => Array.FindIndex(view.Choices, item => item.Id == id);
        foreach (var enemy in battle.Enemies)
            if (enemy.Health > 0 && Card(enemy.Index, battle.Enemies.Length).Contains(point))
                return Find(view.IsPractice ? $"hit:basic:{enemy.Index}" :
                    mine?.Enemy == enemy.Index ? "signal:clear" : $"signal:{enemy.Index}");
        foreach (var hero in battle.Heroes)
        {
            if (!hero.Online || !Card(~hero.Seat, battle.Heroes.Length).Contains(point)) continue;
            if (hero.Life == 0) return Find($"revive:{hero.Seat}");
            return Find(hero.Seat != view.Seat ? $"brace:{hero.Seat}" :
                view.IsPractice ? "guard" : mine?.Ready == true ? "signal:wait" : "signal:ready");
        }
        return -1;
    }

    internal static string SignalBadge(RoomSignal signal)
    {
        if (signal.Enemy is not int foe) return "Готов";
        return signal.Ready ? $"Готов · В{foe + 1}" : $"Цель В{foe + 1}";
    }

    internal static string Location(RoomBattle battle) =>
        battle.District is { } district ? Atlas.Describe(district).Name :
        battle.Enemies is [{ Kind: EnemyKind.Tollkeeper }] ? Dungeon.Describe(Route.Secret, battle.Depth).Name :
        battle.Atlas ? "Атлас" : Dungeon.Region(battle.Depth);

    internal static string TurnLabel(RoomView view, RoomBattle battle)
    {
        if (view.IsPractice)
        {
            if (battle.Heroes.Any(hero => !hero.Online)) return "Ждём отряд";
            if (view.Choices.Any(choice => choice.Id is "yes" or "practice:agree")) return "Ваш голос";
            if (view.Choices.Any(choice => choice.Id is "no" or "practice:cancel")) return "Ждём ответа";
        }
        if (battle.Brace != null) return "Щит к щиту";
        if (battle.ActiveSeat is not { } active) return "Отряд";
        return active == view.Seat ? "Ваш ход" : $"Ходит {battle.Heroes[active].Name}";
    }

    public void Draw(GameClient client, RoomView view, RoomBattle battle, float time, bool still)
    {
        if (Entrance != null)
        {
            actors.DrawEntrance(Entrance, time);
            return;
        }
        var net = client.Network;
        var game = client.Solo;
        int heroes = battle.Heroes.Length, foes = battle.Enemies.Length;
        // A high volley or a wide afterglow must not cover the public HUD.
        _motion.Draw(actors, battle, time, still);
        c.Fill(0, 0, Stage.Width, 62, Ink * .95f);
        c.Fill(0, 61, Stage.Width, 1, Gold);
        if (game != null) PracticeButtons(game);
        else c.Label(view.IsPractice ? "Проба · Без сохранения" : view.HallTitle ?? Location(battle),
            36, 11, 34, Gold, 430, title: true);
        string who = Ending != null ? "Завершение боя" : game?.Title ?? TurnLabel(view, battle);
        c.Label(who, 720, 15, 29, Teal, 465, true, true);
        string seat = game != null ? "Проба без сохранения" : $"Место {view.Seat + 1}";
        c.Label($"{seat}   ·   Такт {battle.Round}/{Battle.RoundLimit}", 1190, 17, 26, Paper, 400, true);

        foreach (var h in battle.Heroes)
        {
            string state = !h.Online ? "Нет связи" : h.Life == 0 ? "Пал" : $"Мана {h.Mana} · Б {h.Barrier}";
            var signal = Array.Find(battle.Signals, s => s.Seat == h.Seat);
            string badge = signal == null ? "" : SignalBadge(signal);
            bool highlighted = h.Seat == battle.ActiveSeat;
            if (battle.Brace is { } pair && (pair.Seat == h.Seat || pair.Partner == h.Seat))
            {
                int gain = h.Seat == pair.Seat ? pair.ActorBarrier : pair.PartnerBarrier;
                badge = $"−{pair.Cost} М   ·   +{gain} Б";
                highlighted = true;
            }
            if (game?.PartyPractice?.Practice.Run.Pending?.Decision is PartyDecision.Revive revival)
            {
                highlighted = h.Seat == view.Seat;
                if (h.Seat == revival.To) badge = "Вернуться в бой";
                else if (h.Seat == revival.Seat) badge = "Искра жизни · −1";
            }
            var card = Card(~h.Seat, heroes);
            string name = view.IsPractice && h.Name == $"Герой {h.Seat + 1}" ? Archetypes.For(h.Class).Name : h.Name;
            Panel(card, $"Г{h.Seat + 1}  {name}", h.Life, h.MaxLife, h.Initiative,
                h.Readiness, h.Guarded ? "Защита · " + state : state, h.Effects, highlighted, badge, portrait: true);
            actors.ClassPortrait(h.Class, new(card.Left + 5, badge.Length > 0 ? 69 : 78, 22, 22),
                time + h.Seat * .6f, still || !h.Online || h.Life == 0);
        }

        foreach (var e in battle.Enemies)
        {
            string targets = string.Join(" ", battle.Signals.Where(s => s.Enemy == e.Index).Select(s => $"Г{s.Seat + 1}"));
            var card = Card(e.Index, foes);
            Panel(card, $"В{e.Index + 1}  {e.Name}", e.Health, e.MaxHealth, e.Initiative,
                e.Readiness, e.Blocking ? "Блок" : e.Health <= 0 ? "Пал" : $"Фаза {e.Phase}", e.Effects,
                targets.Length > 0, targets.Length > 0 ? $"Цель · {targets}" : "");
            if (LastAttack(battle, e) is { } outcome)
            {
                c.Fill(card.Left, 432, card.Width, 22, Ink * .95f);
                c.Label(outcome, card.Center.X, 433, 19, Gold, card.Width - 6, true);
            }
        }
        c.Fill(0, Height, Stage.Width, Stage.Height - Height, Ink);
        c.Fill(0, Height, Stage.Width, 2, Brass);
        if (Bracing || Ending != null)
        {
            string outcome = Bracing ? "Барьеры подняты" : battle.Heroes.Any(h => h.Life > 0) ? "Победа отряда" :
                battle.Events.Any(e => e.Kind == EventKind.Prayer) ? "Молитва о возврате" : "Поражение отряда";
            c.Label(outcome, Stage.Width / 2, 548, 48, Gold, 940, true, true);
            if (Bracing && Array.Find(battle.Events, e => e.Kind == EventKind.Braced) is { } pair)
                c.Label($"{battle.Heroes[pair.Seat].Name} и {battle.Heroes[pair.Subject].Name} · потрачено по {pair.Amount} маны",
                    Stage.Width / 2, 616, 28, Teal, 1040, true);
            c.Label("Нажмите, чтобы пропустить", Stage.Width / 2, 678, 26, Muted, 488, true);
            return;
        }
        var choices = net?.Choices ?? game!.Choices;
        int selected = net?.Selected ?? game!.Selected;
        int start = First(selected, choices.Count);
        for (int i = start; i < Math.Min(choices.Count, start + Rows); i++)
        {
            var box = Option(i - start);
            if (i == selected)
            {
                c.Fill(box.X, box.Y, box.Width, box.Height, new Color(65, 42, 27));
                c.Frame(box, Gold);
            }
            c.Label($"{i + 1:D2}    {choices[i].Name}", box.X + 11, box.Y + 9, 25,
                i == selected ? Gold : Paper, box.Width - 22);
        }
        var current = choices[selected];
        string accept = net?.Busy == true ? "Подождите…" :
            game?.PartyPractice?.Practice.Run.Pending != null || net?.ActionId is "no" or "practice:cancel"
                ? current.Name : "Подтвердить";
        c.Label(c.Hints($"↑ ↓   Выбор    {selected + 1} / {choices.Count}      Enter   {accept}"), 42, 767, 22, Muted, 576);
        c.Paragraph(current.Detail, 675, 518, 714, 25, Paper, 142);
        if (net?.CanPreview == true || game?.CanForecastParty == true) c.Button(Preview, "P   Прогноз", false);
        else if (net?.ClipboardText != null) c.Button(Preview, "Ctrl+C   Скопировать", false);
        else if (battle.Brace is { } offer)
            c.Label($"По {offer.Cost} маны · ход Г{offer.Seat + 1}", Preview.Center.X, Preview.Y + 14, 26, Gold, Preview.Width, true);
        else if (net?.ActionId?.StartsWith("signal:", StringComparison.Ordinal) == true)
            c.Label("Сигнал без траты хода", Preview.Center.X, Preview.Y + 14, 24, Teal, Preview.Width, true);
        if (game != null)
        {
            c.Button(Compare, "C   Сравнить", false);
            c.Button(Details, "J   Отряд", false);
        }
        else if (battle.Brace == null)
            c.Label("Щёлкните по карточке, чтобы выбрать действие", 670, 766, 22, Muted, 488);
        c.Button(Accept, accept, true);
        c.Button(Back, "Esc   Назад", false);
    }

    internal static string? LastAttack(RoomBattle battle, RoomEnemy enemy)
    {
        int hits = 0;
        Status? wound = null;
        foreach (var e in battle.Events)
        {
            if (e.Kind is EventKind.EnemyMove or EventKind.Reaction or EventKind.Interrupted) break;
            if (e.Subject != enemy.Index) continue;
            if (e.Kind == EventKind.Strike)
            {
                hits++;
                wound ??= BattleOrders.StrikeWound(e.Skill);
            }
            if (e.Kind == EventKind.Discharge && e.Status is Status.Burn or Status.Bleed or Status.Poison)
                return $"×{hits} · {WoundSpending.Brief(e.Status.Value, e.Amount, e.Remaining)}";
        }
        return wound is { } status
            ? $"Удары {hits} · {BattleOrders.WoundsAfterHit(status, kind => WoundSpending.Remaining(enemy, kind))}" : null;
    }

    private void Panel(Rectangle card, string name, int hp, int max, float speed, int ready,
        string state, RoomEffect[] effects, bool active, string badge, bool portrait = false)
    {
        int x = card.Center.X, left = card.X, w = card.Width;
        c.Fill(left, card.Y, w, card.Height, Ink * .92f);
        c.Frame(card, active ? Gold : Brass, active ? 2 : 1);
        int inset = badge.Length > 0 ? 0 : 11;
        int icon = portrait ? 26 : 0;
        c.Label(name, x + icon / 2, 68 + inset, 23, active ? Gold : Paper, w - 12 - icon, true, true);
        c.Fill(left + 6, 94 + inset, (int)((w - 12) * (double)hp / max), 23, new Color(152, 40, 54));
        c.Label($"{hp} / {max}", x, 93 + inset, 21, Paper, w - 12, true);
        c.Label(state, x, 118 + inset, 21, Teal, w - 12, true);
        c.Label($"И {speed:0.##}  ·  Г {Math.Clamp(ready * 100L / Initiative.Threshold, 0, 100)}%", x, 142 + inset, 20, Muted, w - 12, true);
        if (badge.Length > 0)
        {
            c.Fill(left + 4, 165, w - 8, 27, new Color(23, 58, 64));
            c.Label(badge, x, 166, 22, active ? Gold : Teal, w - 12, true);
        }
        if (effects.Length == 0) return;
        c.Fill(left, 456, w, 30, Ink * .93f);
        c.Label(string.Join(" · ", effects.Select(s => $"{BattleOrders.EffectName(s.Kind)} {s.Turns}")),
            x, 459, 20, Coral, w - 12, true);
    }
}
