using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Trail;

namespace BossOfTheDungeons.Desktop.Rendering.Ranged;

internal static class Archery
{
    private static readonly Color Jade = new(75, 235, 182), JadeShadow = new(1, 76, 80),
        Fire = new(246, 94, 29), Wine = new(148, 29, 42), Venom = new(174, 237, 68);

    public static void Draw(RangedFrame f)
    {
        if (f.Art == RangedArt.GlassHail)
        {
            GlassHail(f);
            return;
        }
        bool needle = f.Art == RangedArt.Needles;
        bool volley = f.Art == RangedArt.Volley;
        bool pin = f.Art == RangedArt.Pin;
        bool crossbow = f.Direction < 0;
        var accent = needle ? Venom : crossbow ? Jade : volley ? Teal : pin ? Fire : Gold;
        float size = f.Scale * (needle ? .72f : crossbow ? .83f : 1);
        float height = needle ? 79 - 63 * (f.Hit % 3) : pin ? 18 : volley ? 93 + f.Slot * 35 : 52;
        var target = f.Target + Vector2.UnitY * (needle ? (f.Hit % 3 - 1) * 29 * f.Scale : 0);
        var path = Arc(f, f.Hand, target, height);
        if (f.Primary && !needle && f.Ranger)
            Bowstring(f, accent);
        if (f.Charging)
        {
            if (!f.Primary) return;
            var point = f.Hand;
            var dir = Vector2.UnitX * f.Direction;
            if (needle)
            {
                var angle = .75f * (1 - f.Wind);
                dir = new(MathF.Cos(angle), MathF.Sin(angle));
                point += dir * (50 * size * (1 - f.Wind));
            }
            else if (f.Ranger)
            {
                var nock = f.Joint(.505f, .318f);
                dir = Vector2.Normalize(point - nock);
                size = Vector2.Distance(point, nock) / 144;
            }
            Shaft(f.C, point, dir, size, accent, f.Wind, needle, pin);
            Glow(f.C, point, (int)((pin ? 82 : 50) * size), accent * f.Wind);
            return;
        }

        // A volley still has a spread when the formation is down to one foe.
        // All arrows in that flight share the same contact event.
        if (volley && !f.Clip.MultipleTargets)
            for (int i = -1; i <= 1; i += 2)
            {
                var flank = Arc(f, f.Hand, target + Vector2.UnitY * (i * 34 * size), height - 60 * i);
                var head = flank.At(f.T);
                var direction = flank.Tangent(f.T);
                float fade = 1 - Pose.Ease(0, .08f, f.Age);
                flank.Ribbon(f.C, f.T, .36f, 6, accent, .70f * fade);
                Shaft(f.C, head, direction, size * .82f, accent, f.Fade * Pose.Ease(0, .12f, f.T), false, false);
            }

        // As the nock clears the string the shaft pitches to follow its arc.
        // On contact it drives into the armour, then the fletching oscillates.
        float t = f.T;
        var tip = path.At(t);
        var axis = path.Tangent(t);
        float release = Pose.Ease(0, .13f, t);
        axis = Vector2.Normalize(Vector2.Lerp(Vector2.UnitX * f.Direction, axis, release));
        var normal = new Vector2(-axis.Y, axis.X);
        if (f.Age > 0)
        {
            tip += axis * (size * (pin ? 40 : 22) * Pose.Ease(0, .055f, f.Age));
            float recoil = MathF.Sin(90 * f.Age) * MathF.Exp(-10 * f.Age);
            axis = Vector2.Normalize(axis + normal * (.19f * recoil));
            Splinters(f, target, axis, accent, false);
        }
        float wake = 1 - Pose.Ease(0, .12f, f.Age);
        if (wake > 0)
        {
            float span = pin ? .53f : .32f;
            path.Ribbon(f.C, t, span, (int)((pin ? 15 : 8) * size), accent, .78f * wake);
            for (int i = 0; i < (pin ? 13 : 7); i++)
            {
                float p = (t * 1.7f + .618f * i) % 1;
                float at = t - p * span;
                if (at <= 0) continue;
                var ember = path.At(at) + normal * ((i % 2 == 0 ? 1 : -1) * (8 + 30 * p) * size);
                f.C.Brush(BrushKind.Shard, ember - path.Tangent(at) * (39 * size), ember, 3,
                    (i % 3 == 0 ? Paper : accent) * ((1 - p) * wake));
            }
        }
        if (!f.C.ReduceFlashes)
            f.C.Brush(BrushKind.Mist, tip - axis * (124 * size), tip + axis * (22 * size),
                (pin ? 68 : 40) * size, accent * (.60f * wake));
        Shaft(f.C, tip, axis, size, accent, f.Fade, needle, pin);
    }

    private static Trail Arc(RangedFrame f, Vector2 from, Vector2 target, float height)
    {
        float rise = Math.Min(height * f.Scale, Math.Abs(target.X - from.X) * .32f);
        float a = MathF.Sqrt(Math.Max(0, from.Y - f.Top - 12));
        float b = MathF.Sqrt(Math.Max(0, target.Y - f.Top - 12));
        return new(from, target, new(0, -Math.Min(rise, .25f * (a + b) * (a + b))));
    }

