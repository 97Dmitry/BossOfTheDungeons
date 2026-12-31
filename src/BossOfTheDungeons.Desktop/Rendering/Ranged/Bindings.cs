using Microsoft.Xna.Framework;
using static System.MathF;
using static BossOfTheDungeons.Desktop.Rendering.Ranged.BrushKind;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Pose;
using static BossOfTheDungeons.Desktop.Rendering.Trail;

namespace BossOfTheDungeons.Desktop.Rendering.Ranged;

// Restraints spread over the victim or compress the space around it.
// No independent projectile continues after the binding takes hold.
internal static class Bindings
{
    private static readonly Color Steel = new(111, 152, 187), Silk = new(192, 212, 252), Amethyst = new(173, 91, 254);

    public static void Draw(RangedFrame f)
    {
        if (f.Charging)
        {
            if (!f.Primary) return;
            var colour = f.Art switch
            {
                RangedArt.Web => Silk,
                RangedArt.Fetters => Gold,
                RangedArt.Exile => Amethyst,
                _ => Teal
            };
            for (int i = 0; i < 6; i++)
            {
                var arm = Ray(i * PI / 3 - f.Wind);
                var edge = f.Hand + arm * (86 - 52 * f.Wind) * f.Scale;
                f.C.Brush(Shard, edge, f.Hand + arm * (9 * f.Scale), 13, colour * f.Wind);
                Stroke(f.C, edge, f.Hand + Ray((i + 1) * PI / 3 - f.Wind) * (86 - 52 * f.Wind) * f.Scale, 2, colour * f.Wind);
            }
            return;
        }
        switch (f.Art)
        {
            case RangedArt.Web: SilkNet(f); break;
            case RangedArt.Fetters: Irons(f); break;
            case RangedArt.Exile: Rift(f); break;
            case RangedArt.HeavyAir: Pressure(f); break;
            case RangedArt.Slow: Clock(f); break;
        }
    }

    private static Vector2 Ray(float a) => new(Cos(a), Sin(a));

    private static void SilkNet(RangedFrame f)
    {
        var path = new Trail(f.Hand, f.Target, -Vector2.UnitY * (48 * f.Scale));
        var centre = path.At(f.T);
        float open = Ease(0, .85f, f.T);
        float reach = (18 + 123 * open) * f.Scale * (1 - .41f * Ease(0, .48f, f.Rest));
        float angle = 2.4f * f.T + f.Rest * .18f;
        const int threads = 11;
        for (int j = 0; j < threads; j++)
        {
            float a = angle + j * Tau / threads;
            var root = Ray(a) * reach * (.94f + .06f * Sin(5 * j));
            var other = Ray(a + Tau / threads) * reach * (.94f + .06f * Sin(5 * ((j + 1) % threads)));
            Stroke(f.C, centre, centre + root, 3, Silk * (.96f * f.Fade));
            for (int k = 1; k <= 4; k++)
            {
                float radius = k * .235f;
                var mid = centre + (root + other) * (.427f * radius);
                Stroke(f.C, centre + root * radius, mid, 2, Silk * (.8f * f.Fade));
                Stroke(f.C, mid, centre + other * radius, 2, Silk * (.8f * f.Fade));
            }
            f.C.Brush(Shard, centre + root * .74f, centre + root * 1.07f, 11 * f.Scale, Teal * f.Fade);
        }
        path.Ribbon(f.C, f.T, .5f, 4, Silk, .72f * (1 - Ease(0, .3f, f.Rest)));
    }

