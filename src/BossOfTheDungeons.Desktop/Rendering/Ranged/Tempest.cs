using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Pose;
using static BossOfTheDungeons.Desktop.Rendering.Trail;
using static System.MathF;

namespace BossOfTheDungeons.Desktop.Rendering.Ranged;

internal static class Tempest
{
    private static readonly Color Sky = new(55, 190, 255), Iris = new(135, 101, 255),
        Ice = new(184, 255, 255), Amber = new(255, 143, 45);

    public static void Draw(RangedFrame f)
    {
        switch (f.Art)
        {
            case RangedArt.Storm:
            case RangedArt.Shock: Lightning(f); break;
            case RangedArt.Sparks: Sparks(f); break;
            case RangedArt.Arcane:
            case RangedArt.Lance: Spear(f); break;
            case RangedArt.Sanctuary: Cathedral(f); break;
            default: Chimes(f); break;
        }
    }

    private static Vector2 Axis(float angle) => new(Cos(angle), Sin(angle));

    // Grow a conductor towards its endpoint. The bends stay in place as the
    // leader advances. Forks are attached to a specific bend, even on replay.
    private static void Arc(Canvas c, Vector2 start, Vector2 end, float top, float seed, float progress,
        Color tint, float gain, bool fork = false)
    {
        if (progress <= 0 || gain <= 0) return;
        float length = Vector2.Distance(start, end);
        if (length < 1) return;
        int n = Math.Clamp((int)(length / 15), 6, 64);
        var dir = (end - start) / length;
        var normal = new Vector2(-dir.Y, dir.X);
        var previous = start;
        for (int i = 1; i <= n; i++)
        {
            float u = (float)i / n;
            float part = Math.Clamp(progress * n - i + 1, 0, 1);
            if (part <= 0) break;
            float bend = Sin(i * 1.59f + seed) + .61f * Sin(i * 2.85f - seed) + 1.52f * Sin(i * .49f + seed);
            var point = Vector2.Lerp(start, end, u) + normal * (Math.Min(16, length * .045f) * bend * Sin(PI * u));
            point.Y = Math.Max(top, point.Y);
            var next = Vector2.Lerp(previous, point, part);
            if (!fork)
            {
                c.Brush(BrushKind.Beam, previous, next, 32, tint * (.74f * gain));
                Stroke(c, previous, next, 9, tint * (.53f * gain));
            }
            Stroke(c, previous, next, fork ? 2 : 4, (fork ? tint : Ice) * gain);
            if (!fork && i % 9 == 4 && i < n - 2 && part >= 1)
            {
                float extent = Math.Min(105, length * .24f);
                var branch = next + extent * (dir * .7f + normal * (i % 18 == 4 ? -1 : 1));
                branch.Y = Math.Clamp(branch.Y, top, start.Y + 155);
                Arc(c, next, branch, top, seed + i, (progress - u) * 7, Ice, .87f * gain, true);
            }
            previous = next;
        }
    }

    private static void Lightning(RangedFrame f)
    {
        bool shock = f.Art == RangedArt.Shock;
        var color = shock ? Iris : Sky;
        float s = f.Scale;
        if (f.Primary)
        {
            float size = f.Wind * (1 - Ease(0, .8f, f.T)) * s;
            for (int i = 0; i < 7; i++)
            {
                var end = f.Hand + Axis(i * Tau / 7 + f.Time * 2) * ((78 + i % 3 * 14) * size);
                end.Y = Math.Max(f.Top, end.Y);
                Arc(f.C, f.Hand, end, f.Top, i * 4, 1, color, size, true);
                f.C.Brush(BrushKind.Beam, f.Hand, end, 12 * size, Ice * size);
            }
        }
        if (f.Charging) return;
        float spread = Ease(.02f, .8f, f.T);
        var crown = new Vector2(f.Target.X - 46 * f.Direction * s, f.Top + 35 * s);
        // Storm branches overhead and descends onto each enemy. A hostile
        // shock instead follows the shortest route straight into the hero.
        var source = shock ? f.Hand : crown;
        float seed = 41 + f.Slot * 17 + f.Hit;
        float gain = 1 - Ease(0, .64f, f.Rest);
        if (!shock)
        {
            Arc(f.C, f.Hand, crown, f.Top, seed, spread, Iris, gain * .78f);
            Glow(f.C, crown, 100, Sky * (spread * gain * .76f));
        }
        float leader = shock ? f.T : Math.Max(0, (f.T - .72f) / .28f);
        Arc(f.C, source, f.Target, f.Top, -seed, leader, color, gain);
        if (f.Age < 0) return;
        for (int i = 0; i < 6; i++)
        {
            var tip = f.Target + Axis(i * Tau / 6 + seed) * (125 * s * Ease(0, .68f, f.Rest));
            tip.Y = Math.Clamp(tip.Y, f.Top, f.Floor);
            Arc(f.C, f.Target, tip, f.Top, i, 1, Ice, f.Fade, true);
        }
    }

