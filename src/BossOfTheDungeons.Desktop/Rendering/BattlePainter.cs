using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class BattlePainter(SpriteBatch batch, Illustrations art, Canvas c, ActorRig actors)
{
    private const int HeroX = 288, Floor = 544;

    public static Rectangle Inspect => new(509, 757, 201, 46);
    public static Rectangle ToMenu => new(726, 757, 211, 46);

    public void Traveller(CampTrade offer, int baseline, int size, float time, bool still) =>
        actors.Draw(art.Traveller(offer.Gold < 0), CampPainter.Resident, false, 1052, baseline, size, time, still, default);

    public void Hero(CharacterClassEnum hero, int x, int baseline, int size, float seconds, bool still,
        Pose pose = default, int frame = Frames.Ready) =>
        actors.DrawHero(hero, new(x, baseline, size), frame, seconds, still, pose);

    public void Enemy(EnemyKind kind, bool enraged, int x, int baseline, int size, float seconds, bool still,
        Pose pose = default, int frame = Frames.Wait) =>
        actors.DrawEnemy(kind, enraged, new(x, baseline, size), frame, seconds, still, pose);

    private static int Size(Enemy enemy, int count) => count switch
    {
        3 => enemy.Kind == EnemyKind.Viper ? 225 : 267,
        2 when enemy.Boss => 318,
        _ when enemy.Boss => 333,
        _ => enemy.Kind == EnemyKind.Viper ? 241 : 289
    };

    private static string Position(Dungeon room) => room.Visit is { } visit
        ? $"{(visit.Trial ? "Испытание" : "Атлас")} · {visit.Position}"
        : room.Depth <= Dungeon.CampaignDepth ? $"Этаж {room.Depth} / {Dungeon.CampaignDepth}"
        : $"Эхо {room.Depth - Dungeon.CampaignDepth} / {Dungeon.FinalDepth - Dungeon.CampaignDepth}";

    public void Draw(Journey game, float seconds, bool still) =>
        Draw(game.Orders!, game.Selected, game.Title, game.LastTurn, seconds, still, practice: game.Practice);

    public void Draw(HallBrowser editor, float seconds, bool still) =>
        Draw(editor.Orders!, editor.Selected, editor.Current.Name, editor.Run!.LastAction, seconds, still, editor.EncounterTitle);

    private void Draw(BattleOrders board, int selection, string title, PlayedTurn? previous,
        float seconds, bool still, string? encounter = null, BattlePractice? practice = null)
    {
        bool testing = encounter != null;
        var battle = board.Battle;
        var stats = board.Combat.Stats;
        var next = board.Choices[selection].Forecast?.Next;
        var hero = board.Hero;
        var charge = Rhythm.For(hero.Class);
        c.Fill(0, 0, Stage.Width, 66, Ink * .95f);
        c.Fill(0, 65, Stage.Width, 1, Gold);
        c.Gem(31, 33, 7, Gold);
        if (practice != null)
        {
            PracticeButtons(practice);
            c.Label($"Проба хода   ·   {title}", 738, 3, 29, Gold, 514, true, true);
        }
        else if (encounter != null)
        {
            c.Label(encounter, 54, 3, 29, Paper, 506, title: true);
            c.Label($"Мастерская   ·   {title}", 54, 37, 21, Gold, 506);
        }
        else
        {
            c.Label(title, 54, 11, 39, Paper, 330, title: true);
            c.Label(Position(battle.Room), 405, 20, 26, Gold, 170);
        }
        c.Label($"Такт {battle.Round} / {Battle.RoundLimit}", 1010, 20, 26, Gold, 175);
        if (testing) c.Label("Пробный бой", 1212, 20, 26, Teal, 183);
        else c.Button(Stage.Journal, "J   Журнал", false);

        if (previous is { } last)
        {
            var end = last.Result.Next;
            int dealt = last.Before.Enemies.Sum(e => e.Health) - end.Enemies.Sum(e => e.Health);
            int life = end.Life - last.Before.Life;
            c.Label($"Итог   {-dealt:+0;−0;0} врагам   ·   {life:+0;−0;0} вам",
                practice == null ? 785 : 738, practice == null ? 20 : 37, 23, Teal, 390, true);
        }
        else if (practice != null) c.Label($"С действия №{practice.Start + 1}   ·   Без сохранения", 738, 37, 22, Teal, 514, true);
        else c.Label("Ваш ход", 785, 18, 27, Teal, 360, true);

        Readiness(next ?? battle, next != null);
        Hero(hero.Class, HeroX, Floor, 304, seconds, still);
        ClassPortrait(hero.Class, new(19, 118, 94, 94), seconds, still);
        Panel(HeroX, 100, 322, 133);
        c.Label(hero.Name, HeroX, 101, 28, Paper, 294, true, true);
        Meter(HeroX, 132, 294, battle.Life, stats.Life, next?.Life);
        Meter(HeroX, 165, 294, battle.Mana, stats.Mana, next?.Mana, true);
        c.Label($"Барьер {battle.Barrier}   ·   {charge.Resource} {battle.Charge}/{charge.Limit}",
            HeroX, 199, 22, Teal, 302, true);
        Conditions(HeroX, battle.Wounds);
        var dangers = battle.Room.Hazards.Select(h => Dungeon.Describe(h).Name).ToList();
        if (battle.NextWave is { } wave) dangers.Add($"Волна · такт {wave}");
        if (battle.Prayer != Prayer.None && !battle.PrayerTriggered) dangers.Add($"Молитва «{Prayers.Name(battle.Prayer)}»");
        if (dangers.Count > 0)
        {
            Panel(HeroX, 545, 462, 31);
            c.Label(string.Join("   ·   ", dangers), HeroX, 549, 22, Coral, 445, true);
        }

        int panelWidth = battle.Enemies.Count == 3 ? 294 : 318;
        for (int i = 0; i < battle.Enemies.Count; i++)
        {
            var enemy = battle.Enemies[i];
            if (!enemy.Alive) continue;
            int x = Stage.EnemyX(i, battle.Enemies.Count);
            int? projected = next?.Enemies[i].Health;
            bool primary = board.Target == i && board.Action(selection).TargetsEnemy();
            string? impact = BattleOrders.ImpactAt(board.Choices[selection].Forecast, i);
            bool selected = primary || impact != null;
            int size = Size(enemy, battle.Enemies.Count);
            if (enemy.Enraged && !still && !c.ReduceFlashes)
                c.Light(x, Floor - size / 2, size * 2 / 3, Color.OrangeRed * (.6f + .2f * MathF.Sin(seconds * 4)));
            Enemy(enemy.Kind, enemy.Enraged, x, Floor, size, seconds, still);
            int top = enemy.Boss ? 100 : 112;
            Panel(x, top, panelWidth, 100, selected);
            string phase = enemy.Phase switch { 3 => "III", 2 => "II", _ => "I" };
            string name = $"{i + 1} · {enemy.Name}" + (enemy.Boss ? $"   ·   {phase}" : "");
            c.Label(name, x, top + 5, 28, selected ? Gold : Paper, panelWidth - 16, true, true);
            Meter(x, top + 40, panelWidth - 28, enemy.Health, enemy.MaxHealth, projected);
            int ready = Math.Min(100, enemy.Readiness * 100 / Initiative.Threshold);
            string detail = $"Инициатива {enemy.Initiative:0.##}   ·   Готовность {ready}%";
            if (enemy.Blocking) detail += "   ·   Блок";
            c.Label(detail, x, top + 72, 21, Muted, panelWidth - 18, true);
            if (impact != null)
            {
                Panel(x, 546, 276, 29, primary);
                c.Label(impact, x, 548, 22, primary ? Gold : Paper, 264, true);
            }
            else if (selected)
            {
                c.Gem(x, 567, 13, Ink);
                c.Gem(x, 567, 11, Gold);
                if (!primary) c.Gem(x, 567, 7, Ink);
            }
            string traits = enemy.Trait == Trait.None ? "" : Bestiary.TraitInfo(enemy.Trait).Name;
            if (enemy.Catalyst != Catalyst.None) traits = $"{traits}   {Bestiary.Aura(enemy.Catalyst).Name}".Trim();
            if (traits.Length > 0)
            {
                c.Fill(x - 137, top + 102, 274, 28, Ink * .95f);
                c.Label(traits, x, top + 103, 23, Gold, 269, true);
            }
            Conditions(x, enemy.Effects);
        }

        DrawActions(board, selection, testing, practice != null);
    }

    private Battle? _orderState;
    private string _order = "";

    private void Readiness(Battle battle, bool preview)
    {
        if (!ReferenceEquals(_orderState, battle))
        {
            _orderState = battle;
            var order = TurnOrder.Read(battle);
            string Actor(TurnOrder turn) => turn.Actor < 0 ? "Вы" : battle.Enemies[turn.Actor].Name;
            _order = battle.Over ? (battle.Won ? "Победа" : "Гибель") :
                string.Join("      ›      ", order.GroupBy(a => a.Delay).Select(group =>
                $"{string.Join(" + ", group.Select(Actor))}   {group.Key / (double)Initiative.Tick:0.###} т."));
        }
        c.Fill(0, 66, Stage.Width, 30, Ink * .88f);
        c.Label(battle.Over ? "Итог приёма" : preview ? "После приёма  ≈" : "Готовность  ≈", 29, 68, 22, Teal, 179);
        c.Label(_order, 222, 68, 22, Paper, 1184);
    }

    private void Panel(int x, int y, int width, int height, bool selected = false)
    {
        var r = new Rectangle(x - width / 2, y, width, height);
        c.Fill(r.X, r.Y, width, height, Ink * .92f);
        c.Frame(r, selected ? Gold : Brass);
    }

    private void Conditions(int x, Effects effects)
    {
        if (effects.Active.Count == 0) return;
        var status = effects.Active.GroupBy(e => e.Kind).Select(g =>
            $"{BattleOrders.EffectName(g.Key)} {g.Max(e => e.Turns)}");
        c.Fill(x - 149, 578, 298, 26, Ink * .92f);
        c.Label(string.Join("   ·   ", status), x, 579, 21, Coral, 288, true);
    }

    private void Meter(int x, int y, int width, int value, int max, int? after, bool mana = false)
    {
        int Pixels(int n) => Math.Clamp(n * width / Math.Max(1, max), 0, width);
        int start = x - width / 2;
        int now = Pixels(value), future = Pixels(after ?? value);
        c.Fill(start, y, width, 27, new Color(32, 24, 34));
        c.Fill(start, y, now, 27, mana ? new Color(28, 93, 164) : new Color(155, 32, 40));
        c.Fill(start, y, now, 3, Color.White * .18f);
        if (future != now)
        {
            int left = start + Math.Min(now, future), length = Math.Abs(now - future);
            c.Fill(left, y, length, 27, future > now ? new Color(29, 151, 110) : new Color(214, 113, 30));
            for (int j = 0; j < 27; j++)
                for (int i = (27 - j) % 10; i < length; i += 10)
                    c.Fill(left + i, y + j, Math.Min(4, length - i), 1, Ink * .6f);
        }
        string label = after != null && after != value ? $"{value} → {after}" : $"{value} / {max}";
        c.Frame(new Rectangle(start, y, width, 27), Brass);
        c.Label(label, x, y, 24, Paper, width - 8, true, true);
    }

    private void DrawActions(BattleOrders board, int selection, bool testing, bool practising)
    {
        var battle = board.Battle;
        var choices = board.Choices;
        var choice = choices[selection];
        c.Fill(0, 610, Stage.Width, 200, Ink);
        c.Fill(0, 610, Stage.Width, 2, Brass);
        c.Gem(720, 611, 7, Gold);
        for (int i = 0; i < choices.Count; i++)
        {
            var box = Stage.Skill(i, choices.Count);
            var order = board.Action(i);
            bool picked = i == selection;
            if (picked) c.Light(box.Center.X, box.Center.Y, 105, Gold * .7f);
            art.Skill(batch, order, box, choices[i].Blocked == null);
            c.Frame(box, picked ? Gold : Brass, picked ? 3 : 1);
            if (picked) c.Gem(box.Center.X, box.Top - 5, 7, Gold);
            c.Fill(box.X + 3, box.Y + 3, 21, 22, Ink);
            c.Label((i + 1).ToString(), box.X + 14, box.Y + 2, 22, Paper, 20, true);
            if (order.Kind == ActionKind.Flask)
                c.Label($"×{battle.Flasks}", box.Right - 37, box.Bottom - 29, 25, Paper, 36, title: true);
        }
        c.Label(choice.Name, 583, 628, 35, Gold, 575, title: true);
        c.Label(choice.Blocked ?? choice.Detail, 584, 675, 25, choice.Blocked == null ? Paper : Coral, 574);
        c.Paragraph(choice.Hint, 584, 704, 574, 20, Muted, 44);
        c.Button(Stage.Apply, "Применить", choice.Blocked == null);
        c.Fill(40, 751, 1356, 1, Brass * .7f);
        string target = battle.Provoker is { } id ? $"Провокация · {battle.Enemies[id].Name}" : "← →   Цель";
        c.Label(c.Hints($"↑ ↓   Приём      {target}      Enter   Ход"),
            43, 765, 23, battle.Provoker != null ? Coral : Muted, 451);
        if (!testing) c.Button(Inspect, "I   Осмотр", false);
        c.Button(ToMenu, testing ? "Esc   Сброс" : practising ? "Esc   К разбору" : "Esc   Меню", false);
        if (battle.CanEmpower(board.Hero)) c.Button(Stage.Empower, "F   Усиление", board.Action(selection).Kind == ActionKind.Empower);
        if (battle.CanInterrupt(board.Target)) c.Button(Stage.Interrupt, "X   Срыв", board.Action(selection).Kind == ActionKind.Interrupt);
    }
}
