using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Play;

// Each area folds nine successive groups into three rows. The lower row of
// areas runs right to left, so the two ends of the ring meet on the left.
internal sealed class TalentOverview(int origin, Character hero)
{
    public static Rectangle Bounds => new(22, 86, 1024, 608);
    private static readonly Vector2 Centre = Bounds.Center.ToVector2();
    private static readonly Dictionary<Talent, Vector2> Positions = Layout();
    private static readonly float[] Scales = [1, 1.4f, 1.9f, 2.6f, 3.5f, 4.7f, 6];
    private int _zoom;
    private Vector2 _focus = Centre;
    public IReadOnlySet<Talent> Available { get; } = Talents.Branches.SelectMany(b => b.Nodes)
        .Where(id => Talents.CanReach(id, hero.Learned)).ToHashSet();
    public int Origin => origin;
    public int Link { get; set; } = -1;
    public Point? Pointer { get; set; }
    public float Scale => Scales[_zoom];

    private static Vector2 AreaCentre(int area)
    {
        int col = area < 4 ? area : 7 - area;
        return Centre + new Vector2((col - 1.5f) * 256, area < 4 ? -132 : 132);
    }

    private static Dictionary<Talent, Vector2> Layout()
    {
        var positions = new Dictionary<Talent, Vector2>();
        Vector2[] offsets = [new(-24, 0), new(-8, 0), new(8, -11), new(8, 11), new(24, -11), new(24, 11)];
        for (int area = 0; area < Talents.Areas.Length; area++)
        {
            var groups = Talents.Areas[area].Branches;
            for (int i = 0; i < groups.Length; i++)
            {
                int row = i / 3 - 1;
                int col = (i % 3 - 1) * (row == 0 ? -1 : 1);
                var centre = AreaCentre(area) + new Vector2(col * (area < 4 ? 80 : -80),
                    row * ((area < 4) == (area % 2 == 0) ? -78 : 78));
                for (int j = 0; j < offsets.Length; j++) positions.Add(groups[i].Nodes[j], centre + offsets[j]);
            }
        }
        return positions;
    }

    private Vector2 Project(Vector2 point) => Centre + (point - _focus) * Scale;
    public Vector2 WorldAt(Point point) => _focus + (point.ToVector2() - Centre) / Scale;
    public Vector2 Position(Talent id) => Project(Positions[id]);
    public Vector2 Group(TalentBranch group) => Project(Positions[group.Root] + new Vector2(24, 0));
    public Vector2 Area(TalentArea area) => Project(AreaCentre(Talents.Areas.IndexOf(area)));

    public Rectangle Caption(TalentBranch branch)
    {
        var centre = Group(branch).ToPoint();
        int width = (int)(76 * Scale);
        return new(centre.X - width / 2, centre.Y + (int)(20 * Scale) + 1, width, Scale < 1.9f ? 18 : 26);
    }

    public Rectangle Heading(TalentArea area)
    {
        int index = Talents.Areas.IndexOf(area);
        var point = Project(AreaCentre(index) + new Vector2(0, index < 4 ? -141 : 141)).ToPoint();
        return new(point.X - 112, point.Y - 23, 224, 46);
    }

    private void CentreOn(Vector2 world)
    {
        var limit = Bounds.Size.ToVector2() * (.5f - .5f / Scale);
        _focus = Vector2.Clamp(world, Centre - limit, Centre + limit);
    }

    public void Pan(Point delta) => CentreOn(_focus - delta.ToVector2() / Scale);

    public void Zoom(int direction, Point anchor)
    {
        var target = WorldAt(anchor);
        _zoom = Math.Clamp(_zoom + Math.Sign(direction), 0, Scales.Length - 1);
        CentreOn(_focus + target - WorldAt(anchor));
    }

    public void Reset()
    {
        _zoom = 0;
        _focus = Centre;
    }

    public void Reveal(TalentBranch branch)
    {
        Link = -1;
        var safe = Bounds;
        safe.Inflate(-(int)(36 * Scale), -(int)(32 * Scale));
        if (!safe.Contains(Group(branch).ToPoint()))
            CentreOn(Positions[branch.Root] + new Vector2(24, 0));
    }

    public Point Marker(TalentBranch branch) =>
        (Group(branch) - new Vector2(0, 20 * Scale + 3)).ToPoint();

    public Talent? Hit(Point point, TalentBranch? current = null)
    {
        if (!Bounds.Contains(point)) return null;
        foreach (var area in Talents.Areas)
            if (Heading(area).Contains(point)) return Talents.Start(area.Class).Root;

        if (current != null)
            foreach (var link in Talents.Neighbours(current))
            {
                var offset = Marker(link) - point;
                if (Math.Abs(offset.X) + Math.Abs(offset.Y) <= 13) return link.Junction;
            }

        var target = WorldAt(point);
        foreach (var (id, position) in Positions)
            if (Vector2.DistanceSquared(target, position) <= 49f) return id;
        foreach (var group in Talents.Branches)
            if (Caption(group).Contains(point)) return group.Root;
        return null;
    }
}
