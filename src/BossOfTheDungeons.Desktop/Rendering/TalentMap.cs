using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

// Position and hit testing share one transform, including the labels beneath the nodes.
internal static class TalentMap
{
    public static Rectangle Bounds => new(698, 64, 708, 306);
    public static Rectangle Previous => new(708, 71, 48, 42);
    public static Rectangle Next => new(1348, 71, 48, 42);
    public static Rectangle Shrink => new(708, 329, 48, 36);
    public static Rectangle Expand => new(1348, 329, 48, 36);
    public static Rectangle LeftLink => new(765, 329, 282, 36);
    public static Rectangle RightLink => new(1057, 329, 282, 36);

    public static Rectangle Overview => new(72, 23, 140, 47);
    public static Rectangle Crossings => new(222, 23, 192, 47);
    public static Rectangle ShowAvailable => new(424, 23, 192, 47);
    public static Rectangle Available => Stage.Adjust;
    public static Rectangle Home => new(700, 727, 277, 48);
    public static Rectangle Search => new(990, 727, 170, 48);

    public static Rectangle Match(int row) => new(729, 258 + row * 60, 646, 54);

    public static void DrawSearch(Canvas c, Journey game, TalentFilter filter)
    {
        c.Fill(0, 0, Stage.Width, Stage.Height, Ink * .37f);
        c.Fill(0, 0, 665, Stage.Height, Ink * .89f);
        c.Fill(664, 0, 1, Stage.Height, Brass);
        c.Label(game.Title, 75, 80, 46, Paper, 538, title: true);
        c.Fill(78, 154, 532, 1, Brass);
        c.Gem(78, 154, 5, Gold);
        c.Gem(610, 154, 5, Gold);
        if (filter.Matches.Length != 0)
        {
            var match = game.Choices[game.Selected];
            var area = Talents.AreaOf(game.CurrentBranch);
            c.Label($"{area.Name}   ·   {game.CurrentBranch.Name}", 78, 209, 24, Muted, 532);
            c.Label(match.Name, 75, 249, 40, Gold, 532, title: true);
            c.Paragraph(match.Detail, 78, 322, 532, 25, Paper, 289);
            if (match.Blocked != null) c.Label(match.Blocked, 78, 632, 25, Coral, 532);
            c.Label(c.Hints("↑ ↓   Выбор      PgUp / PgDn   Листать список"), 78, 736, 23, Muted, 532);
        }
        else
        {
            c.Paragraph("Введите «броня», чтобы найти талант или целую группу. Переключите фильтр, чтобы оставить только открытые узлы.",
                78, 209, 532, 26, Paper, 243);
        }
        c.Fill(698, 64, 708, 643, Ink * .95f);
        c.Frame(new(698, 64, 708, 643), Brass);
        c.Label(filter.AvailableOnly ? "Доступные таланты" : "Поиск талантов", 1052, 87, 32, Gold, 650, true, true);
        c.Label(filter.AvailableOnly && game.Run!.Hero.Points == 0 ? "На следующем уровне можно взять один из этих талантов." :
            "Введите часть названия таланта или группы.", 1052, 134, 23, Paper, 650, true);
        c.Fill(730, 169, 645, 54, Ink);
        c.Frame(new(730, 169, 645, 54), Teal);
        c.Label(filter.Draft, 745, 181, 26, Paper, 615);
        c.Label(c.Hints("Ctrl+V   Вставить        Ctrl+A   Заменить всё"), 1052, 227, 20, Muted, 645, true);
        if (filter.Matches.Length > 0)
        {
            for (int i = 0; i < filter.Visible; i++)
            {
                int index = filter.First + i;
                int member = filter.Matches[index];
                var row = Match(i);
                bool selected = filter.Position == index;
                var branch = Talents.Branches[member / Talents.Branches[0].Nodes.Length];
                if (selected)
                {
                    c.Fill(row.X, row.Y, row.Width, row.Height, new Color(60, 42, 32));
                    c.Frame(row, Brass);
                }
                c.Label(game.Choices[member].Name, row.X + 16, row.Y + 12, 25, selected ? Gold : Paper, 296);
                c.Label(branch.Name, row.X + 329, row.Y + 14, 22, Muted, 307);
            }
            c.Label($"{filter.Position + 1} / {filter.Matches.Length}   ↑ ↓   Выбор", 1052, 578, 24, Muted, 645, true);
            c.Button(Stage.Accept, "Показать на карте", true);
        }
        else if (!string.IsNullOrWhiteSpace(filter.Draft.Trim('│')))
            c.Label("Ничего не найдено.", 1052, 356, 26, Coral, 635, true);
        c.Button(Available, filter.AvailableOnly ? "Tab   Все таланты" : "Tab   Только доступные", filter.AvailableOnly);
        c.Button(Stage.Back, "Esc   Назад", false);
    }

    public static Rectangle Tile(int index, int zoom)
    {
        int column = index < 2 ? index : 1 + index / 2;
        int x = 1052 + (column * 150 - 225) * zoom / 100;
        int y = 213 + (index < 2 ? 0 : index % 2 == 0 ? -50 : 50) * zoom / 100;
        int halfWidth = 64 * zoom / 100;
        return new(x - halfWidth, y - 25 * zoom / 100, halfWidth * 2, 70 * zoom / 100);
    }

