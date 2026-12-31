using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Ranged.BrushKind;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Pose;
using static BossOfTheDungeons.Desktop.Rendering.Trail;
using static System.MathF;

namespace BossOfTheDungeons.Desktop.Rendering.Ranged;

internal static class Umbral
{
    private static readonly Color Void = new(18, 5, 37), Violet = new(171, 83, 255), Lilac = new(241, 191, 255);
    private static readonly Color Moss = new(23, 55, 33), Venom = new(146, 238, 62), Lime = new(239, 255, 164);
    private static Vector2 Ray(float a) => new(Cos(a), Sin(a));

    public static void Draw(RangedFrame f)
    {
        if (f.Charging)
        {
            if (f.Primary) Gather(f);
            return;
        }
        switch (f.Art)
        {
            case RangedArt.Nightfall:
            case RangedArt.Shadow: Flight(f); break;
            case RangedArt.Hex: Curse(f); break;
            case RangedArt.Eclipse:
            case RangedArt.Oblivion: Occultation(f); break;
            case RangedArt.Drain:
            case RangedArt.Siphon: Siphon(f); break;
            case RangedArt.Collect: Tithe(f); break;
            case RangedArt.Smoke:
            case RangedArt.Plague: Miasma(f); break;
            case RangedArt.Poison:
            case RangedArt.Bloom: Brambles(f); break;
        }
    }

    private static void Gather(RangedFrame f)
    {
        bool toxic = f.Art is RangedArt.Smoke or RangedArt.Plague or RangedArt.Poison or RangedArt.Bloom or RangedArt.Hex;
        var tint = f.Art == RangedArt.Collect ? Gold : toxic ? Venom : Violet;
        float gain = Ease(0, .34f, f.Wind);
        // Fragments fold in like feathers closing over a fist.
        for (int i = 0; i < 10; i++)
        {
            var axis = Ray(i * Tau / 10 + f.Wind * f.Direction * 2);
            var side = new Vector2(axis.Y, -axis.X);
            float r = f.Scale * (1.2f - f.Wind);
            var root = f.Hand + axis * (r * 18);
            var end = root + (axis * (83 + i % 3 * 18) + side * 32) * r;
            end.Y = Max(f.Top, end.Y);
            f.C.Brush(Shard, root, end, 18 * r, Void * gain);
            f.C.Brush(Beam, root, end + side * (r * 7), 7 * r, tint * gain);
        }
        Glow(f.C, f.Hand, (int)(91 * f.Scale), tint * f.Wind);
    }

    // The wing hinges open from the elbow. The last primaries trail the
    // stroke to keep a readable bird silhouette at the ends of the beat.
    private static void Raven(Canvas c, Vector2 centre, Vector2 forward, float beat, float size, float opacity)
    {
        var up = new Vector2(forward.Y, -forward.X);
        Vector2 Body(float x, float y) => centre + (forward * x + up * y) * size;
        var dark = Void * opacity;
        c.Brush(Shard, Body(-67, 1), Body(24, 3), 34 * size, dark);
        c.Brush(Shard, Body(-32, 0), Body(52, 4), 20 * size, dark);
        c.Brush(Shard, Body(10, 4), Body(56, 4), 5 * size, Lilac * opacity);
        for (int wing = -1; wing <= 1; wing += 2)
        {
            float reach = Sin(beat + .52f * wing);
            var elbow = Body(-9, 36 * reach + wing * 15);
            var wrist = Body(12, 57 * reach + wing * 18);
            c.Brush(Shard, Body(11, -7), elbow, 44 * size, dark);
            c.Brush(Shard, Body(-22, 6), wrist, 38 * size, dark);
            for (int i = 0; i < 7; i++)
            {
                var joint = Vector2.Lerp(wrist, elbow, i / 6f);
                var feather = Body(-41 - i * 6, wing * 17 + (93 - 10 * i) * Sin(beat - .51f + wing * .52f));
                c.Brush(Shard, joint, feather, 22 * size, dark);
                c.Brush(Beam, joint, feather, (i == 0 ? 6 : 3) * size, Violet * opacity);
            }
        }
        c.Brush(Shard, Body(17, 7), Body(34, 9), 5 * size, Paper * opacity);
    }

