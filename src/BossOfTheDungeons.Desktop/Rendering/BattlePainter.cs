using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed class BattlePainter(SpriteBatch batch, Illustrations art, Canvas c)
{
    private const int HeroX = 288, Floor = 544;

    public void Draw(Journey game, float impact)
    {
        var run = game.Run!;
        var battle = run.Battle!;
        var stats = game.Combat!.Stats;
        var next = game.Preview?.Next;
        var hero = run.Hero;
        var charge = Rhythm.For(hero.Class);
        c.Fill(0, 0, Stage.Width, 66, Ink * .95f);
        c.Fill(0, 65, Stage.Width, 1, Gold);
        c.Gem(31, 33, 7, Gold);
        c.Label(game.Title, 54, 11, 39, Paper, 330, title: true);
        c.Label($"Этаж {run.DisplayDepth} / {Dungeon.CampaignDepth}", 405, 20, 26, Gold, 170);
        c.Label($"Такт {battle.Round} / {Battle.RoundLimit}", 1010, 20, 26, Gold, 175);
        c.Button(Stage.Journal, "J   Журнал", false);

        if (game.LastTurn is { } last)
        {
            var end = last.Result.Next;
            int dealt = last.Before.Enemies.Sum(e => e.Health) - end.Enemies.Sum(e => e.Health);
            int life = end.Life - last.Before.Life;
            c.Label($"Итог   {-dealt:+0;−0;0} врагам   ·   {life:+0;−0;0} вам", 785, 20, 23, Teal, 390, true);
        }
        else c.Label("Ваш ход", 785, 18, 27, Teal, 360, true);

        art.Hero(batch, hero.Class, HeroX, Floor, 304);
        Panel(HeroX, 92, 322, 138);
        c.Label(hero.Name, HeroX, 95, 29, Paper, 294, true, true);
        Meter(HeroX, 132, 294, battle.Life, stats.Life, next?.Life);
        Meter(HeroX, 165, 294, battle.Mana, stats.Mana, next?.Mana, true);
        c.Label($"Барьер {battle.Barrier}   ·   {charge.Resource} {battle.Charge}/{charge.Limit}",
            HeroX, 199, 22, Teal, 302, true);
        Conditions(HeroX, battle.Wounds);
        if (battle.Room.Hazards.Count > 0)
        {
            string hazards = string.Join("   ·   ", battle.Room.Hazards.Select(h => Dungeon.Describe(h).Name));
            Panel(600, 552, 300, 35);
            c.Label(hazards, 600, 558, 22, Coral, 280, true);
        }

        for (int i = 0; i < battle.Enemies.Count; i++)
        {
            var enemy = battle.Enemies[i];
            if (!enemy.Alive) continue;
            int x = Stage.EnemyX(i, battle.Enemies.Count);
            int? projected = next?.Enemies[i].Health;
            bool primary = game.Target == i && game.Action!.Value.TargetsEnemy();
            bool affected = projected < enemy.Health;
            bool selected = primary || affected;
            int size = enemy.Boss ? 370 : enemy.Kind == EnemyKind.Viper ? 241 : 289;
            art.Enemy(batch, enemy, x, Floor, size);
            int top = enemy.Boss ? 84 : 130;
            Panel(x, top, 318, 100, selected);
            string name = enemy.Boss ? $"{enemy.Name}   ·   {(enemy.Enraged ? "II" : "I")}" : enemy.Name;
            c.Label(name, x, top + 5, 28, selected ? Gold : Paper, 301, true, true);
            Meter(x, top + 40, 290, enemy.Health, enemy.MaxHealth, projected);
            int ready = Math.Min(100, enemy.Readiness * 100 / Initiative.Threshold);
            string detail = $"Инициатива {enemy.Initiative:0.##}   ·   Готовность {ready}%";
            if (enemy.Blocking) detail += "   ·   Блок";
            c.Label(detail, x, top + 72, 21, Muted, 300, true);
            if (selected)
            {
                c.Gem(x, 567, 13, Ink);
                c.Gem(x, 567, 11, Gold);
                if (!primary) c.Gem(x, 567, 7, Ink);
            }
            if (enemy.Trait != Trait.None)
            {
                c.Fill(x - 137, top + 102, 274, 28, Ink * .95f);
                c.Label(Bestiary.TraitInfo(enemy.Trait).Name, x, top + 103, 23, Gold, 269, true);
            }
            Conditions(x, enemy.Effects);
        }

        if (impact is >= 0 and < 1 && game.LastTurn is { } turn)
            Impact.Draw(c, turn, impact, HeroX);

        DrawActions(game, battle);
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
            $"{Journey.EffectName(g.Key)} {g.Max(e => e.Turns)}");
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

    private void DrawActions(Journey game, Battle battle)
    {
        var choices = game.Choices;
        var choice = choices[game.Selected];
        c.Fill(0, 610, Stage.Width, 200, Ink);
        c.Fill(0, 610, Stage.Width, 2, Brass);
        c.Gem(720, 611, 7, Gold);
        for (int i = 0; i < choices.Count; i++)
        {
            var box = Stage.Skill(i, choices.Count);
            var order = ((Decision.Act)choices[i].Order!).Command;
            bool picked = i == game.Selected;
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
        c.Label(choice.Hint, 584, 710, 22, Muted, 574);
        c.Button(Stage.Apply, "Применить", choice.Blocked == null);
        c.Fill(40, 751, 1356, 1, Brass * .7f);
        string target = battle.Provoker is { } id ? $"Провокация · {battle.Enemies[id].Name}" : "← →   Цель";
        c.Label($"↑ ↓   Приём       {target}       Enter   Применить       J   Журнал       Esc   Выход",
            43, 765, 23, battle.Provoker != null ? Coral : Muted, 884);
        if (battle.CanEmpower(game.Run!.Hero)) c.Button(Stage.Empower, "F   Усиление", game.Action?.Kind == ActionKind.Empower);
        if (battle.CanInterrupt(game.Target)) c.Button(Stage.Interrupt, "X   Срыв", game.Action?.Kind == ActionKind.Interrupt);
    }
}
