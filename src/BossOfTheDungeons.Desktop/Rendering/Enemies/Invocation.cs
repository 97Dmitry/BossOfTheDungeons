using BossOfTheDungeons.Desktop.Rendering.Ranged;
using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Trail;
using static System.MathF;

namespace BossOfTheDungeons.Desktop.Rendering.Enemies;

// Only the release point freezes in flight. Secondary emitters (palm,
// chimney, scales) stay attached to their own joints as the arm recovers.
internal static class Invocation
{
    private static Vector2 Axis(float angle) => new(Cos(angle), Sin(angle));

    public static void Draw(RangedFrame f, EnemyKind kind)
    {
        float release = Pose.Ease(0, .16f, f.Age + f.Clip.Flight);
        float gain = Pose.Ease(0, .35f, f.Wind) * (1 - release);
        if (!f.Primary || gain <= 0) return;
        var c = f.C;
        var p = f.Hand;
        float turn = f.Wind + .26f * release;
        float s = f.Scale;
        float open = Pose.Ease(0, .95f, f.Wind);

        void Ray(Vector2 root, Vector2 tip, float width, Color color)
        {
            if (tip.Y < f.Top && root.Y > f.Top)
                tip = Vector2.Lerp(root, tip, (root.Y - f.Top) / (root.Y - tip.Y));
            if (root.Y >= f.Top) c.Brush(BrushKind.Shard, root, tip, s * width, color * gain);
        }

        switch (kind)
        {
            case EnemyKind.Oracle:
                {
                    var halo = f.Joint(.59f, .18f);
                    var palm = f.Joint(.38f, .36f);
                    for (int i = 0; i < 12; i++)
                    {
                        var r = Axis(i * Tau / 12 + turn) * s;
                        Ray(halo + r * 42, halo + r * (50 + 34 * open), 8, Gold);
                    }
                    new Trail(palm, p, new(0, -58 * s)).Ribbon(c, f.Wind, .58f, 6, Gold, gain);
                    Glow(c, p, (int)(68 * s), Gold * (open * gain));
                    break;
                }
            case EnemyKind.Leech:
                {
                    // A foreshortened maw. The two rows open, then bite inwards.
                    float gape = Sin(PI * f.Wind);
                    for (int i = 0; i < 18; i++)
                    {
                        var r = Axis(i * Tau / 18 + .24f * turn) * new Vector2(25, 34) * s;
                        var root = p + r * (1 + .26f * gape);
                        var tip = p + r * (.24f + .56f * gape) + new Vector2(-4, 3) * s;
                        Ray(root, tip, 10, i % 2 == 0 ? Paper : Gold);
                    }
                    var jewel = f.Joint(.832f, .162f);
                    new Trail(jewel, p, new(14 * s, -15 * s)).Ribbon(c, f.Wind, .65f, 5, Color.YellowGreen, gain);
                    break;
                }
            case EnemyKind.Kiln:
                for (int i = 0; i < 12; i++)
                {
                    var axis = Axis(i * Tau / 12 - turn) * s;
                    Stroke(c, p + 42 * axis, p + 53 * axis, (int)(10 * s), Gold * (.8f * gain));
                }
                Ring(c, p, new Vector2(41 * s), Color.OrangeRed * gain);
                for (int i = 0; i < 8; i++)
                {
                    float age = (i / 8f + turn * .76f) % 1;
                    var vent = i % 2 == 0 ? f.Joint(.30f, .10f) : f.Joint(.21f, .39f);
                    var steam = vent + new Vector2(27 * Sin(i + age * 5), -115 * age) * s;
                    steam.Y = Max(steam.Y, f.Top);
                    c.Brush(BrushKind.Mist, vent, steam, 42 * s, Muted * (.61f * gain * Sin(PI * age)));
                }
                if (!c.ReduceFlashes) c.Fire(p - Vector2.UnitY * (74 * s * open), p, 67 * s, f.Time, gain);
                break;
            case EnemyKind.Wisp:
                for (int i = 0; i < 16; i++)
                {
                    var r = Axis(i * Tau / 16 - turn * 2) * s;
                    Ray(p + r * 18, p + r * ((i % 2 == 0 ? 44 : 72) * open + 19), 12, Teal);
                }
                Ray(p - Vector2.UnitY * (27 * s), p + Vector2.UnitY * (27 * s), 26 - 19 * open, Ink);
                break;
            case EnemyKind.Astronomer:
                for (int i = 0; i < 3; i++)
                {
                    var major = Axis(i * PI / 3 + turn * .74f) * ((43 + open * 26) * s);
                    var minor = new Vector2(-major.Y, major.X) * .32f;
                    Vector2 Orbit(float a) => p + major * Cos(a) + minor * Sin(a);
                    var last = Orbit(0);
                    for (int k = 1; k <= 28; k++)
                    {
                        var next = Orbit(k * Tau / 28);
                        if (Min(next.Y, last.Y) >= f.Top) Stroke(c, last, next, 2, Gold * (.82f * gain));
                        last = next;
                    }
                    var star = Orbit(turn * 5 + i * 2);
                    if (star.Y > f.Top + 8)
                        c.Gem((int)star.X, (int)star.Y, (int)(7 * s), (i == 1 ? Teal : Paper) * gain);
                }
                break;
            case EnemyKind.Namesake:
                // Lines of script lift from the open pages and peel away.
                for (int i = 0; i < 12; i++)
                {
                    float t = (turn * .7f + i / 12f) % 1;
                    var glyph = p + new Vector2((i % 4 - 1.5f) * 23 - 57 * t * t, 3 - 95 * t) * s;
                    if (glyph.Y < f.Top + 9) continue;
                    var stem = new Vector2(1 + i % 3, 10) * s;
                    var arm = new Vector2((i % 2 == 0 ? 9 : -9), i % 3 * 5 - 4) * s;
                    var tint = Gold * (gain * Sin(PI * t));
                    Stroke(c, glyph - stem, glyph + stem, 2, tint);
                    Stroke(c, glyph - stem, glyph + arm, 2, tint);
                    Stroke(c, glyph + arm, glyph + stem * (i % 2), 2, tint);
                }
                break;
            case EnemyKind.Gardener:
                for (int i = 0; i < 14; i++)
                {
                    var r = Axis(i * 2.4f + turn * .9f);
                    var petal = p + r * (i < 7 ? 63 : 37) * open * s;
                    Ray(petal, p, i < 7 ? 24 : 17, i < 7 ? Color.MediumVioletRed : Color.HotPink);
                    Ray(p, petal, 5, Gold);
                }
                break;
            case EnemyKind.Iva:
                for (int i = 0; i < 8; i++)
                {
                    var r = Axis(i * PI / 4) * ((i % 2 == 0 ? 98 : 62) * s * open);
                    Ray(p, p + r, 19, Gold);
                    Ray(p, p + r * .86f, 7, Paper);
                }
                Glow(c, p, (int)(94 * s), Paper * (gain * open));
                break;
            case EnemyKind.Tollkeeper:
                for (int side = -1; side <= 1; side += 2)
                {
                    var pan = f.Joint(.835f + side * .079f, .56f);
                    Glow(c, pan, (int)(55 * s), Teal * gain);
                    for (int i = 0; i < 5; i++)
                    {
                        float t = (i * .2f + turn) % 1;
                        var coin = new Trail(pan, p, new(side * 20 * s, -42 * s)).At(t);
                        Ring(c, coin, new Vector2(2 + 5 * Abs(Cos(t * 9)), 8) * s, Gold * (gain * Sin(PI * t)), 2);
                    }
                }
                break;
            case EnemyKind.Ringer:
                var bell = f.Joint(.47f, .132f);
                new Trail(bell, p, new(-17, 9)).Ribbon(c, f.Wind, .7f, 9, Color.MediumPurple, gain);
                for (int i = 0; i < 3; i++)
                {
                    float t = (turn + i / 3f) % 1;
                    var centre = p + new Vector2(-24, 51) * (t * s);
                    Ring(c, centre, new Vector2(33 + 42 * t, 14 + 10 * t) * s, Gold * (Sin(t * PI) * gain));
                }
                break;
        }
    }
}