    private static void Flight(RangedFrame f)
    {
        bool flock = f.Art == RangedArt.Nightfall;
        int n = flock ? 3 : 1;
        for (int i = n - 1; i >= 0; i--)
        {
            float t = f.T * (1 - (1 - f.T) * i * .35f);
            float bend = i == 2 ? -53 : i == 1 ? 145 : 63;
            var arc = new Trail(f.Hand, f.Target, new(0, -Loft(f.Hand, f.Target, bend * f.Scale)));
            var centre = arc.At(t);
            var tangent = arc.Tangent(t);
            float size = (flock ? .72f : 1.18f) * f.Scale * Ease(0, .19f, t) * (1 - Ease(0, .48f, f.Rest));
            size = Min(size, Max(0, (centre.Y - f.Top) / 93));
            if (size <= .01f) continue;
            f.C.Brush(Mist, arc.At(Max(0, t - .33f)), centre, size * 116, Violet * .75f);
            Raven(f.C, centre, tangent, f.Time * 23 + i * 2, size, f.Fade);
        }
        if (f.Age < 0) return;
        for (int i = 0; i < 19; i++)
        {
            var axis = Ray(i * 2.4f);
            var end = f.Target + axis * (f.Scale * (80 + i % 6 * 18) * Sqrt(f.Rest));
            var quill = end + Ray(i + f.Rest * 7) * (f.Scale * 47);
            f.C.Brush(Shard, end, quill, 15 * f.Scale, Void * f.Fade);
            f.C.Brush(Beam, end, quill, 4 * f.Scale, Violet * f.Fade);
        }
    }

