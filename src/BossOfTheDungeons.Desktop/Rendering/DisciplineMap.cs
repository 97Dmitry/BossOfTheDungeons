using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

// Rows use the same order as the list. The last two choices share a parent.
internal static class DisciplineMap
{
    private const int Columns = 5;

    public static bool Visible(Journey game) => game.Screen == Screen.Path &&
        game.Run?.Hero.Path is { } path && PathTalents.Branches(path).Any(b => b.HasFork);

    public static Rectangle Tile(int index)
    {
        int row = index / Columns, column = index % Columns;
        int offset = column switch { 3 => -19, 4 => 19, _ => 0 };
        return new(710 + Math.Min(column, 3) * 176, 102 + row * 102 + offset, 155, 33);
    }

    public static int Shift(int index, int delta, int count) =>
        index == count ? 0 : (index + delta * Columns + count) % count;

    public static void Draw(Canvas c, Journey game, Character hero)
    {
        var box = TalentMap.Bounds;
        c.Fill(box.X, box.Y, box.Width, box.Height, Ink * .95f);
        c.Frame(box, Brass);
        var branches = PathTalents.Branches(hero.Path);
        int index = 0;
        foreach (var branch in branches)
        {
            int start = index;
            bool selected = game.Selected >= start && game.Selected < start + branch.Nodes.Length;
            var first = Tile(start);
            c.Label(branch.Name, first.Left, first.Top - 32, 21, selected ? Gold : Muted, 488, title: true);
            for (int i = 0; i < branch.Nodes.Length; i++, index++)
            {
                var cell = Tile(index);
                var id = branch.Nodes[i];
                var parent = PathTalents.Parent(hero.Path, id);
                bool learned = hero.Has(id);
                var other = PathTalents.Excludes(id);
                bool locked = other != Discipline.None && hero.Has(other);
                bool current = index == game.Selected;
                Color ink = learned ? Teal : locked ? Coral : game.Choices[index].Blocked == null ? Paper : Muted;
                if (parent != Discipline.None)
                {
                    var from = Tile(start + branch.Nodes.IndexOf(parent));
                    c.Line(new(from.Right, from.Center.Y), new(cell.Left, cell.Center.Y), 2,
                        learned ? Teal : current ? Gold : Brass);
                }
                c.Fill(cell.X, cell.Y, cell.Width, cell.Height, current ? new Color(60, 42, 32) : Ink);
                c.Frame(cell, current ? Gold : ink * .55f, current ? 2 : 1);
                string mark = learned ? "✓ " : locked ? "× " : "";
                c.Label(mark + game.Choices[index].Name, cell.Center.X, cell.Y + 5, 20, current ? Gold : ink,
                    cell.Width - 9, true);
            }
        }
    }
}