    private static void Bowstring(RangedFrame f, Color accent)
    {
        float elapsed = f.Age + f.Clip.Flight;
        if (elapsed > .155f) return;
        var top = f.Joint(.706f, .018f);
        var bottom = f.Joint(.73f, .62f);
        var nock = f.Joint(.505f, .318f);
        if (!f.Charging)
        {
            var rest = (top + bottom) * .5f;
            nock = Vector2.Lerp(nock, rest, 1 - MathF.Cos(93 * elapsed) * MathF.Exp(-21 * elapsed));
        }
        float visibility = f.Wind * (1 - Pose.Ease(.035f, .155f, elapsed));
        Stroke(f.C, nock, top, 2, Gold * (.76f * visibility));
        Stroke(f.C, nock, bottom, 2, Gold * (.76f * visibility));
        if (!f.Charging) return;
        float travel = Pose.Ease(.05f, .95f, f.Wind);
        Glow(f.C, Vector2.Lerp(top, nock, travel), 27, accent * visibility);
        Glow(f.C, Vector2.Lerp(bottom, nock, travel), 27, accent * visibility);
    }

    private static void Shaft(Canvas c, Vector2 tip, Vector2 dir, float scale, Color accent,
        float alpha, bool needle, bool pin)
    {
        if (alpha <= 0) return;
        var side = new Vector2(-dir.Y, dir.X);
        Vector2 At(float back, float across = 0) => tip + scale * (across * side - back * dir);
        float length = needle ? 121 : 144;
        var tail = At(length);
        var socket = At(needle ? 80 : 24);
        Stroke(c, tail, socket, (int)(9 * scale), Ink * alpha);
        Stroke(c, tail, socket, (int)(5 * scale), (needle ? JadeShadow : Brass) * alpha);
        Stroke(c, At(length, -1), At(22, -1), 2, Paper * alpha);
        // Fletches, spine and bindings are in shaft space, including reflected
        // crossbow bolts. The overlapping facets stay legible on bright floors.
        for (int i = -1; i <= 1; i += 2)
        {
            var feather = At(length, 12 * i);
            var end = At(length - 39);
            c.Brush(BrushKind.Shard, feather, end, 13 * scale, Ink * alpha);
            c.Brush(BrushKind.Shard, feather, end, 9 * scale, (needle ? Venom : Wine) * alpha);
            Stroke(c, feather, end, 2, (needle ? Teal : Coral) * alpha);
            for (int j = 0; j < 3; j++)
                Stroke(c, At(length - 6 - 7 * j, (9 - 2 * j) * i), At(length - 14 - 7 * j), 2, Gold * alpha);
        }
        Stroke(c, At(length - 40), At(length - 34), (int)(7 * scale), Gold * alpha);
        float width = needle ? 9 : pin ? 27 : 20;
        float head = needle ? 84 : pin ? 44 : 33;
        c.Brush(BrushKind.Shard, At(head), tip, (width + 6) * scale, Ink * alpha);
        c.Brush(BrushKind.Shard, At(head), tip, width * scale, accent * alpha);
        c.Brush(BrushKind.Shard, At(head, -2), tip, width * .46f * scale, Paper * alpha);
        if (needle) return;
        for (int i = -1; i <= 1; i += 2)
        {
            var barb = At(head - 5, width * .5f * i);
            Stroke(c, tip, barb, 3, (i < 0 ? Paper : Gold) * alpha);
            Stroke(c, barb, At(head - 12), 2, accent * alpha);
        }
    }

    private static void GlassHail(RangedFrame f)
    {
        var c = f.C;
        if (f.Age > 0)
        {
            Splinters(f, f.Target, -Vector2.UnitX, Jade, true);
            return;
        }
        // A fan of facets grows around the bow. Their tips converge on the
        // same impact frame, so the hail still reads as one hit in the log.
        for (int i = -3; i <= 3; i++)
        {
            var offset = new Vector2(6 * i * i, 19 * i) * f.Scale;
            var origin = f.Hand + offset * f.Wind;
            origin.Y = Math.Max(origin.Y, f.Top + 16);
            var path = Arc(f, origin, f.Target + Vector2.UnitY * (i * 17 * f.Scale), 62 - i * 36);
            var tip = path.At(f.T);
            var dir = path.Tangent(f.T);
            float scale = f.Scale * (1 - Math.Abs(i) * .12f) * f.Wind;
            if (scale <= .02f) continue;
            var tail = tip - dir * (90 * scale);
            var normal = new Vector2(-dir.Y, dir.X);
            if (!f.Charging)
                path.Ribbon(c, f.T, .32f, 6, Jade, .69f);
            Glow(c, tip, 45, Jade * .54f);
            c.Brush(BrushKind.Shard, tail, tip, 26 * scale, JadeShadow);
            c.Brush(BrushKind.Shard, tail, tip, 20 * scale, Jade);
            c.Brush(BrushKind.Shard, tail + normal * (5 * scale), tip, 9 * scale, Paper);
        }
    }

    private static void Splinters(RangedFrame f, Vector2 target, Vector2 axis, Color color, bool glass)
    {
        float progress = f.Rest;
        float fade = 1 - Pose.Ease(.25f, .95f, progress);
        if (fade <= 0) return;
        var normal = new Vector2(-axis.Y, axis.X);
        for (int i = 0; i < (glass ? 24 : 9); i++)
        {
            float angle = 2.4f * i;
            var delta = normal * MathF.Sin(angle) - axis * (.32f + MathF.Cos(angle) * .68f);
            var centre = target + f.Scale * (delta * ((glass ? 86 : 56) + i % 6 * 27)
                * progress + Vector2.UnitY * (115 * progress * progress));
            if (centre.Y > f.Floor || centre.Y < f.Top + 18) continue;
            var fall = angle + f.Age * (11 + i);
            var edge = new Vector2(MathF.Cos(fall), MathF.Sin(fall)) * ((glass ? 16 : 9) * f.Scale);
            f.C.Brush(BrushKind.Shard, centre - edge, centre + edge, glass ? 9 : 5, color * fade);
            Stroke(f.C, centre, centre + edge, 2, Paper * fade);
        }
    }
}
