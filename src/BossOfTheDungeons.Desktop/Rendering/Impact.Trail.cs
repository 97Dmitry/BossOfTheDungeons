using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

// A stroke is fully determined by the two joint positions and the clip clock.
// Bend is the offset at mid-flight. Every path reaches the target at t = 1.
internal readonly record struct Trail(Vector2 From, Vector2 To, Vector2 Bend)
{
    public Vector2 At(float t) => Vector2.Lerp(From, To, t) + Bend * (4 * t * (1 - t));

    public static float Loft(Vector2 from, Vector2 target, float height)
    {
        // The room stage is shallower. Bound the whole parabola below the
        // player panels, even for an arrow fired from a raised bow.
        if (target.Y >= 380 || height <= 0) return height;
        const float ceiling = 218;
        float a = MathF.Sqrt(Math.Max(0, from.Y - ceiling));
        float b = MathF.Sqrt(Math.Max(0, target.Y - ceiling));
        return Math.Min(height, (a + b) * (a + b) * .25f);
    }

    public Vector2 Tangent(float t)
    {
        var velocity = To - From + Bend * (4 - 8 * t);
        return velocity.LengthSquared() < .001f ? Vector2.UnitX : Vector2.Normalize(velocity);
    }

    // Canvas.Line starts at one edge. Centre it so a thin highlight follows
    // a broad outer stroke in either direction, including mirrored attacks.
    public static void Stroke(Canvas c, Vector2 a, Vector2 b, int width, Color color)
    {
        if (width <= 0 || color.A == 0) return;
        var d = b - a;
        if (d.LengthSquared() < .001f) return;
        d.Normalize();
        var offset = new Vector2(d.Y, -d.X) * (width * .5f);
        c.Line(a + offset - d, b + offset + d, width, color);
    }

    public static void Glow(Canvas c, Vector2 position, int radius, Color tint)
    {
        if (!c.ReduceFlashes) c.Light((int)position.X, (int)position.Y, radius, tint);
    }

    public void Ribbon(Canvas c, float head, float length, int width, Color tint, float opacity = 1)
    {
        if (head <= 0 || opacity <= 0) return;
        // Paint a continuous rim and only then the core. Painting each
        // segment separately leaves a dark seam across the highlight.
        const int steps = 18;
        Span<Vector2> points = stackalloc Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
            points[i] = At(Math.Max(0, head - i * length / steps));
        for (int layer = 0; layer < (c.ReduceFlashes ? 2 : 3); layer++)
        {
            var color = layer switch { 0 => tint * .20f, 1 => tint * .9f, _ => Paper };
            for (int i = 1; i <= steps; i++)
            {
                if (points[i] == points[i - 1]) break;
                float u = (i - .5f) / steps;
                float gain = (1 - u * u) * opacity;
                int w = (int)(width * gain * (.22f + .78f * Pose.Ease(0, .21f, u)));
                int weight = layer switch { 0 => w + 6, 1 => w, _ => w / 3 };
                Stroke(c, points[i - 1], points[i], Math.Max(1, weight), color * gain);
            }
        }
    }

    public static void Ring(Canvas c, Vector2 centre, Vector2 radius, Color tint, int width = 3)
    {
        var previous = centre + new Vector2(radius.X, 0);
        const int steps = 30;
        for (int i = 1; i <= steps; i++)
        {
            float angle = i * MathF.Tau / steps;
            var point = centre + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            Stroke(c, previous, point, width, tint);
            previous = point;
        }
    }
}