    private static void Spear(RangedFrame f)
    {
        bool lance = f.Art == RangedArt.Lance;
        var c = f.C;
        float s = f.Scale;
        float gain = f.Wind * (1 - Ease(0, .52f, f.Rest));
        var target = f.Target;
        var path = new Trail(f.Hand, target, -Vector2.UnitY * (lance ? 0 : Loft(f.Hand, target, 65 * s)));
        var tip = path.At(f.T);
        var dir = path.Tangent(f.T);
        var side = new Vector2(-dir.Y, dir.X);
        var shaft = dir * (s * f.Wind * (lance ? 196 : 103));
        // Form the weapon in front of the palm, then accelerate on release.
        tip += shaft * (.62f * (1 - f.T));
        var tail = tip - shaft;
        var guard = tip - shaft * .47f;
        var light = lance ? Sky : Iris;
        if (lance && !f.Charging)
        {
            Arc(c, f.Hand, guard, f.Top, 16, 1, Sky, gain * .85f);
            c.Brush(BrushKind.Beam, f.Hand, guard, 46, Sky * (gain * .56f));
        }
        for (int i = 0; i < 4; i++)
        {
            float angle = (lance ? 0 : f.Time * 10) + i * PI * .5f;
            var wing = guard + side * (Cos(angle) * s * (lance ? 47 : 36)) - dir * (Sin(angle) * 11);
            var root = lance ? wing - shaft * .13f + (wing - guard) * .32f : wing - shaft * .52f;
            c.Brush(BrushKind.Beam, root - dir * (85 * f.T), wing, 27, light * (.8f * gain));
            c.Brush(BrushKind.Shard, root, lance ? tip - shaft * .14f : wing + shaft * .16f, 14 * s, Ice * gain);
            if (lance) Stroke(c, wing, guard, 3, Gold * gain);
        }
        c.Brush(BrushKind.Beam, tail - shaft * .48f, tip, 76 * s, light * gain);
        c.Brush(BrushKind.Shard, tail, tip, (lance ? 18 : 42) * s, light * gain);
        c.Brush(BrushKind.Shard, tail, tip, 10 * s, Color.White * gain);
        if (lance)
        {
            c.Brush(BrushKind.Shard, guard, tip, 35 * s, Ice * gain);
            c.Brush(BrushKind.Shard, guard + side * 4, tip, 10 * s, Sky * gain);
        }
        if (f.Age >= 0) Scatter(f, light);
    }

    private static void Sparks(RangedFrame f)
    {
        if (f.Charging)
        {
            if (!f.Primary) return;
            for (int i = 0; i < 20; i++)
            {
                float t = (f.Wind + i * .38197f) % 1;
                var dir = Axis(i * 2.4f);
                var start = f.Hand + dir * (108 * f.Scale * (1 - t));
                f.C.Brush(BrushKind.Beam, start, start - dir * 28, 8, Gold * (f.Wind * Sin(PI * t)));
            }
            return;
        }
        for (int i = 0; i < 16; i++)
        {
            float t = Math.Clamp(f.T * (1 + i * .019f) - i * .019f, 0, 1);
            float h = (i * 83 % 213 - 108) * f.Scale;
            var arc = new Trail(f.Hand, f.Target, new Vector2(0, -Loft(f.Hand, f.Target, h)));
            var tip = arc.At(t);
            var tail = arc.At(Math.Max(0, t - .11f - i % 4 * .04f));
            var color = i % 3 == 0 ? Sky : Amber;
            float gain = 1 - Ease(0, .16f, f.Rest);
            f.C.Brush(BrushKind.Beam, tail, tip, 15, color * gain);
            f.C.Brush(BrushKind.Shard, Vector2.Lerp(tail, tip, .62f), tip, 6, Paper * gain);
        }
        if (f.Age >= 0) Scatter(f, Gold);
    }

