using Microsoft.Xna.Framework;
using static System.MathF;
using static BossOfTheDungeons.Desktop.Rendering.Ranged.BrushKind;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Pose;
using static BossOfTheDungeons.Desktop.Rendering.Trail;

namespace BossOfTheDungeons.Desktop.Rendering.Ranged;

internal static class Inferno
{
    private static readonly Color Soot = new(47, 21, 33), Red = new(224, 36, 9),
        Flame = new(255, 104, 7), Core = new(255, 223, 91);

    public static void Draw(RangedFrame f)
    {
        if (f.Charging)
        {
            if (f.Primary) Kindle(f);
            return;
        }

        switch (f.Art)
        {
            case RangedArt.Fireball: Comet(f); break;
            case RangedArt.Breath: Breath(f); break;
            case RangedArt.Cauterize: Brand(f); break;
            case RangedArt.Flare:
            case RangedArt.Crucible:
            case RangedArt.Forge: Eruption(f); break;
            case RangedArt.EmberWard: Mantle(f); break;
        }
        if (f.Age >= 0 && f.Art != RangedArt.Fireball) Scatter(f);
    }

    private static Vector2 Ray(float a) => new(Cos(a), Sin(a));

    internal static void Ignite(Canvas c, Vector2 centre, float scale, float t)
    {
        float rise = Ease(0, .35f, t);
        float fade = 1 - Ease(.45f, 1, t);
        for (int i = -3; i <= 3; i++)
        {
            var foot = centre + new Vector2(i * 19, 84 - 6 * Abs(i)) * scale;
            var tip = foot + new Vector2(22 * Sin(i + t * 9), -rise * (145 + 41 * Cos(i * 7 - t * 5))) * scale;
            c.Fire(tip, foot, (65 - 6 * Abs(i)) * scale, t * .43f + (i + 3) * .17f, fade);
            c.Brush(Shard, tip, tip + new Vector2(6, -29 * t), 6 * scale, Core * fade);
        }
    }

    internal static void Detonate(Canvas c, Vector2 centre, float scale, float t)
    {
        float spread = (1 - Pow(1 - t, 3)) * scale;
        float fade = 1 - Ease(.35f, 1, t);
        var rim = new Vector2(150, 100) * spread;
        var core = centre - Vector2.UnitY * (51 * scale * t * t);
        Glow(c, core, (int)(206 * spread), Flame * fade);
        for (int i = 0; i < 28; i++)
        {
            var outward = Ray(i * 2.4f) * rim * (.91f + .28f * Sin(i * 17));
            var tip = core + outward;
            c.Brush(Mist, core + outward * .54f, core + outward * 1.08f, 109 * spread, Soot * (.52f * fade));
            c.Brush(Shard, tip, tip + outward * (.18f + .14f * (i % 3)), 7, Core * fade);
        }
        for (int i = 0; i < 14; i++)
        {
            var plume = Ray(i * 2.4f) * rim * (1.1f + .34f * Sin(i * 17));
            c.Fire(core + plume, core - plume * (.26f * fade), (54 + 13 * (i % 4)) * scale,
                t * .63f + i * .13f, fade, jet: i % 3 == 0);
        }
    }

    private static void Torch(Canvas c, Vector2 root, Vector2 tip, float width, float alpha)
    {
        c.Brush(Plume, tip, root, width * 1.34f, Red * (.85f * alpha));
        c.Brush(Plume, Vector2.Lerp(root, tip, .85f), root, width, Flame * alpha);
        c.Brush(Plume, Vector2.Lerp(root, tip, .61f), root, width * .54f, Core * alpha);
        c.Brush(Beam, Vector2.Lerp(root, tip, .52f), root, width * .28f, Paper * alpha);
    }

    // Spiral into the release point. Long flames curl around the palm while
    // short ones outline the direction of the throw.
    private static void Kindle(RangedFrame f)
    {
        float p = Ease(0, 1, f.Wind);
        float s = f.Scale * (.35f + .65f * p);
        Glow(f.C, f.Hand, (int)(139 * s), Flame * (.74f * p));
        for (int i = 0; i < 13; i++)
        {
            float angle = i * 2.4f + 4 * f.Wind;
            var arm = Ray(angle);
            var side = Ray(angle - 1.45f);
            var basePoint = f.Hand + arm * (s * (59 - p * 43));
            var end = basePoint + (side * (27 + i % 4 * 13) + arm * (18 + 10 * Cos(i + f.Time * 24))) * s;
            end.Y = Max(f.Top, end.Y);
            Torch(f.C, basePoint, end, (15 + i % 3 * 7) * s, p);
            f.C.Brush(Shard, end + arm * (40 * s), end + arm * (63 * s), 4, Core * p);
        }
    }

