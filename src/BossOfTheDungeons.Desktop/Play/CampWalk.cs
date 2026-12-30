using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Play;

internal enum CampSite { Gate, Forge, Market, Archive, Fire, Well }

internal sealed record CampStop(CampSite Site, string Name, Vector2 Door, Rectangle Label, Rectangle Area);

// All coordinates are in the same logical 1440 × 810 space as the input hit tests.
// This is client navigation. Position, destination and stride never enter the journal.
internal sealed class CampWalk
{
    public static readonly IReadOnlyList<CampStop> Stops =
    [
        new(CampSite.Gate, "К вратам", new(720, 295), new(611, 114, 218, 42), new(590, 96, 260, 193)),
        new(CampSite.Forge, "Кузнец", new(441, 358), new(201, 141, 195, 40), new(60, 127, 363, 224)),
        new(CampSite.Market, "Торговец", new(1000, 369), new(1040, 141, 222, 40), new(1011, 142, 384, 208)),
        new(CampSite.Archive, "Хранитель хроники", new(435, 560), new(107, 407, 292, 40), new(40, 407, 367, 246)),
        new(CampSite.Fire, "Отдых", new(1010, 560), new(1080, 469, 213, 40), new(1060, 445, 330, 215)),
        new(CampSite.Well, "Колодец", new(720, 519), new(578, 654, 284, 40), new(641, 530, 255, 133))
    ];

    private const float Speed = 284;
    private static readonly Vector2 Start = new(720, 444);
    private Vector2? _destination;
    private CampSite? _service;
    private int _depth;
    public bool MapOpen { get; private set; }
    public Vector2 Position { get; private set; } = Start;
    public bool FacingLeft { get; private set; }
    public bool Moving { get; private set; }
    public float Distance { get; private set; }
    public CampSite? Target => _service;

    public void Arrive(int depth)
    {
        if (_depth != depth)
        {
            _depth = depth;
            Position = Start;
            FacingLeft = false;
        }
        Map(false);
    }

    public void Map(bool open)
    {
        MapOpen = open;
        _destination = null;
        _service = null;
        Moving = false;
    }

    public CampStop? Nearby(bool well)
    {
        foreach (var stop in Stops)
            if ((stop.Site != CampSite.Well || well) && Vector2.DistanceSquared(Position, stop.Door) <= 68 * 68)
                return stop;
        return null;
    }

    public void Approach(Point p, bool well)
    {
        foreach (var stop in Stops)
            if ((stop.Site != CampSite.Well || well) && (stop.Label.Contains(p) || stop.Area.Contains(p)))
            {
                _service = stop.Site;
                _destination = stop.Door;
                return;
            }
        _service = null;
        _destination = Floor(p.ToVector2());
    }

    // The top corners are occupied by the stalls. The well sits below the mosaic.
    private static Vector2 Floor(Vector2 p)
    {
        float x = Math.Clamp(p.X, 425, 1015);
        float offset = Math.Abs(x - 720);
        return new(x, Math.Clamp(p.Y, 291 + Math.Max(0, offset - 130) * .35f,
            520 + Math.Min(61, Math.Max(0, offset - 80))));
    }

    public CampSite? Advance(Vector2 input, float elapsed, bool still)
    {
        Moving = false;
        if (MapOpen) return null;
        var from = Position;
        float stride = Speed * Math.Clamp(elapsed, 0, .1f);
        if (input.LengthSquared() > .01f)
        {
            _destination = null;
            _service = null;
            Position = Floor(from + Vector2.Normalize(input) * stride);
        }
        else if (_destination is { } dest)
        {
            var diff = dest - from;
            if (still || diff.LengthSquared() <= stride * stride)
            {
                Position = dest;
                var reached = _service;
                _destination = null;
                _service = null;
                return reached;
            }
            Position = Floor(from + Vector2.Normalize(diff) * stride);
        }
        if (Math.Abs(Position.X - from.X) > .01f) FacingLeft = Position.X < from.X;
        Moving = Position != from && !still;
        Distance += Vector2.Distance(Position, from);
        return null;
    }
}
