using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Trail;

namespace BossOfTheDungeons.Desktop.Rendering.Enemies;

internal static class ClawImpact
{
    internal const int Count = 3;

    // Follow the three leading talons in the air. When they touch, the cuts
    // stay on the defender instead of following the retreating paw.
    public static void Draw(EnemyFrame f)
    {
        bool heavy = f.Clip.Move == Move.Slam;
        bool tear = f.Clip.Move == Move.Bleed;
        var ember = tear ? new Color(251, 38, 51) : new Color(255, 104, 49);
        float fade = 1 - Pose.Ease(tear ? .21f : .12f, .43f, f.Age);
        for (int i = 0; i < Count; i++)
        {
            if (f.Age < .075f)
            {
                float t = f.Clip.Hit + f.Age;
                float air = Pose.Ease(.08f, .75f, f.T) * (1 - Pose.Ease(-.04f, .075f, f.Age));
                Vector2 tip = f.Path.Claw(i, t);
                Vector2 root = f.Path.Claw(i, t - .075f);
                new Trail(root, tip, new Vector2(-4, 0)).Ribbon(f.C, 1, 1, (int)(6 * f.Scale), ember, air);
                Glow(f.C, tip, (int)(27 * f.Scale), Canvas.Gold * air);
            }
            float head = Pose.Ease(-.103f + .006f * i, .089f + .006f * i, f.Age);
            if (head <= 0) continue;
            var pivot = Vector2.Lerp(f.Path.Claw(i, f.Clip.Hit), f.Target, .72f);
            var cut = Scar(f.Clip.Move, pivot, f.Scale, i);
            Incise(f.C, cut, head, fade, ember, f.Scale * (heavy ? 1.18f : 1));
            if (f.Age < 0 || f.C.ReduceFlashes) continue;
            var t0 = f.Age / .43f;
            for (int j = 0; j < 5; j++)
            {
                var drift = new Vector2(-42 - j * 23, -148 + (i * 13 + j * 7) % 17 * 15);
                var p = cut.At(.35f + .105f * j) + f.Scale * t0 * (drift + Vector2.UnitY * (173 * t0));
                Stroke(f.C, p, p - drift * (.065f * f.Scale), 2 + j % 3, (tear ? ember : Canvas.Gold) * fade);
            }
        }
        if (heavy && f.Age > .085f) Scatter(f);
    }

    private static void Scatter(EnemyFrame f)
    {
        float t = (f.Age - .085f) / .345f;
        var foot = new Vector2(f.Target.X, f.Floor);
        for (int j = 0; j < 17; j++)
        {
            float speed = (68 + j * 57 % 104) * (j % 2 == 0 ? 1 : -1);
            float lift = (19 + j * 47 % 45) * 4 * t * (1 - t);
            var p = foot + new Vector2(speed * t, -lift) * f.Scale;
            f.C.Gem((int)p.X, (int)p.Y, 3 + j % 4, (j % 3 == 0 ? Canvas.Gold : Canvas.Paper) * (.8f - .8f * t));
        }
    }

    internal static Trail Scar(Move? move, Vector2 pivot, float scale, int index)
    {
        float angle = move switch { Move.Slam => .29f, Move.Bleed => 1.03f, _ => .72f };
        var down = new Vector2(-MathF.Sin(angle), MathF.Cos(angle));
        var across = new Vector2(down.Y, -down.X);
        var centre = pivot + scale * ((index - 1) * 23 * across - 14 * Vector2.UnitX);
        float reach = (index == 1 ? 122 : 103) * scale;
        return new(centre - down * reach, centre + down * reach, across * (-15 * scale));
    }

    private static void Incise(Canvas c, Trail cut, float head, float fade, Color ember, float scale)
    {
        for (int layer = 0; layer < 3; layer++)
        {
            var color = layer switch { 0 => new Color(44, 9, 15), 1 => ember, _ => new Color(255, 244, 202) };
            float width = scale * (layer switch { 0 => 20, 1 => 14, _ => 6 });
            var last = cut.From;
            for (int j = 1; j <= 18; j++)
            {
                float u = head * j / 18;
                var point = cut.At(u);
                float taper = MathF.Sin(MathF.PI * (u - head / 36) / head);
                Stroke(c, last, point, (int)(width * taper * MathF.Sqrt(head * fade)), color * fade);
                last = point;
            }
        }
    }
}