    private static void Scatter(RangedFrame f, Color tint)
    {
        for (int i = 0; i < 21; i++)
        {
            float t = f.Rest;
            var velocity = Axis(i * 2.4f) * (80 + i % 7 * 18) * f.Scale;
            var end = f.Target + velocity * (t * (2 - t));
            end.Y += 82 * f.Scale * t * t;
            if (end.Y < f.Top || end.Y > f.Floor) continue;
            f.C.Brush(BrushKind.Shard, end - velocity * .25f, end, 8 * f.Scale,
                (i % 3 == 0 ? Paper : tint) * f.Fade);
        }
    }

    private static void Cathedral(RangedFrame f)
    {
        float s = f.Scale;
        float gain = f.Wind * f.Fade;
        // A pointed vault rises out of two buttresses. Narrow lancet windows
        // inside the vault fill with light before the centre shaft drops.
        float height = (f.Floor - f.Top - 12) * Ease(0, .63f, f.T);
        var foot = new Vector2(f.Target.X, f.Floor);
        var apex = foot - Vector2.UnitY * height;
        var c = f.C;
        if (f.Primary)
        {
            float a = f.Wind * (1 - Ease(0, .6f, f.T));
            var h = Vector2.UnitX * (53 * s * a);
            var v = Vector2.UnitY * (74 * s * a);
            c.Brush(BrushKind.Shard, f.Hand - v, f.Hand + v, 14 * s, Gold * a);
            c.Brush(BrushKind.Shard, f.Hand - h - v * .32f, f.Hand + h - v * .32f, 11 * s, Paper * a);
            Glow(c, f.Hand, 98, Gold * a);
        }
        if (height <= 0) return;
        for (int i = -1; i <= 1; i++)
        {
            float width = (i == 0 ? 96 : 35) * s;
            var basePoint = foot + Vector2.UnitX * (43 * s * i);
            var peak = i == 0 ? apex : basePoint - Vector2.UnitY * (height * .69f);
            float a = i == 0 ? gain : .64f * gain;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var x = Vector2.UnitX * (sign * width);
                var sill = basePoint + x;
                var spring = Vector2.Lerp(sill, peak + x, .58f);
                Stroke(c, sill, spring, 4, Gold * a);
                c.Brush(BrushKind.Beam, sill, spring, 24 * s, Amber * (.65f * a));
                var last = spring;
                for (int j = 1; j <= 10; j++)
                {
                    float t = j / 10f;
                    var point = Vector2.Lerp(spring, peak, t) + x * (t * (1 - t));
                    Stroke(c, last, point, 3, Paper * a);
                    last = point;
                }
            }
            c.Brush(BrushKind.Beam, peak, basePoint, 105 * s, Gold * (a * .36f));
        }

