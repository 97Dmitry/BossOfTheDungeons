using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Heroes;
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
        var path = Talents.ShortestPath(branch.Nodes[selection], hero.Learned);
        var box = Bounds;
        c.Fill(box.X, box.Y, box.Width, box.Height, Ink * .91f);
        c.Frame(box, Brass);
        c.Label($"{game.BranchIndex + 1} / {Talents.Branches.Length}   ·   {branch.Name}", 1052, 77, 28, Gold, 564, true, true);
        c.Button(Previous, "←", false);
        c.Button(Next, "→", false);
        c.Button(Shrink, "−", false);
        c.Button(Expand, "+", false);
        c.Label(c.Hints("← →  ветвь      +/−  масштаб") + $"  {zoom}%", 1052, 330, 22, Muted, 510, true);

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
                    bool route = (hero.Has(parent) || path.Contains(parent)) && (hero.Has(node) || path.Contains(node));
                    if (route != highlighted) continue;
                    c.Line(Centre(branch.Nodes.IndexOf(parent)).ToVector2(), Centre(i).ToVector2(),
                        route ? 4 : 2, !route ? Brass * .55f : hero.Has(node) ? Teal : Gold);
                }
            }

        for (int i = 0; i < branch.Nodes.Length; i++)
        {
            var id = branch.Nodes[i];
            int step = path.IndexOf(id) + 1;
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
