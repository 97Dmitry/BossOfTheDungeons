using BossOfTheDungeons.Desktop.Rendering.Ranged;
using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Pose;
using static BossOfTheDungeons.Desktop.Rendering.Ranged.BrushKind;
using static BossOfTheDungeons.Desktop.Rendering.Trail;
using static System.MathF;

namespace BossOfTheDungeons.Desktop.Rendering.Enemies;

// Invocation animates the open book, flower and scales. Their contents
// detach at release and all reach the chest at the recorded strike.
internal static class RelicImpact
{
    private static readonly Color Thorn = new(70, 116, 37), Leaf = new(177, 235, 83),
        Rose = new(255, 116, 190), Scarlet = new(206, 29, 49), Wine = new(77, 13, 30);

    public static bool Draw(RangedFrame f)
    {
        if (f.Art != RangedArt.Arcane) return false;
        switch (f.Clip.Foe)
        {
            case EnemyKind.Gardener: Briar(f); break;
            case EnemyKind.Namesake: Pages(f); break;
            case EnemyKind.Tollkeeper: Coins(f); break;
            default: return false;
        }
        return true;
    }

    private static Vector2 Axis(float angle) => new(Cos(angle), Sin(angle));

    private static void Briar(RangedFrame f)
    {
        float s = f.Scale * Ease(.26f, 1, f.Wind);
        var path = new Trail(f.Hand, f.Target, new(0, -Loft(f.Hand, f.Target, 44 * s)));
        var dir = path.Tangent(f.T) * s;
        var side = new Vector2(-dir.Y, dir.X);
        var tip = path.At(f.T) + dir * (92 * (1 - f.T));
        float a = f.Wind * (1 - Ease(.08f, .59f, f.Rest));
        if (!f.C.ReduceFlashes) f.C.Brush(Beam, tip - dir * 233, tip, 56 * s, Thorn * (.72f * a));
        f.C.Brush(Shard, tip - dir * 191, tip, 21 * s, Thorn * a);
        f.C.Brush(Shard, tip - dir * 94, tip, 16 * s, Leaf * a);
        for (int i = 0; i < 10; i++)
        {
            var root = tip - dir * (43 + 13 * i);
            var offset = side * ((i % 2 == 0 ? 1 : -1) * (31 + 14 * Sin(f.Time * 13 + i)));
            var point = root + offset - dir * (i < 5 ? 13 : 44);
            f.C.Brush(Shard, root, point, (i < 5 ? 12 : 26) * s, (i < 5 ? Rose : Leaf) * a);
            f.C.Brush(Shard, root, point, 5 * s, (i < 5 ? Paper : Thorn) * a);
        }
        if (f.Age < 0) return;
        // The bud bursts open, shedding petals well beyond the hooked barbs.
        for (int i = 0; i < 17; i++)
        {
            var ray = Axis(i * 2.4f);
            float reach = Ease(0, .66f, f.Rest) * (91 + i % 4 * 19);
            var petal = f.Target + (ray * reach + Vector2.UnitY * (40 * f.Rest)) * s;
            if (petal.Y > f.Floor) continue;
            f.C.Brush(Shard, f.Target, petal, 11 * s, Thorn * f.Fade);
            var edge = Axis(i * 2.4f + 2 * f.Rest) * (24 * s);
            f.C.Brush(Shard, petal - edge, petal + edge, 18 * s, (i % 3 == 0 ? Leaf : Rose) * f.Fade);
        }
    }