        float beam = Ease(.57f, 1, f.T);
        var end = Vector2.Lerp(apex, foot, beam);
        c.Brush(BrushKind.Beam, apex, end, 98 * s, Amber * gain);
        c.Brush(BrushKind.Shard, apex, end, 18 * s, Paper * gain);
        float y = height * .37f;
        var centre = apex + Vector2.UnitY * y;
        var arm = Vector2.UnitX * (67 * s * beam);
        c.Brush(BrushKind.Shard, centre - arm, centre + arm, 16 * s, Paper * gain);
        if (f.Age >= 0)
        {
            var radius = new Vector2(146, 23) * (s * Ease(0, .67f, f.Rest));
            Ring(c, foot, radius, Gold * gain, 4);
            Scatter(f, Gold);
        }
    }

    private static void Chimes(RangedFrame f)
    {
        bool funeral = f.Art == RangedArt.Requiem;
        var brass = f.Art switch
        {
            RangedArt.Overtone => Sky,
            RangedArt.Vespers => Gold,
            RangedArt.Toll => new Color(217, 154, 255),
            _ => Iris
        };
        var pivot = funeral ? new Vector2(f.Target.X, f.Top + 8) :
            new Vector2(f.Hand.X + f.Direction * 44 * f.Scale, Max(f.Top + 7, f.Hand.Y - 94 * f.Scale));
        if (f.Primary || funeral) Bell(f, pivot, brass, funeral);
        if (f.Charging) return;
        var source = funeral ? pivot + Vector2.UnitY * (94 * f.Scale) : f.Hand;
        // The compression travels at the leading edge. Trailing harmonics
        // follow with a phase lag, passing through the victim as they fade.
        int voices = f.Art == RangedArt.Overtone ? 6 : 3;
        for (int i = 0; i < voices; i++)
        {
            float phase = f.T + f.Rest * .35f - i * .57f / voices;
            if (phase <= 0) break;
            float gain = Ease(0, .1f, phase) * f.Fade * (1 - i * .65f / voices);
            var centre = Vector2.Lerp(source, f.Target, phase);
            float span = Math.Min(centre.Y - f.Top, f.Floor - centre.Y);
            float radius = Math.Min(span, (38 + phase * 101) * f.Scale);
            var size = new Vector2(.24f * radius, radius);
            if (funeral) size = new Vector2((72 + phase * 92) * f.Scale, radius * .21f);
            // The near lip carries the energy. Trailing filaments are out
            // of phase, giving each front a curved, receding cross section.
            var dir = funeral ? Vector2.UnitY : Vector2.UnitX * f.Direction;
            var transverse = new Vector2(dir.Y, -dir.X) * (funeral ? size.X : size.Y);
            float depth = funeral ? size.Y : size.X;
            float sweep = phase * 7 + i;
            for (int j = -11; j <= 11; j++)
            {
                float v = j / 11f;
                float k = 1 - v * v;
                float reach = k * (56 + 23 * Sin(11 * v - sweep)) * f.Scale;
                var point = centre + transverse * v - dir * (depth * v * v);
                var tail = point - dir * reach + transverse * (.19f * Sin(sweep - v * 3));
                f.C.Brush(BrushKind.Beam, tail, point, 34 * f.Scale, brass * (.44f * gain * k));
                if (j == 11) break;
                float w = (j + 1) / 11f;
                var next = centre + transverse * w - dir * (depth * w * w);
                Stroke(f.C, point, next, 10, brass * (gain * k));
                Stroke(f.C, point, next, 3, Paper * (gain * k));
                if (j % 4 == 0) f.C.Brush(BrushKind.Shard, tail, point, 6, Paper * (.73f * gain * k));
            }
        }
        if (f.Age >= 0) Scatter(f, brass);
    }

    private static void Bell(RangedFrame f, Vector2 pivot, Color brass, bool funeral)
    {
        float s = f.Scale * (funeral ? 1.42f : 1);
        float a = f.Wind * (1 - Ease(.15f, .93f, f.T));
        if (a <= 0) return;
        float rotation = f.Direction * (.44f * Sin(f.Wind * PI * .5f) * Cos(f.T * 7) * (1 - f.T));
        var across = Axis(rotation) * s;
        var down = new Vector2(-across.Y, across.X);
        var c = f.C;
        var root = pivot + down * 18;
        var mouth = root + down * 68;
        Glow(c, root + down * 43, 107, brass * (.52f * a));
        Stroke(c, pivot, root, 6, Gold * a);
        for (int i = 0; i <= 18; i++)
        {
            float t = i / 18f;
            float width = 7 + 16 * Sqrt(Min(1, t * 5)) + 21 * Pow(t, 6);
            var centre = Vector2.Lerp(root, mouth, t);
            var side = across * width;
            Stroke(c, centre - side, centre + side, (int)Ceiling(5 * s), Ink * a);
            if (i is 3 or 5 or 14) Stroke(c, centre - side, centre + side, 2, brass * a);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var edge = centre + sign * side;
                Stroke(c, edge, edge + down * 4, 4, brass * a);
            }
            c.Brush(BrushKind.Beam, centre - side * .7f, centre, 8, brass * (.67f * a));
        }
        var emblem = root + down * 37;
        c.Brush(BrushKind.Shard, emblem - down * 14, emblem + down * 14, 14 * s, Gold * a);
        Stroke(c, emblem - across * 11, emblem + across * 11, 3, Paper * a);
        Stroke(c, mouth - across * 44, mouth + across * 44, 5, Paper * a);
        var tongue = mouth + down * 14 - across * (29 * Sin(2 + f.T * 11));
        Stroke(c, mouth, tongue, 5, brass * a);
        c.Gem((int)tongue.X, (int)tongue.Y, (int)(8 * s), Gold * a);
    }
}