    // Advect individual tongues along the arc. After contact the wake drains
    // into the target instead of snapping off with the projectile.
    private static void Comet(RangedFrame f)
    {
        float age = Max(0, f.Age);
        if (age >= .22f || !f.Route.Visible(f.T)) return;
        float s = f.Scale * (1 - Ease(0, .17f, age));
        if (f.Route.Fork is { } fork && f.T >= FlightPath.Split)
        {
            float split = Ease(FlightPath.Split, FlightPath.Split + .26f, f.T);
            s *= 1 - .34f * split;
            if (f.Primary)
            {
                for (int i = 0; i < 10; i++)
                {
                    var ray = Ray(i * PI / 5 + f.Hit) * (73 * f.Scale);
                    f.C.Brush(Shard, fork + ray * split * .41f, fork + ray * split, 8, Core * (1 - split));
                }
            }
        }
        float distance = f.T + age / f.Clip.Flight;
        var front = f.Route.Fireball(f.T);
        var dir = Vector2.Normalize(f.Route.Fireball(Min(1, f.T + .01f)) - f.Route.Fireball(Max(0, f.T - .01f)));
        var cross = new Vector2(dir.Y, -dir.X);
        if (f.Route.Fork != null && f.T > FlightPath.Split)
        {
            var previous = front;
            for (int i = 1; i <= 12; i++)
            {
                float t = Max(FlightPath.Split, f.T - i * .036f);
                var point = f.Route.Fireball(t);
                float gain = (1 - i / 13f) * (1 - Ease(0, .14f, age));
                Stroke(f.C, previous, point, (int)(16 * s), Flame * (.78f * gain));
                Stroke(f.C, previous, point, (int)(6 * s), Core * gain);
                if (t <= FlightPath.Split) break;
                previous = point;
            }
        }
        for (int i = 0; i < 26; i++)
        {
            float seed = i * .618034f;
            float drift = (seed + f.Time * 1.54f) % 1;
            float t = distance - .55f * drift;
            if (t <= 0 || t >= 1 || !f.Route.Visible(t)) continue;
            var root = f.Route.Fireball(t);
            float amp = Sin(i * 7.8f) * drift;
            var point = root + cross * (amp * 74 * f.Scale) - Vector2.UnitY * (drift * drift * 61 * f.Scale);
            float opacity = (1 - drift) * Ease(0, .11f, t);
            f.C.Brush(Mist, point - dir * (93 * f.Scale), point, 106 * f.Scale, Soot * (.52f * opacity));
            f.C.Brush(Plume, point - dir * 85, root, 31 * f.Scale, Flame * (.46f * opacity));
            f.C.Brush(Shard, point - dir * (36 * opacity), point, 8 * opacity, Core * opacity);
        }
        Glow(f.C, front, (int)(157 * s), Flame * .79f);
        var head = front + dir * (32 * s);
        var tail = f.Route.Fork is { } origin && f.T > FlightPath.Split ? origin : f.Hand;
        float length = Min(266 * s, Vector2.Distance(tail, front));
        float width = s * (.42f + .58f * Ease(0, .28f, f.T));
        f.C.Fire(front - dir * length, head, 147 * width, f.Time + f.Slot * .09f, 1);
        f.C.Fire(front - dir * (.70f * length) + cross * (14 * width), head, 96 * width, f.Time + .17f, .6f);
    }

    private static void Breath(RangedFrame f)
    {
        float fade = 1 - Ease(0, .29f, f.Age);
        if (fade <= 0) return;
        var axis = f.Target - f.Hand;
        var dir = Vector2.Normalize(axis);
        var side = new Vector2(dir.Y, -dir.X);
        var throat = f.Route.Joint;
        var front = f.Route.Emitter(f.T);
        float span = f.T * f.Scale;
        float curl = 29 * Sin(11 * f.Time) * span;
        var end = front + side * curl;
        f.C.Fire(end, throat, 346 * span, f.Time, fade, jet: true);
        for (int i = 0; i < 17; i++)
        {
            float t = (i * .618f + f.Time * 2.04f) % 1;
            float density = Sin(t * PI) * fade;
            var root = Vector2.Lerp(throat, front, t * .85f);
            var flame = root + dir * (span * (147 + 52 * Sin(i)));
            flame.Y += (Sin(i * 13 + f.Time * 3) * 121 - 31) * span * t;
            f.C.Fire(flame, root, (57 + t * 71) * span, f.Time + i * .13f, density);
        }
        f.C.Fire(front - side * curl, throat, 122 * span, f.Time + .21f, fade, jet: true);
        for (int i = 0; i < 24; i++)
        {
            float drift = (i * .618f + f.Time * 2.67f) % 1;
            var point = Vector2.Lerp(throat, end, drift) + side * (span * drift * (117 * Sin(47 * i)));
            f.C.Brush(Shard, point - dir * 37 * drift, point, 6, Core * (fade * Sin(drift * PI)));
        }
        Glow(f.C, throat, (int)(96 * span), Flame * fade);
    }

