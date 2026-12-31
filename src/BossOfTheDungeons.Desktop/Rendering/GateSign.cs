using BossOfTheDungeons.Desktop.Rendering.Ranged;
using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Trail;
using static System.MathF;

namespace BossOfTheDungeons.Desktop.Rendering;

// Positions follow each guardian's mark, even when two of them share the
// screen at an Echo gate. The ornaments recede with the camera.
internal readonly record struct GateSign(Canvas Canvas, Spot Place, float Age, float Contact, float Focus, EnemyKind Kind)
{
    private Vector2 Feet => new(Place.X, Place.Floor);
    private Vector2 Centre => Feet - Vector2.UnitY * (Place.Size * .48f);
    private float Scale => Place.Size / 600f;
    private float Opacity => Focus * Pose.Ease(0, .6f, Age) * (Canvas.ReduceFlashes ? .58f : 1);
    private Color Tint => Accent(Kind) * Opacity;
    private static Vector2 Axis(float angle) => new(Cos(angle), Sin(angle));

    internal static Color Accent(EnemyKind kind) => kind switch
    {
        EnemyKind.Keeper => Gold,
        EnemyKind.Widow => new(164, 242, 125),
        EnemyKind.Kiln => new(255, 139, 62),
        EnemyKind.Ringer => new(209, 157, 255),
        EnemyKind.Smelter => new(255, 187, 101),
        EnemyKind.Gardener => new(255, 145, 196),
        EnemyKind.Astronomer => new(141, 216, 255),
        EnemyKind.Namesake => new(190, 185, 255),
        EnemyKind.Tollkeeper => Teal,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal void Behind()
    {
        Glow(Canvas, Centre, Place.Size, Tint * .78f);
        switch (Kind)
        {
            case EnemyKind.Widow:
                Web();
                break;
            case EnemyKind.Kiln:
            case EnemyKind.Smelter:
                Forge();
                break;
            case EnemyKind.Ringer:
                Toll();
                break;
            case EnemyKind.Astronomer:
                Orrery();
                break;
            case EnemyKind.Gardener:
                Vines();
                break;
        }
    }

    internal void Ahead()
    {
        switch (Kind)
        {
            case EnemyKind.Keeper:
                Chains();
                break;
            case EnemyKind.Kiln:
            case EnemyKind.Smelter:
                Embers();
                break;
            case EnemyKind.Namesake:
                Script();
                break;
            case EnemyKind.Tollkeeper:
                Tithe();
                break;
        }
    }

    private void Chains()
    {
        var centre = Centre + new Vector2(0, 91 * Scale);
        float recoil = Pose.Ease(0, .76f, Contact);
        float swing = 1 - 1.17f * recoil + .47f * Pose.Ease(.76f, 1.63f, Contact);
        for (int side = -1; side <= 1; side += 2)
        {
            // Both hanging lengths pivot around the ceiling hooks after
            // their common lock breaks. Anchor above the letterbox even
            // when the second Echo guardian occupies half a stage.
            float span = Place.Size * .53f;
            var anchor = new Vector2(centre.X + side * span, 0);
            float angle = Atan2(span, centre.Y) * swing;
            var lockPoint = anchor + new Vector2(-side * Sin(angle), Cos(angle)) * Vector2.Distance(anchor, centre);
            var chain = new Trail(anchor, lockPoint, new Vector2(-side * 15, 21 - 19 * recoil) * Scale);
            var last = anchor;
            const int links = 24;
            for (int i = 1; i <= links; i++)
            {
                var point = chain.At((float)i / links);
                Link(last, point, i % 2 == 0);
                last = point;
            }
        }
        float burst = Pose.Pulse(-.07f, .11f, .68f, Contact);
        if (burst <= 0) return;
        Glow(Canvas, centre, Place.Size / 3, Tint * burst);
        for (int i = 0; i < 21; i++)
        {
            var axis = Axis(2.4f * i) * Scale;
            var shard = centre + axis * ((Contact + .07f) * (210 + 23 * i));
            Canvas.Brush(BrushKind.Shard, shard, shard + 40 * axis, 9 * Scale, Tint * burst);
        }
    }

    private void Link(Vector2 first, Vector2 last, bool onEdge)
    {
        var along = (last - first) * .68f;
        var across = Vector2.Normalize(new Vector2(along.Y, -along.X)) * ((onEdge ? 3 : 10) * Scale);
        var centre = (first + last) * .5f;
        int width = Math.Max(2, (int)(6 * Scale));
        var prev = centre + along;
        for (int i = 1; i <= 12; i++)
        {
            float a = i * (Tau / 12);
            var next = centre + along * Cos(a) + across * Sin(a);
            var metal = Color.Lerp(new(89, 49, 18), Gold, .55f + .42f * Sin(2 * a));
            Stroke(Canvas, prev, next, width + 3, Ink * Opacity);
            Stroke(Canvas, prev, next, width, metal * Opacity);
            prev = next;
        }
    }

    private void Web()
    {
        const int strands = 13;
        for (int i = 0; i < strands; i++)
        {
            var a = Axis(i * Tau / strands - 1.8f) * Scale;
            var b = Axis((i + 1) * Tau / strands - 1.8f) * Scale;
            Stroke(Canvas, Centre, Centre + a * 689, 2, Paper * (.52f * Opacity));
            for (int j = 0; j < 5; j++)
            {
                float radius = 145 + j * 68 + 24 * Pose.Pulse(-.1f, 0, .3f, Contact - j * .08f);
                var p = Centre + a * radius;
                var q = Centre + b * radius;
                var bend = Centre + (a + b) * (.44f * radius);
                Stroke(Canvas, p, bend, 1, Tint * .85f);
                Stroke(Canvas, bend, q, 1, Tint * .85f);
                if ((i + j) % 4 == 0)
                {
                    float dew = .49f + .46f * Sin(Age * 2 + i);
                    var bead = Vector2.Lerp(p, bend, dew);
                    Canvas.Gem((int)bead.X, (int)bead.Y, 4, Tint);
                }
            }
        }
        Stroke(Canvas, new(Place.X, 0), Centre, 5, Paper * (.8f * Opacity));
    }

    private void Forge()
    {
        for (int i = 0; i < 7; i++)
        {
            float x = (i - 3) * 92;
            var root = Feet + new Vector2(x, -6) * Scale;
            float surge = Pose.Pulse(-.12f, .22f, 1.15f, Contact);
            float height = 294 + 187 * surge + 88 * Sin(Age * 4 + i * 7.3f);
            var peak = root + new Vector2(36 * Sin(i + Age * 4), -height) * Scale;
            if (Kind == EnemyKind.Smelter)
            {
                // Three hot streams feed the copper pool.
                if (i % 3 != 0) continue;
                var previous = new Vector2(root.X, 0);
                for (int j = 1; j <= 41; j++)
                {
                    float flow = j * .61f - Age * 8 + i;
                    var q = new Vector2(root.X + 2 * Sin(flow), root.Y * j / 41);
                    int width = (int)((24 + 19 * surge + 6 * Sin(flow)) * Scale);
                    Stroke(Canvas, previous, q, width, Color.OrangeRed * (.65f * Opacity));
                    Stroke(Canvas, previous, q, width / 2, Tint * .8f);
                    Stroke(Canvas, previous, q, width / 7, Paper * ((.43f + .39f * Cos(flow)) * Opacity));
                    previous = q;
                }
                Ring(Canvas, root, new Vector2(88, 10) * Scale, Tint, 4);
                Glow(Canvas, root, (int)(181 * Scale), Tint);
            }
            else if (!Canvas.ReduceFlashes)
                Canvas.Fire(peak, root, 228 * Scale, Age + 1 + .21f * i, Opacity);
            else Canvas.Brush(BrushKind.Plume, peak, root, 227 * Scale, Tint);
        }
    }

    private void Embers()
    {
        for (int i = 0; i < 65; i++)
        {
            float t = (1 + Age * .48f + i * .618f) % 1;
            var start = Feet + new Vector2((i * 97 % 630 - 315) * Scale, 0);
            float rise = Kind == EnemyKind.Kiln ? t * (225 + i * 7) : 4 * t * (1 - t) * (95 + i * 2);
            var p = start + new Vector2(49 * Sin(5 * t + i), -rise) * Scale;
            var trail = new Vector2(6 * Cos(i + t), i % 23 + 4);
            var color = Tint * Sin(PI * t);
            Canvas.Brush(BrushKind.Shard, p + trail, p, 6 * Scale, color);
            Glow(Canvas, p, 14, color);
        }
    }

    private void Toll()
    {
        var source = Centre - new Vector2(177, 42) * Scale;
        for (int i = 0; i < 4; i++)
        {
            float wave = Pose.Ease(0, 1.52f, Contact - i * .14f);
            if (wave is 0 or 1) continue;
            Ring(Canvas, source, new Vector2(642, 539) * (Scale * wave), Tint * Sin(PI * wave), 3);
        }
        for (int i = 0; i < 41; i++)
        {
            var dir = Axis(i * Tau / 41) * Scale;
            float r = 202 + 117 * Pose.Pulse(-.13f, .42f, 1.45f, Contact);
            Canvas.Brush(BrushKind.Shard, source + dir * r, source + dir * (r + 40 + i % 4 * 39), 11 * Scale, Tint);
        }
    }

    private void Orrery()
    {
        for (int i = 0; i < 4; i++)
        {
            var axis = Axis(i * PI / 4 + Age * .4f);
            var major = axis * ((292 + 82 * Pose.Ease(-.11f, .5f, Contact)) * Scale);
            var minor = new Vector2(-axis.Y, axis.X) * (146 * Scale);
            var prev = Centre + major;
            for (int j = 1; j <= 62; j++)
            {
                float a = j * Tau / 62;
                var next = Centre + major * Cos(a) + minor * Sin(a);
                Stroke(Canvas, prev, next, 2, Tint * .77f);
                prev = next;
            }
            float angle = Age * 1.7f + i * 4;
            var planet = Centre + major * Cos(angle) + minor * Sin(angle);
            Ring(Canvas, planet, new Vector2(21), Gold * Opacity, 2);
            Glow(Canvas, planet, 69, Tint);
            Canvas.Gem((int)planet.X, (int)planet.Y, 13, Paper * Opacity);
        }
    }

    private void Vines()
    {
        for (int i = 0; i < 10; i++)
        {
            int side = i % 2 == 0 ? -1 : 1;
            float length = Pose.Ease(-.66f + .07f * i, .03f + .09f * i, Contact);
            var tip = Feet + new Vector2(side * (193 + i * 22), -652 + i * 56) * Scale;
            var stem = new Trail(Feet, tip, new Vector2(side * 162, 32 * Sin(i + Age)) * Scale);
            var p = Feet;
            for (int j = 1; j <= 20; j++)
            {
                var q = stem.At(length * j / 20);
                Stroke(Canvas, p, q, 11 - j / 2, new Color(138, 173, 79) * (.8f * Opacity));
                var thorn = q + new Vector2(side * (j % 2 == 0 ? 21 : -21), -32) * length;
                Canvas.Brush(BrushKind.Shard, q, thorn, 11, Tint * .63f);
                p = q;
            }
            for (int j = 0; j < 6; j++)
            {
                var petal = p + Axis(i + j * Tau / 6) * (33 * length);
                Canvas.Brush(BrushKind.Shard, p, petal, 23 * length, Tint * .89f);
            }
            Canvas.Gem((int)p.X, (int)p.Y, (int)(9 * length), Gold * Opacity);
        }
    }

    private void Script()
    {
        for (int i = 0; i < 44; i++)
        {
            float t = (1 + Age * .26f + i * .618f) % 1;
            var axis = Axis(Age * .61f + t * 5 + i * 4.1f);
            var p = Centre + new Vector2(axis.X * (224 + 113 * Pose.Ease(0, .44f, Contact)), 416 - 890 * t) * Scale;
            var stem = new Vector2(2, 13);
            var arm = new Vector2(i % 2 == 0 ? 11 : -11, i % 3 * 5 - 4);
            var color = (i % 3 == 0 ? Gold * Opacity : Tint) * Sin(PI * t);
            Stroke(Canvas, p - stem, p + stem, 3, color);
            Stroke(Canvas, p - stem, p + arm, 2, color);
            Stroke(Canvas, p + arm, p + stem * (i % 2), 2, color);
            Glow(Canvas, p, 24, color * .67f);
        }
    }

    private void Tithe()
    {
        for (int i = 0; i < 19; i++)
        {
            float t = (1 + Age * .61f + i * .256f) % 1;
            var coin = Feet + new Vector2((i * 117) % 630 - 315, -t * t * (456 + 333 * Pose.Ease(0, .52f, Contact))) * Scale;
            var color = Gold * (Opacity * Sin(PI * t));
            Ring(Canvas, coin, new Vector2(2 + 9 * Abs(Cos(t * 12)), 15), color);
            Glow(Canvas, coin, 35, color);
        }
        for (int i = 0; i < 4; i++)
        {
            float t = (1 + Age * .55f + i * .25f) % 1;
            Ring(Canvas, Feet, new Vector2(440, 51) * (t * Scale), Tint * Sin(PI * t), 2);
        }
    }
}
