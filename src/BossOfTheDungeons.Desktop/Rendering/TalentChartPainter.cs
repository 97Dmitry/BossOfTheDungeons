using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class TalentChartPainter(BattlePainter actors, Canvas c)
{
    public static Rectangle Reset => new(475, 20, 162, 46);
    public static Rectangle Shrink => new(650, 20, 48, 46);
    public static Rectangle Expand => new(788, 20, 48, 46);
    public static Rectangle Home => new(862, 20, 207, 46);
    public static Rectangle Search => new(1080, 20, 131, 46);
    public static Rectangle Available => new(1222, 20, 196, 46);
    public static Rectangle Row(int index) => new(1077, 161 + 34 * index, 326, 32);
    public static Rectangle Link(int index) => new(1077, 531 + 37 * index, 326, 34);
    public static Rectangle Accept => new(1062, 724, 208, 54);
    public static Rectangle Cancel => new(1280, 724, 138, 54);

    public void Draw(Journey game, TalentOverview chart, float time, bool still)
    {
        var hero = game.Run!.Hero;
        var branch = game.CurrentBranch;
        var links = Talents.Neighbours(branch);
        var goal = chart.Link < 0 ? branch.Nodes[game.BranchRow] : links[chart.Link].Junction;
        var routes = Talents.Routes(goal, hero.Learned);
        var bounds = TalentOverview.Bounds;
        c.Fill(bounds.X, bounds.Y, bounds.Width, bounds.Height, Ink * .93f);

        foreach (var area in Talents.Areas) Compass(chart, area);
        foreach (var group in Talents.Branches)
            Connection(chart, group, Talents.Neighbours(group)[1], Brass * .93f);
        for (int i = 0; i < links.Length; i++)
        {
            bool open = TalentPreview.CanSkipRoot(hero, links[i]);
            Color tone = chart.Link == i ? Paper : open ? Teal : Gold;
            if (i < 2) Connection(chart, branch, links[i], tone, 3);
            else Crossing(chart, branch, links[i], tone);
        }

        foreach (var area in Talents.Areas)
        {
            var accent = Accent(area);
            var start = Talents.Start(area.Class);
            foreach (var group in area.Branches)
                DrawBranch(chart, group, hero, accent, group == branch, group == start, goal, routes);
            var heading = chart.Heading(area);
            if (!heading.Intersects(bounds)) continue;
            bool current = area == Talents.AreaOf(branch);
            c.Fill(heading.X, heading.Y, heading.Width, heading.Height, current ? new(52, 37, 29) : Ink);
            c.Frame(heading, current ? Gold : accent * .65f);
            actors.ClassPortrait(area.Class, new(heading.X + 5, heading.Y + 4, 38, 38), time, still);
            c.Label(Archetypes.For(area.Class).Name, heading.X + 52, heading.Y + 1, 21,
                current ? Gold : accent, 161, title: true);
            c.Label(area.Name, heading.X + 52, heading.Y + 23, 18, Paper, 161);
            if (area.Class == hero.Class) c.Gem(heading.Right, heading.Center.Y, 6, Gold);
        }
        for (int i = 0; i < links.Length; i++)
        {
            var tone = chart.Link == i ? Paper : TalentPreview.CanSkipRoot(hero, links[i]) ? Teal : Gold;
            var mark = chart.Marker(links[i]);
            c.Gem(mark.X, mark.Y, 13, tone);
            c.Gem(mark.X, mark.Y, 11, Ink);
            c.Label((i + 1).ToString(), mark.X, mark.Y - 9, 17, tone, 16, true, true);
        }
        if (chart.Pointer is { } cursor && chart.Hit(cursor, branch) is { } target)
        {
            int x = Math.Clamp(cursor.X + 12, bounds.X + 4, bounds.Right - 295);
            int y = cursor.Y < bounds.Bottom - 83 ? cursor.Y + 16 : cursor.Y - 82;
            var group = Talents.Branches.First(b => b.Nodes.Contains(target));
            c.Fill(x, y, 291, 62, Ink);
            c.Frame(new(x, y, 291, 62), Gold);
            c.Label(group.Name, x + 12, y + 6, 20, Muted, 267);
            c.Label(Talents.Describe(target).Name, x + 12, y + 28, 23, Gold, 267, title: true);
        }
        // The fixed panels also mask the part of the world outside the viewport.
        c.Fill(0, 0, Stage.Width, bounds.Top, Ink);
        c.Fill(0, bounds.Bottom, Stage.Width, Stage.Height - bounds.Bottom, Ink);
        c.Fill(0, bounds.Top, bounds.Left, bounds.Height, Ink);
        c.Fill(bounds.Right, bounds.Top, Stage.Width - bounds.Right, bounds.Height, Ink);
        c.Frame(bounds, Brass);
        Banner(game, chart);
        Details(game, chart);
    }

    private void Banner(Journey game, TalentOverview chart)
    {
        c.Label("Карта талантов", 25, 16, 38, Gold, 298, title: true);
        c.Label($"Узлов {game.Choices.Count}", 345, 16, 23, Muted, 123);
        c.Label($"Очков {game.Run!.Hero.Points}", 345, 42, 23, Paper, 123);
        c.Button(Reset, "0   Вся карта", false);
        c.Button(Shrink, "−", false);
        c.Button(Expand, "+", false);
        c.Label($"{chart.Scale * 100:0}%", 743, 28, 24, Paper, 79, true);
        c.Button(Home, "Home   К классу", false);
        c.Button(Search, "F   Поиск", false);
        c.Button(Available, "V   Доступные", false);

        c.Label(c.Hints("← →   Группа       ↑ ↓   Узел или переход"), 29, 711, 22, Paper, 375);
        c.Label(c.Hints("PgUp / PgDn   Класс"), 434, 711, 22, Paper, 200);
        c.Label(c.Hints(chart.Scale > 1 ? "+/−   Масштаб     Тяните карту мышью" :
            "+/−   Масштаб     Колесо над узлом"), 674, 711, 22, Paper, 367);
        Legend(40, "Доступно", Paper);
        Legend(224, "Изучено", Teal);
        Legend(394, "Путь к цели", Gold);
        Legend(623, "Исключено", Coral);
        Legend(845, "Нужно открыть", Muted * .7f);
        c.Button(Accept, chart.Link < 0 ? "Enter   К узлу" : "Enter   Перейти", true);
        c.Button(Cancel, "Esc   Назад", false);

        void Legend(int x, string text, Color accent)
        {
            c.Gem(x, 772, 7, accent);
            c.Label(text, x + 16, 758, 22, Muted, 180);
        }
    }

    private void Details(Journey game, TalentOverview chart)
    {
        var branch = game.CurrentBranch;
        var area = Talents.AreaOf(branch);
        var hero = game.Run!.Hero;
        c.Frame(new(1062, 86, 356, 608), Brass);
        c.Label(area.Name, 1086, 95, 20, Accent(area), 316);
        c.Label(branch.Name, 1085, 120, 27, Gold, 318, title: true);
        for (int i = 0; i < branch.Nodes.Length; i++)
        {
            var id = branch.Nodes[i];
            var rect = Row(i);
            bool active = i == game.BranchRow && chart.Link < 0;
            bool learned = hero.Has(id);
            bool locked = Talents.Rule(id).Excludes is { } other && hero.Has(other);
            int cost = Talents.ShortestPath(id, hero.Learned).Length;
            var tone = learned ? Teal : locked ? Coral : cost == 1 ? Paper : Muted;
            if (active) Highlight(rect);
            c.Label(learned ? "✓" : locked ? "×" : cost.ToString(), rect.X + 17, rect.Y + 3, 22, tone, 25, true);
            c.Label(Talents.Describe(id).Name, rect.X + 36, rect.Y + 3, 22, active ? Gold : tone, 280);
        }
        c.Fill(1080, 375, 320, 1, Brass);
        var links = Talents.Neighbours(branch);
        var target = chart.Link >= 0 ? links[chart.Link].Junction : branch.Nodes[game.BranchRow];
        var price = game.Choices[Growth.FirstNode(chart.Link >= 0 ? links[chart.Link] : branch) +
            (chart.Link >= 0 ? 1 : game.BranchRow)].Blocked ?? "Цена · 1 очко.";
        var title = chart.Link >= 0 ? $"{Talents.Describe(target).Name} · {price}" : price;
        c.Label(title, 1085, 382, 21, Gold, 315);
        c.Paragraph(Talents.Describe(target).Effect, 1085, 411, 315, 20, Paper, 81);
        c.Label("Переходы", 1085, 497, 23, Gold, 315, title: true);
        for (int i = 0; i < links.Length; i++)
        {
            var neighbour = links[i];
            var rect = Link(i);
            if (chart.Link == i) Highlight(rect);
            bool open = TalentPreview.CanSkipRoot(hero, neighbour);
            var tint = chart.Link == i ? Gold : open ? Teal : Paper;
            c.Label((i + 1).ToString(), rect.X + 17, rect.Y + 4, 21, tint, 25, true);
            c.Label(neighbour.Name, rect.X + 36, rect.Y + 4, 21, tint, open ? 207 : 280);
            if (open) c.Label("с узла 2", rect.Right - 74, rect.Y + 5, 19, Teal, 69);
        }
    }

    private void Highlight(Rectangle row)
    {
        c.Fill(row.Left, row.Top, row.Width, row.Height, new(60, 42, 32));
        c.Frame(row, Brass);
        c.Gem(row.Left, row.Center.Y, 5, Gold);
    }
}