    private static void Curse(RangedFrame f)
    {
        // The two halves of a serpent's eye inscribe themselves directly
        // on the victim, closing like lids after the venom takes hold.
        float open = Ease(0, .86f, f.T) * (1 - Ease(.19f, .95f, f.Rest));
        float r = 109 * f.Scale * (.6f + .4f * open);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var last = f.Target - Vector2.UnitX * r;
            for (int i = 1; i <= 28; i++)
            {
                float u = i * f.T / 28;
                var point = f.Target + new Vector2(2 * u - 1, sign * Sin(PI * u) * .59f * open) * r;
                Stroke(f.C, last, point, 15, Moss * f.Fade);
                Stroke(f.C, last, point, 4, Venom * f.Fade);
                if (i % 4 == 2)
                    f.C.Brush(Shard, point, point + new Vector2(2 * u - 1, sign) * (r * .35f * open),
                        13 * f.Scale, Venom * f.Fade);
                last = point;
            }
        }
        if (open <= 0) return;
        var extent = Vector2.UnitY * (r * open * .57f);
        f.C.Brush(Mist, f.Target - Vector2.UnitX * r, f.Target + Vector2.UnitX * r, extent.Y * 2, Venom * f.Fade);
        f.C.Brush(Shard, f.Target - extent, f.Target + extent, 39 * f.Scale, Void * f.Fade);
        f.C.Brush(Shard, f.Target - extent, f.Target + extent, 7 * f.Scale, Lime * f.Fade);
    }

    private static void Occultation(RangedFrame f)
    {
        bool solar = f.Art == RangedArt.Eclipse;
        var rim = solar ? Gold : Violet;
        float gain = Ease(0, .3f, f.T) * f.Fade;
        float radius = 65 * f.Scale * (.6f + .4f * gain);
        var focus = solar ? new Vector2(f.Target.X, f.Top + radius + 24 * f.Scale) : f.Target;
        if (gain <= 0) return;
        Glow(f.C, focus, (int)(radius * 3.2f), rim * gain);
        for (int i = 0; i < 32; i++)
        {
            float a = i * Tau / 32 + f.Time * (solar ? .52f : -2.4f);
            var axis = Ray(a);
            float ray = (i % 5 == 0 ? 1.77f : 1.23f) + .17f * Sin(4 * a + f.Time * 9);
            var end = focus + Ray(a + (solar ? .03f : .52f)) * (radius * ray);
            end.Y = Max(f.Top, end.Y);
            f.C.Brush(Shard, focus + axis * (radius * .8f), end, 14 * f.Scale, rim * gain);
        }
        // A crescent of light closes over the dark sun. Oblivion instead
        // strips fragments off the victim and folds them into a vortex.
        float cover = Ease(0, .89f, f.T);
        var shadow = focus - Vector2.UnitX * (radius * .87f * (1 - cover));
        for (int i = -18; i <= 18; i++)
        {
            float y = i / 18f;
            float w = radius * Sqrt(Max(0, 1 - y * y));
            var half = Vector2.UnitX * w;
            var centre = shadow + Vector2.UnitY * (radius * y);
            Stroke(f.C, centre - half, centre + half, (int)(radius / 9) + 1, Void * gain);
            if (solar)
            {
                var edge = focus + Vector2.UnitY * (radius * y);
                Stroke(f.C, centre + half, edge + half, (int)(radius / 9) + 1, Gold * gain);
            }
        }
        Ring(f.C, focus, new(radius), rim * gain, 4);
        for (int i = 0; i < 17; i++)
        {
            if (solar)
            {
                float x = i - 8;
                var start = focus + new Vector2(x * .1f, 1 - .007f * x * x) * radius;
                var end = Vector2.Lerp(start, f.Target + Vector2.UnitX * (x * 9 * f.Scale),
                    Ease(.49f + .028f * Abs(x), 1, f.T));
                var tint = i % 2 == 0 ? Gold : Void;
                f.C.Brush(Beam, start, end, (i % 2 == 0 ? 8 : 24) * f.Scale, tint * gain);
            }
            else
            {
                float u = (i * .618f + f.Time * 1.5f) % 1;
                float angle = i * 2.4f + u * 3.6f;
                var tail = focus + Ray(angle - .51f) * ((2.5f - u * 2.1f) * radius);
                var end = focus + Ray(angle) * ((2.2f - u * 2.1f) * radius);
                f.C.Brush(Shard, tail, end, 17 * f.Scale, Lilac * (gain * Sin(PI * u)));
            }
        }
    }

    private static void Siphon(RangedFrame f)
    {
        bool mana = f.Art == RangedArt.Siphon;
        var tint = mana ? Violet : new Color(233, 54, 117);
        // Braided tendrils first bind the victim. The luminous current then
        // runs backwards, leaving no health indicator unless the rules grant it.
        int segments = Math.Clamp((int)(Vector2.Distance(f.Hand, f.Target) / 17), 12, 56);
        float retreat = Ease(.18f, 1, f.Rest);
        float length = f.T * (1 - retreat);
        if (length <= 0) return;
        for (int strand = 0; strand < 3; strand++)
        {
            var last = f.Hand;
            for (int i = 1; i <= segments; i++)
            {
                float u = i * length / segments;
                float phase = u * (mana ? 21 : 8.6f) + f.Time * 10 + strand * Tau / 3;
                float swell = (mana ? 27 : 53 + strand * 14) * f.Scale * Sin(u * PI);
                var point = Vector2.Lerp(f.Hand, f.Target, u) + new Vector2(16 * Cos(phase) * Sin(u * PI), Sin(phase) * swell);
                point.Y = Max(f.Top + 5, point.Y);
                int width = (int)(((mana ? 8 : 12) + 5 * Cos(phase)) * f.Scale);
                Stroke(f.C, last, point, width + 5, Void * f.Fade);
                Stroke(f.C, last, point, width, tint * (.7f * f.Fade));
                float pulse = 1 - Ease(0, .16f, Abs(u - (1 - f.Rest * 1.27f + strand * .1f)));
                Stroke(f.C, last, point, 2 + (int)(6 * pulse), Paper * ((.51f + pulse * .49f) * f.Fade));
                last = point;
            }
            if (f.Rest > 0) continue;
            var barb = Ray(strand * Tau / 3 + f.Time * 6) * (41 * f.Scale);
            f.C.Brush(Shard, last + barb, last, 17 * f.Scale, tint);
            f.C.Brush(Beam, last + barb, last, 6 * f.Scale, Lilac);
        }
        if (f.Rest <= 0) return;
        for (int i = 0; i < 12; i++)
        {
            float u = Ease(i * .025f, .73f + i * .023f, f.Rest);
            var arc = new Trail(f.Target, f.Hand, new(0, Sin(i * 3.5f) * 112 * f.Scale));
            var head = arc.At(u);
            var tail = arc.At(Max(0, u - .13f));
            var opacity = Sin(PI * u);
            f.C.Brush(mana ? Shard : Plume, tail, head, 27 * f.Scale, tint * opacity);
            f.C.Brush(Beam, tail, head, 11 * f.Scale, Paper * opacity);
        }
    }

    private static void Tithe(RangedFrame f)
    {
        // A golden scale closes around the quarry. The token stream is a
        // visual signature of the Tollkeeper, not a change to inventory.
        var pivot = f.Target - Vector2.UnitY * (58 * f.Scale);
        float rise = Ease(0, .45f, f.T);
        Stroke(f.C, pivot, pivot + Vector2.UnitY * (146 * f.Scale * rise), 8, Gold * f.Fade);
        for (int side = -1; side <= 1; side += 2)
        {
            float tilt = .36f * Cos(f.T * PI) * (1 - f.Rest);
            var tip = pivot + Ray(tilt) * (side * 98 * rise * f.Scale);
            Stroke(f.C, pivot, tip, 12, Void * f.Fade);
            Stroke(f.C, pivot, tip, 6, Gold * f.Fade);
            var pan = tip + Vector2.UnitY * (104 * f.Scale * Ease(.2f, .8f, f.T));
            var edge = Vector2.UnitX * (48 * f.Scale * rise);
            Stroke(f.C, tip, pan + edge, 3, Gold * f.Fade);
            Stroke(f.C, tip, pan - edge, 3, Gold * f.Fade);
            f.C.Brush(Shard, pan - edge, pan + edge, 24 * f.Scale, Gold * f.Fade);
        }
        if (f.Rest <= 0) return;
        for (int i = 0; i < 13; i++)
        {
            float u = Ease(i * .025f, .7f + i * .025f, f.Rest);
            if (u is <= 0 or >= 1) continue;
            float height = Loft(f.Target, f.Hand, Sin(i * 2.4f) * 114 * f.Scale);
            var arc = new Trail(f.Target, f.Hand, new(0, -height));
            var p = arc.At(u);
            float width = 3 + 12 * Abs(Sin(i + u * 12));
            f.C.Brush(Beam, arc.At(Max(0, u - .2f)), p, 16 * f.Scale, Gold * .75f);
            f.C.Brush(Shard, p - Vector2.UnitY * 19, p + Vector2.UnitY * 19, width, Gold);
            Ring(f.C, p, new(width, 15), Gold);
        }
    }

    private static void Miasma(RangedFrame f)
    {
        bool rain = f.Art == RangedArt.Plague;
        float spread = Ease(0, .68f, f.T);
        float height = rain ? f.Top + 63 * f.Scale : f.Floor - 43 * f.Scale;
        var front = new Vector2(f.Target.X, height);
        var travel = new Trail(f.Hand, front, new Vector2(0, rain ? -Loft(f.Hand, front, 35) : 57));
        // Uneven eddies form a moving smoke front. Spores hang above the
        // fighters, while the thief's low fog spills over the floor and rises.
        for (int i = 0; i < 18; i++)
        {
            float phase = f.Time * 4 + i * 1.7f;
            float u = spread - i * .017f * (1 - spread);
            if (u <= 0) continue;
            var billow = travel.At(u) + new Vector2(108 * Sin(2.4f * i) * spread,
                13 * Cos(phase) - (rain ? 0 : (i % 5 * 13 + 115 * f.Rest))) * f.Scale;
            var size = new Vector2((43 + i % 4 * 13) * f.Scale * (1 + f.Rest), 10 * Sin(phase));
            f.C.Brush(Mist, billow - size, billow + size, size.X * 1.5f, Moss * (.95f * f.Fade));
            var crest = billow - Vector2.UnitY * (size.X * .25f);
            f.C.Brush(Mist, crest - size, crest + size, size.X, Venom * (.48f * f.Fade));
        }
        if (f.T < .4f) return;
        for (int i = 0; i < 26; i++)
        {
            float t = Ease(.4f + i % 7 * .064f, 1 + .26f * (i % 5) / 4, f.T + f.Rest * .44f);
            float drift = 11 * Sin(i + f.Time * 5);
            float x = f.Target.X + (99 * Sin(i * 2.4f) + drift) * f.Scale;
            float y = rain ? height + (f.Target.Y - height + i % 5 * 10) * t * t :
                height - (60 + i % 7 * 12) * t * f.Scale;
            y += (rain ? 1 : -1) * f.Rest * 86 * f.Scale;
            var head = new Vector2(x, y);
            var tail = head + new Vector2(drift, rain ? -49 : 29) * (t * f.Scale);
            f.C.Brush(Plume, tail, head, 19 * f.Scale, Venom * f.Fade);
            f.C.Brush(Shard, tail, head, 5 * f.Scale, Lime * f.Fade);
        }
    }

    private static void Brambles(RangedFrame f)
    {
        bool flower = f.Art == RangedArt.Bloom;
        var origin = new Vector2(f.Target.X, f.Floor);
        float grow = Ease(0, .74f, f.T);
        var sting = new Trail(f.Hand, f.Target, new(0, -Loft(f.Hand, f.Target, 89 * f.Scale)));
        for (int stem = -1; stem <= 1; stem++)
        {
            var last = flower ? origin : f.Hand;
            int samples = flower ? 22 : 42;
            for (int i = 1; i <= samples; i++)
            {
                float u = (float)i / samples * (flower ? grow : f.T);
                float bend = Sin(PI * u) * f.Scale;
                var point = flower ?
                    Vector2.Lerp(origin, f.Target, u) + new Vector2(102 * stem + 19 * Sin(u * 7), -61) * bend :
                    sting.At(u) + Vector2.UnitY * ((stem * 54 + Sin(9 * u) * 13) * bend);
                point.Y = Max(f.Top + 5, point.Y);
                var axis = point - last;
                if (axis.LengthSquared() < .001f) continue;
                axis.Normalize();
                int w = (int)((17 - 10 * u) * f.Scale);
                Stroke(f.C, last, point, w + 4, Moss * f.Fade);
                Stroke(f.C, last, point, w / 3, Venom * f.Fade);
                if (i % 5 == 3)
                {
                    var barb = point + (new Vector2(axis.Y, -axis.X) * (i % 2 == 0 ? 21 : -21) - axis * 25) * f.Scale;
                    f.C.Brush(Shard, point, barb, 12 * f.Scale, Venom * f.Fade);
                }
                last = point;
            }
            if (flower) continue;
            var spike = sting.Tangent(f.T) * (78 * f.Scale);
            f.C.Brush(Shard, last - spike, last, 26 * f.Scale, Venom * f.Fade);
            f.C.Brush(Shard, last - spike * .8f, last, 9 * f.Scale, Lime * f.Fade);
        }
        float open = Ease(flower ? .66f : .91f, 1, f.T);
        if (open <= 0) return;
        for (int i = 0; i < 21; i++)
        {
            float angle = i * 2.4f + open * .72f + f.Rest;
            float radius = flower ? 115 - i * 3 : 72 + 33 * Sin(i);
            var axis = Ray(angle) * f.Scale;
            var end = f.Target + axis * (radius * open + 74 * f.Rest);
            var root = f.Target + axis * (132 * f.Rest);
            float width = f.Scale * (flower ? 55 - i * 1.8f : 13);
            var petal = flower && i >= 9 ? new Color(225, 59, 113) : Venom;
            f.C.Brush(Shard, root, end, width + 6, Moss * f.Fade);
            f.C.Brush(Shard, root, end, width, petal * f.Fade);
            f.C.Brush(Beam, root, end, 5 * f.Scale, Lime * f.Fade);
        }
    }
}
