using System.Collections.Immutable;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class TalentChartPainter
{
    private static Color Accent(TalentArea area) => area.Class switch
    {
        CharacterClassEnum.Warrior => new(249, 159, 119),
        CharacterClassEnum.Shadow => new(167, 224, 138),
        CharacterClassEnum.Mage => new(130, 205, 255),
        CharacterClassEnum.ShadowMage => new(194, 154, 255),
        CharacterClassEnum.Thief => new(238, 151, 199),
        CharacterClassEnum.Paladin => Gold,
        CharacterClassEnum.Ranger => Teal,
        _ => new(225, 180, 139)
    };

    private void Compass(TalentOverview chart, TalentArea area)
    {
        var centre = chart.Area(area);
        var tint = Accent(area);
        float radius = 111 * chart.Scale;
        c.Light((int)centre.X, (int)centre.Y, (int)(1.46f * radius), tint * .23f);
        var previous = centre + new Vector2(radius, 0);
        for (int i = 1; i <= 64; i++)
        {
            float angle = i * MathHelper.TwoPi / 64;
            var arm = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            var next = centre + arm;
            c.Line(previous, next, 1, tint * .24f);
            if (i % 8 == 0) c.Line(centre, next, 1, tint * .24f);
            else c.Line(next, next - arm * .034f, 1, tint * .35f);
            previous = next;
        }
    }

    private void Connection(TalentOverview chart, TalentBranch from, TalentBranch to, Color tone, int width = 2)
    {
        var start = chart.Group(from);
        var end = chart.Group(to);
        var axis = Vector2.Normalize(end - start);
        var inset = chart.Scale * Math.Min(29 / Math.Abs(axis.X), 16 / Math.Abs(axis.Y));
        start += axis * inset;
        end -= axis * inset;
        c.Line(start, end, width, tone);
        var middle = ((start + end) / 2).ToPoint();
        c.Gem(middle.X, middle.Y, width == 2 ? 3 : 5, tone);
    }

    // Crossings run between the columns and above the destination row. Cutting
    // across a third group would make its talents look like part of the route.
    private void Crossing(TalentOverview chart, TalentBranch from, TalentBranch to, Color tone)
    {
        var start = chart.Group(from);
        var end = chart.Group(to);
        int side = Math.Sign(end.X - start.X);
        if (side == 0) side = start.X < chart.Area(Talents.AreaOf(from)).X ? 1 : -1;
        float lane = end.Y - 31 * chart.Scale;
        int direction = Math.Sign(lane - start.Y);
        var edge = start + new Vector2(side * 32, direction * 9) * chart.Scale;
        var turn = start + new Vector2(side * 40, direction * 17) * chart.Scale;
        var corner = new Vector2(turn.X, lane);
        var target = new Vector2(end.X, lane);
        c.Line(edge, turn, 3, tone);
        c.Line(turn, corner, 3, tone);
        c.Line(corner, target, 3, tone);
        c.Line(target, chart.Marker(to).ToVector2(), 3, tone);
        c.Gem((int)corner.X, (int)corner.Y, 5, tone);
    }

    private void DrawBranch(TalentOverview chart, TalentBranch group, Character hero, Color accent, bool current,
        bool start, Talent goal, ImmutableArray<ImmutableArray<Talent>> routes)
    {
        float zoom = chart.Scale;
        var centre = chart.Group(group).ToPoint();
        var box = new Rectangle(centre.X, centre.Y, 0, 0);
        box.Inflate((int)(33 * zoom), (int)(20 * zoom));
        var label = chart.Caption(group);
        if (label.Intersects(TalentOverview.Bounds))
        {
            c.Fill(label.X, label.Y, label.Width, label.Height, Ink * .83f);
            c.Label(group.Name, centre.X, label.Y + 1, label.Height - 3, current ? Gold : accent, label.Width - 2, true);
        }
        if (!box.Intersects(TalentOverview.Bounds)) return;
        if (current || start) c.Fill(box.X, box.Y, box.Width, box.Height, current ? new(58, 38, 22) : Ink);
        if (start || current) c.Frame(box, current ? Gold : accent);
        if (start) c.Gem(box.Center.X, box.Top, 5, accent);

        bool OnPath(Talent id)
        {
            foreach (var path in routes)
                if (path.Contains(id)) return true;
            return false;
        }
        foreach (var id in group.Nodes)
        {
            foreach (var parent in Talents.Rule(id).Parents)
            {
                if (!group.Nodes.Contains(parent)) continue;
                bool taken = hero.Has(id) && hero.Has(parent);
                bool path = OnPath(id) && (hero.Has(parent) || OnPath(parent));
                c.Line(chart.Position(parent), chart.Position(id), Math.Max(2, (int)zoom),
                    taken ? Teal : path ? Gold : accent * .55f);
            }
        }

        for (int i = 0; i < group.Nodes.Length; i++)
        {
            var id = group.Nodes[i];
            var point = chart.Position(id).ToPoint();
            bool excluded = Talents.Rule(id).Excludes is { } other && hero.Has(other);
            bool learned = hero.Has(id);
            bool open = chart.Available.Contains(id);
            var tone = learned ? Teal : excluded ? Coral : OnPath(id) ? Gold : open ? Paper : Muted * .90f;
            int radius = (int)((i >= 4 ? 5 : 4) * zoom);
            if (id == goal)
            {
                c.Light(point.X, point.Y, 30 + radius, Gold);
                c.Gem(point.X, point.Y, radius + 4, Gold);
                c.Gem(point.X, point.Y, radius + 2, Ink);
            }
            c.Gem(point.X, point.Y, radius, tone);
            if (!open || learned || excluded)
                c.Gem(point.X, point.Y, radius - Math.Max(1, (int)zoom), Ink);
            if (zoom >= 1.9f && (learned || excluded))
                c.Label(learned ? "✓" : "×", point.X, point.Y - radius + 1, radius * 2 - 2, tone, radius + 2, true);
            else if (learned) c.Gem(point.X, point.Y, 2, Teal);
        }
    }
}