    private static void Irons(RangedFrame f)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var anchor = new Vector2(f.Target.X + side * f.Scale * 149, f.Floor - 3);
            float travel = Ease(.21f, 1, f.T);
            var grip = f.Target + new Vector2(-side * 53, side * 21) * f.Scale;
            var line = new Trail(anchor, grip, new Vector2(side * 29, -(1 - travel) * 55) * f.Scale);
            f.C.Brush(Shard, anchor - Vector2.UnitX * 50, anchor + Vector2.UnitX * 50, 11, Gold * f.Fade);
            int links = 13;
            for (int j = 0; j < links; j++)
            {
                float t = travel - (float)j / links;
                if (t <= 0) break;
                var point = line.At(t);
                var dir = line.Tangent(t);
                var rim = new Vector2(dir.Y, -dir.X) * ((j % 2 == 0 ? 8 : 3) * f.Scale);
                var shaft = dir * (12 * f.Scale);
                for (int n = -1; n <= 1; n += 2)
                {
                    var bend = point + rim * n;
                    Stroke(f.C, point - shaft, bend, 7, Ink * f.Fade);
                    Stroke(f.C, bend, point + shaft, 7, Ink * f.Fade);
                    Stroke(f.C, point - shaft, bend, 4, Steel * f.Fade);
                    Stroke(f.C, bend, point + shaft, 3, (n < 0 ? Paper : Brass) * f.Fade);
                }
            }
            var head = line.At(travel);
            var size = new Vector2(32, 45) * f.Scale * Ease(0, .22f, f.T);
            Ring(f.C, head, size, Ink * f.Fade, 12);
            Ring(f.C, head, size, Gold * f.Fade, 6);
            Ring(f.C, head, size * .85f, Steel * f.Fade, 3);
        }
    }

    private static void Clock(RangedFrame f)
    {
        var axis = Vector2.Lerp(f.Hand, f.Target, 1 - Pow(1 - f.T, 2));
        float radius = f.Scale * (33 + 85 * f.T) * (1 - .45f * f.Rest);
        float angle = -PI / 2 + 5.2f * (1 - Pow(1 - f.T, 3));
        Ring(f.C, axis, new Vector2(radius), Steel * f.Fade, 4);
        for (int j = 0; j < 24; j++)
        {
            var dir = Ray(j * Tau / 24);
            f.C.Brush(Shard, axis + dir * radius * (j % 2 == 0 ? .79f : .91f), axis + dir * radius,
                j % 2 == 0 ? 10 : 4, Gold * f.Fade);
        }
        f.C.Brush(Shard, axis - Ray(angle) * radius * .15f, axis + Ray(angle) * radius * .92f, 14 * f.Scale, Teal * f.Fade);
        f.C.Brush(Shard, axis, axis + Ray(angle / 6) * radius * .67f, 13 * f.Scale, Paper * f.Fade);
        if (f.Rest > 0) Glow(f.C, axis, (int)radius, Teal * f.Fade);
    }

    private static void Pressure(RangedFrame f)
    {
        for (int j = 0; j < 4; j++)
        {
            float press = Ease(j * .086f, 1, f.T);
            float height = MathHelper.Lerp(f.Top + 23, f.Target.Y + (82 - j * 38) * f.Scale, press);
            float gain = press * f.Fade;
            var centre = new Vector2(f.Target.X, height);
            var size = new Vector2(132, 35 - 23 * press) * f.Scale;
            Ring(f.C, centre, size, Teal * gain, 4);
            for (int i = -1; i <= 1; i++)
            {
                var mid = centre + new Vector2(95 * i, 13) * f.Scale;
                f.C.Brush(Beam, mid - Vector2.UnitY * 55, mid, 11 * f.Scale, Teal * gain);
                Stroke(f.C, mid - new Vector2(13), mid, 4, Paper * gain);
                Stroke(f.C, mid + new Vector2(13, -13), mid, 4, Paper * gain);
            }
        }
    }

    private static void Rift(RangedFrame f)
    {
        // Two portals close on the hero. Slivers lift out of the narrowing seam.
        float p = Ease(.08f, .52f, f.T) * (1 - Ease(.58f, 1, f.T));
        float gain = Ease(0, .26f, f.T) * f.Fade;
        float half = (f.Floor - f.Top - 27) * .5f;
        var centre = new Vector2(f.Target.X, f.Floor - half - 6);
        for (int i = -1; i <= 1; i += 2)
        {
            var door = centre + new Vector2(i * p * 118 * f.Scale, 0);
            var reach = Vector2.UnitY * half;
            f.C.Brush(Beam, door - reach, door + reach, 99 * f.Scale, Ink * gain);
            f.C.Brush(Shard, door - reach, door + reach, 39 * f.Scale, Amethyst * gain);
            f.C.Brush(Shard, door - reach, door + reach, 7 * f.Scale, Paper * gain);
            for (int k = 0; k < 13; k++)
            {
                float offset = (k * .618f + f.Time * .79f) % 1;
                var end = door + new Vector2(i * 42 * Sin(offset * PI + k), half * (1 - 2 * offset));
                f.C.Brush(Shard, end + new Vector2(-i * 13, 30), end, 12, Amethyst * gain);
            }
        }
    }
}