    private static void Pages(RangedFrame f)
    {
        float s = f.Scale * Ease(.19f, .96f, f.Wind);
        if (s <= 0) return;
        for (int i = -1; i <= 1; i++)
        {
            float t = f.T + i * .29f * f.T * (1 - f.T);
            var path = new Trail(f.Hand, f.Target, new(0, -Loft(f.Hand, f.Target, (37 + i * 94) * s)));
            var p = path.At(t) + new Vector2(-32, i * 24) * (s * (1 - t));
            p.Y = Max(f.Top + 48 * s, p.Y);
            float a = f.Wind * (1 - Ease(0, .3f, f.Rest));
            if (a <= 0) break;
            var x = Axis(i * .49f + .56f * Sin(11 * f.Time + i)) * s;
            var y = new Vector2(-x.Y, x.X);
            x *= .34f + .66f * Abs(Cos(f.Time * 8 + i));
            var tail = path.At(Max(0, t - .22f));
            if (!f.C.ReduceFlashes) f.C.Brush(Beam, tail, p, 45 * s, Scarlet * (.84f * a));
            // Bend the vellum in strips. Gold strokes follow the same fold.
            for (int j = -6; j <= 6; j++)
            {
                var row = p + y * (j * 6) + x * (7 * Sin(j * .46f + f.Time * 13));
                Stroke(f.C, row - 28 * x, row + 28 * x, (int)Ceiling(7 * s), Scarlet * a);
                if (Abs(j) == 6) Stroke(f.C, row - 27 * x, row + 27 * x, 3, Gold * a);
                else if (j % 2 == 0)
                {
                    for (int k = -2; k <= 2; k++)
                    {
                        var glyph = row + x * (k * 8);
                        Stroke(f.C, glyph - y * 4, glyph + y * 4, 2, Gold * a);
                        Stroke(f.C, glyph - y * 4, glyph + x * 6 + y * ((k + j) % 4), 2, Paper * a);
                    }
                }
            }
        }
        if (f.Age < 0) return;
        for (int i = 0; i < 21; i++)
        {
            var ray = Axis(i * 2.4f);
            var p = f.Target + (ray * (120 + i % 5 * 9) * Ease(0, .92f, f.Rest) + Vector2.UnitY * (54 * f.Rest)) * s;
            if (p.Y > f.Floor || p.Y < f.Top + 20) continue;
            var edge = Axis(i + 8 * f.Rest) * (s * 17);
            f.C.Brush(Shard, p - edge, p + edge, 16 * s, (i % 3 == 0 ? Wine : Scarlet) * f.Fade);
            Stroke(f.C, p, p + edge * .66f, 2, Gold * f.Fade);
        }
    }

    private static void Coins(RangedFrame f)
    {
        float s = f.Scale * Ease(.37f, 1, f.Wind);
        if (s <= 0) return;
        for (int i = -3; i <= 3; i++)
        {
            float t = f.T + i * .17f * f.T * (1 - f.T);
            var path = new Trail(f.Hand, f.Target, new(0, -Loft(f.Hand, f.Target, (42 + i * 41) * s)));
            var p = path.At(t) + new Vector2(-48 + i * i * 5, i * 14) * (s * (1 - t));
            if (!f.C.ReduceFlashes && f.Age < 0)
                f.C.Brush(Beam, path.At(Max(0, t - .18f)), p, 14 * s, Gold * (.76f * f.Wind));
            if (f.Age >= 0)
            {
                // Ricochet off the armour, then bounce once on the paving.
                float h = (i * 43 - 122) * f.Rest + 414 * f.Rest * f.Rest;
                p.X += (i * 57 + 18) * s * f.Rest;
                p.Y += s * h;
                if (p.Y > f.Floor - 15 * s) p.Y = f.Floor - 15 * s - (p.Y - f.Floor + 15 * s) * .23f;
            }
            p.Y = Max(f.Top + 20 * s, p.Y);
            float a = f.Wind * f.Fade;
            float face = .15f + .85f * Abs(Cos(f.Time * 15 + i));
            var x = Axis(i * .26f + f.Time * 3) * s;
            var y = new Vector2(-x.Y, x.X);
            x *= face;
            for (int j = -5; j <= 5; j++)
            {
                var row = p + y * (j * 3);
                var edge = x * Sqrt(270 - j * j * 9);
                Stroke(f.C, row - edge, row + edge + y * 2, 4, Brass * a);
                Stroke(f.C, row - edge, row + edge, 3, Gold * a);
            }
            f.C.Brush(Shard, p - y * 12, p + y * 12, 14 * face * s, Ink * a);
            Stroke(f.C, p - x * 8, p + x * 8, 3, Ink * a);
        }
    }
}