    public static void Draw(Canvas c, Journey game)
    {
        var hero = game.Run!.Hero;
        var branch = Talents.Branches[game.BranchIndex];
        int zoom = game.TalentZoom;
        int selection = game.Selected % branch.Nodes.Length;
        var routes = Talents.Routes(branch.Nodes[selection], hero.Learned);
        int Step(Talent id)
        {
            foreach (var route in routes)
            {
                int index = route.IndexOf(id);
                if (index >= 0) return index + 1;
            }
            return 0;
        }

        var box = Bounds;
        c.Fill(box.X, box.Y, box.Width, box.Height, Ink * .91f);
        c.Frame(box, Brass);
        c.Label($"{game.BranchIndex + 1} / {Talents.Branches.Length}   ·   {branch.Name}", 1052, 77, 28, Gold, 564, true, true);
        c.Button(Previous, "←", false);
        c.Button(Next, "→", false);
        c.Button(Shrink, "−", false);
        c.Button(Expand, "+", false);
        c.Label(c.Hints("← →  ветвь   +/−  масштаб") + $" {zoom}%", 874, 124, 19, Muted, 307, true);

        var neighbours = Talents.Neighbours(branch);
        var hint = TalentPreview.NeighbourHint(hero, branch);
        c.Label(hint.First, 874, 270, 20, Muted, 310, true);
        c.Label(hint.Second, 874, 292, 20, Muted, 310, true);
        Link(LeftLink, "Q", neighbours[0]);
        Link(RightLink, "E", neighbours[1]);

        void Link(Rectangle rect, string key, TalentBranch next)
        {
            bool shortcut = TalentPreview.CanSkipRoot(hero, next);
            bool leadsHere = Step(next.Keystone) > 0 || Step(next.OtherKeystone) > 0;
            var tone = shortcut ? Teal : leadsHere ? Gold : Paper;
            c.Fill(rect.X, rect.Y, rect.Width, rect.Height, shortcut ? new Color(14, 53, 56) : Ink);
            c.Frame(rect, tone * .7f);
            c.Label(c.Hints(key), rect.X + 20, rect.Y + 6, 21, tone, 27, true, true);
            c.Fill(rect.X + 39, rect.Y + 6, 1, 24, tone * .5f);
            c.Label(next.Name, rect.X + 49, rect.Y + 6, 21, tone, rect.Width - 56);
        }

        Point Centre(int i)
        {
            var tile = Tile(i, zoom);
            return new(tile.Center.X, tile.Y + 20 * zoom / 100);
        }

        // Draw the route after the inactive links so crossing lines never obscure the choice.
        foreach (bool highlighted in new[] { false, true })
            for (int i = 0; i < branch.Nodes.Length; i++)
            {
                var node = branch.Nodes[i];
                foreach (var parent in Talents.Rule(node).Parents)
                {
                    int from = branch.Nodes.IndexOf(parent);
                    if (from < 0) continue;
                    bool route = (hero.Has(parent) || Step(parent) > 0) && (hero.Has(node) || Step(node) > 0);
                    if (route != highlighted) continue;
                    c.Line(Centre(from).ToVector2(), Centre(i).ToVector2(),
                        route ? 4 : 2, !route ? Brass * .55f : hero.Has(node) ? Teal : Gold);
                }
            }

        if (!hero.Has(branch.Root))
            foreach (var source in Talents.Rule(branch.Junction).Parents)
            {
                if (source == branch.Root || !hero.Has(source)) continue;
                var entry = Centre(1);
                c.Label($"Переход · {Talents.Describe(source).Name}", (entry.X + 708) / 2, 151, 19, Teal, entry.X - 730, true);
                c.Line(new(entry.X, 162), entry.ToVector2(), 3, Teal);
                c.Gem(entry.X, 162, 5, Teal);
                break;
            }

        for (int i = 0; i < branch.Nodes.Length; i++)
        {
            var id = branch.Nodes[i];
            int step = Step(id);
            bool excluded = Talents.Rule(id).Excludes is { } other && hero.Has(other);
            bool active = selection == i;
            var tone = hero.Has(id) ? Teal : excluded ? Coral : step > 0 ? Gold :
                Talents.CanReach(id, hero.Learned) ? Paper : Muted * .7f;
            var pt = Centre(i);
            int radius = 19 * zoom / 100;
            if (active)
            {
                c.Light(pt.X, pt.Y, 68, Gold * .7f);
                c.Gem(pt.X, pt.Y, radius + 5, Gold);
                c.Gem(pt.X, pt.Y, radius + 3, Ink);
            }
            c.Gem(pt.X, pt.Y, radius, tone);
            c.Gem(pt.X, pt.Y, radius - 2, active ? new Color(82, 50, 23) : Ink);
            string mark = hero.Has(id) ? "✓" : excluded ? "×" : step > 0 ? step.ToString() : "·";
            c.Label(mark, pt.X, pt.Y - 10 * zoom / 100, 19 * zoom / 100, tone, radius + 2, true);
            c.Label(Talents.Describe(id).Name, pt.X, pt.Y + radius + 6, 18 * zoom / 100, active ? Gold : tone,
                Tile(i, zoom).Width, true);
        }
    }
}