    private static void Brand(RangedFrame f)
    {
        float fade = 1 - Ease(.01f, .23f, f.Age);
        var tip = Vector2.Lerp(f.Hand, f.Target, f.T);
        var dir = Vector2.Normalize(f.Target - f.Hand);
        var side = new Vector2(dir.Y, -dir.X);
        for (int i = -1; i <= 1; i += 2)
        {
            var last = f.Hand;
            for (int k = 1; k <= 32; k++)
            {
                float t = k / 32f;
                var point = Vector2.Lerp(f.Hand, tip, t) + side * (i * 34 * f.Scale * Sin(t * PI) * Sin(t * 18 - f.Time * 23));
                Stroke(f.C, last, point, 4, Flame * fade);
                last = point;
            }
        }
        f.C.Brush(Beam, f.Hand, tip, 62 * f.Scale, Red * fade);
        Stroke(f.C, f.Hand, tip, 8, Core * fade);
        Stroke(f.C, f.Hand, tip, 4, Paper * fade);
        if (f.Age < 0) return;
        for (int i = -1; i <= 1; i++)
        {
            var pin = f.Target + new Vector2(26 * i, 0) * f.Scale;
            f.C.Brush(Shard, pin + new Vector2(-23, 71), pin + new Vector2(23, -71), 21, Core * f.Fade);
        }
    }

    private static void Eruption(RangedFrame f)
    {
        bool forge = f.Art == RangedArt.Forge;
        bool flare = f.Art == RangedArt.Flare;
        float t = f.T;
        // Trace the route over the floor before a vent erupts, or send
        // molten metal up to the mould above the victim.
        var edge = f.Route.Vent;
        var start = edge.To;
        edge.Ribbon(f.C, Ease(0, .65f, t), .4f, 14, Flame, 1 - Ease(.64f, 1, t));
        float open = Ease(.29f, .68f, t);
        float width = open * f.Scale;
        Ring(f.C, start, new Vector2(128, 18) * width, Flame * (open * f.Fade), 4);
        var tip = Vector2.Lerp(start, f.Target, Ease(.57f, 1, t));
        float thrust = (1 - Ease(0, .35f, f.Age)) * Ease(.54f, .71f, t);
        if (forge)
        {
            var hilt = Vector2.Lerp(start, tip, -.05f);
            f.C.Brush(Shard, hilt, tip, 95 * width, Soot * thrust);
            f.C.Brush(Shard, hilt, tip, 53 * width, Flame * thrust);
            f.C.Brush(Shard, hilt, tip, 21 * width, Core * thrust);
            for (int i = -1; i <= 1; i += 2)
                Torch(f.C, tip + new Vector2(i * 20, -14), hilt + new Vector2(i * 47, 0), 42 * width, thrust);
        }
        else
        {
            for (int i = -5; i <= 5; i++)
            {
                float swing = Sin(f.Time * 17 + 2 * i);
                var foot = start + Vector2.UnitX * (i * width * 17);
                var end = tip + new Vector2(i * (flare ? 29 : 14) + swing * 20,
                    Abs(i) * 7 - Ease(0, .18f, f.Age) * (143 + swing * 42)) * width;
                end.Y = Max(f.Top, Min(end.Y, foot.Y));
                Torch(f.C, foot, end, (61 + swing * 24) * width, thrust);
            }
            if (flare) f.C.Brush(Beam, tip - new Vector2(277, 0) * width, tip + new Vector2(277, 0) * width,
                44 * width, Core * thrust);
        }
    }

    private static void Mantle(RangedFrame f)
    {
        float p = Ease(0, .42f, f.T);
        var start = f.Route.Joint;
        for (int i = 0; i < 9; i++)
        {
            float arc = (i - 4) * .19f;
            var root = start + Ray(arc) * (141 * f.Scale);
            var feather = Ray(arc + PI + .32f) * ((68 + 25 * Sin(i + f.Time * 13)) * f.Scale);
            var end = Vector2.Lerp(root, f.Target, Ease(.33f + Abs(i - 4) * .04f, 1, f.T));
            f.C.Brush(Shard, end + feather, end, 28 * f.Scale, Soot * (p * f.Fade));
            f.C.Brush(Shard, end + feather, end, 11 * f.Scale, Flame * (p * f.Fade));
            f.C.Brush(Beam, root, end, 10 * f.Scale, Core * (p * f.Fade));
        }
    }

    private static void Scatter(RangedFrame f)
    {
        float t = f.Rest;
        float size = f.Scale;
        var origin = f.Target;
        Glow(f.C, origin, (int)(188 * size), Flame * f.Fade);
        for (int i = 0; i < 36; i++)
        {
            float speed = (94 + (i % 7) * 17) * size;
            var dir = Ray(i * 2.4f);
            var point = origin + dir * speed * (1 - Pow(1 - t, 3));
            point.Y += size * (202 * t * t - 112 * t);
            point.Y = Math.Clamp(point.Y, f.Top, f.Floor);
            if (i % 4 == 0)
                f.C.Brush(Mist, point - dir * 58, point + dir * 53, 93 * size, Soot * (.51f * f.Fade));
            if (t < .43f) Torch(f.C, origin, point, 34 * size, 1 - Ease(0, .43f, t));
            f.C.Brush(Shard, point - dir * (29 - 21 * t), point, 7 * size * f.Fade, Core * f.Fade);
        }
    }
}
