using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Desktop.Play;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering;

internal static class DesignerLayout
{
    public const int SceneHeight = 337, Divider = 857;
    public static Rectangle Undo => new(436, 18, 72, 49);
    public static Rectangle Redo => new(515, 18, 72, 49);
    public static Rectangle Reload => new(597, 18, 148, 49);
    public static Rectangle Save => new(755, 18, 226, 49);
    public static Rectangle PlayTrial => new(991, 18, 213, 49);
    public static Rectangle Back => new(1214, 18, 201, 49);
    public const int TabCount = 6;
    public static Rectangle Tab(int i) => new(876 + 91 * i, 101, 87, 45);
    public static Rectangle TalentCard(int column, int index, int count) =>
        new(28 + column * 281, 391 + (index * 2 - count + 1) * 47, 237, 78);
    public static IEnumerable<(TalentSource Node, Rectangle Box)> TalentCards(HallDesigner desk)
    {
        if (desk.EditingGroups && desk.SelectedGroup is { } group)
        {
            int index = 0;
            foreach (var member in desk.Tree.Nodes.Where(n => n.Group == group.Id).Take(12))
            {
                yield return (member, TalentCard(index % 3, index / 3, 4));
                index++;
            }
            yield break;
        }
        if (desk.SelectedTalent is not { } node) yield break;
        yield return (node, TalentCard(1, 0, 1));
        for (int i = 0; i < node.Parents.Length; i++)
            yield return (desk.Tree.Find(node.Parents[i]), TalentCard(0, i, node.Parents.Length));
        var children = desk.Tree.ChildrenOf(node.Id).Take(4).ToArray();
        for (int i = 0; i < children.Length; i++)
            yield return (children[i], TalentCard(2, i, children.Length));
    }

    public static Rectangle Row(int index, int count)
    {
        int spacing = Math.Min(52, 468 / count);
        return new(878, 161 + spacing * index, 538, spacing - 5);
    }

    public static Rectangle Arrow(Rectangle row, int direction) =>
        new(direction < 0 ? row.Left + 175 : row.Right - 43, row.Y, 42, row.Height);

    public static Rectangle Enemy(int index, int count) =>
        new(600 + (index * 2 - count + 1) * 81 - 80, 107, 159, 217);
    public static Rectangle Prev => new(29, 352, 49, 42);
    public static Rectangle Next => new(209, 352, 49, 42);
    public static Rectangle Map => new(276, 352, 189, 42);
    public static Rectangle NewExit => new(481, 352, 161, 42);
    public static Rectangle NewHall => new(656, 352, 167, 42);
    public static Rectangle Source => new(31, 503, 222, 113);
    private static int Offset(int index, int count) => 559 + (index * 2 - count + 1) * 39;
    public static Rectangle Door(int i, int n) => new(311, Offset(i, n) - 33, 263, 66);
    public static Rectangle Link(int i, int n) => new(575, Offset(i, n) - 30, 52, 60);
    public static Rectangle Target(int i, int n) => new(627, Offset(i, n) - 33, 197, 66);

    public static Rectangle Accept => new(737, 505, 341, 53);
    public static Rectangle Cancel => new(362, 505, 341, 53);
    public static Rectangle Dismiss => new(1166, 50, 203, 54);
    public static Rectangle End => new(70, 692, 244, 55);
    public static Rectangle PreviousPage => new(850, 692, 63, 55);
    public static Rectangle NextPage => new(1080, 692, 63, 55);
    public const int Capacity = 24;
    public static int Columns(int count) => count <= 8 ? 2 : count <= 15 ? 3 : 4;
    public static Rectangle Option(int index, int count)
    {
        int columns = Columns(count);
        int width = 1316 / columns;
        int rows = (Math.Min(count, Capacity) + columns - 1) / columns;
        int height = Math.Min(118, 534 / rows);
        int top = 402 - rows * height / 2;
        return new(69 + index % columns * width, top + index / columns * height, width - 14, height - 11);
    }

    // Breadth-first layers keep siblings together. Very deep, very wide or
    // incomplete drafts use a bounded grid so every hall remains reachable.
    public static Rectangle[] Nodes(WorkshopSource source)
    {
        var halls = source.Halls;
        var depth = new Dictionary<string, int> { [source.Start] = 0 };
        var pending = new Queue<string>();
        pending.Enqueue(source.Start);
        while (pending.TryDequeue(out var id))
            foreach (var door in halls.Single(h => h.Id == id).Exits)
                if (door.Target is { } target && depth.TryAdd(target, depth[id] + 1)) pending.Enqueue(target);

        var groups = Enumerable.Range(0, halls.Length)
            .GroupBy(i => depth.GetValueOrDefault(halls[i].Id, int.MaxValue))
            .OrderBy(g => g.Key).Select(g => g.ToArray()).ToArray();
        if (groups.Length > 6 || groups.Any(g => g.Length > 7))
            groups = [.. Enumerable.Range(0, halls.Length).Chunk(6)];
        int width = Math.Min(412, 1320 / groups.Length);
        int height = Math.Min(124, 540 / groups.Max(g => g.Length));
        var result = new Rectangle[halls.Length];
        for (int col = 0; col < groups.Length; col++)
            for (int row = 0; row < groups[col].Length; row++)
            {
                int x = 720 - width * groups.Length / 2 + width * col;
                int y = 401 - height * groups[col].Length / 2 + height * row;
                result[groups[col][row]] = new Rectangle(x + 24, y + 9, width - 48, height - 18);
            }
        return result;
    }
}
