using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Trail;

namespace BossOfTheDungeons.Desktop.Rendering;

internal static class WeaponTrail
{
    // At impact the tip passes through the target. Only the thinning edge
    // remains as the hand starts to lower, including on the reverse cut.
    public static void Blade(Canvas c, ActionClip clip, Vector2 hand, Vector2 target, Color tint, float t, int hit)
    {
        float side = clip.Direction;
        float gain = 1 - Pose.Ease(1, 1.24f, t);
        bool heavy = clip.Style is AttackStyle.Overhead or AttackStyle.Crush;
        if (clip.Style == AttackStyle.Bite)
        {
            // Both jaws close on one point.
            for (int sign = -1; sign <= 1; sign += 2)
                new Trail(hand + new Vector2(0, sign * 18), target, new Vector2(side * 20, sign * 32))
                    .Ribbon(c, t, .54f, 9, tint, gain);
            return;
        }

        // Secondary targets of a sweep (also possible with the Fan support)
        // are struck by a travelling edge beyond the reach of the weapon.
        if (Math.Abs(target.X - hand.X) > 242)
        {
            var wave = new Trail(hand, target, new Vector2(0, clip.Skill == SkillId.Sunder ? 78 : 24));
            float stage = t <= 1 ? t : 1 + (t - 1) * 186 / Math.Abs(target.X - hand.X);
            wave.Ribbon(c, stage, .37f, 8, tint, gain);
            var centre = wave.At(stage);
            float scale = Pose.Ease(0, .34f, t);
            float direction = Math.Sign(target.X - hand.X);
            var wing = new Vector2(-direction * 36, 82) * scale;
            var curve = new Vector2(direction * 36, 0) * scale;
            new Trail(centre + wing, centre + new Vector2(wing.X, -wing.Y), curve)
                .Ribbon(c, 1, 1, 11, tint, gain);
            return;
        }

        float slope = hit % 2 == 0 ? 1 : -1;
        var bend = clip.Style switch
        {
            AttackStyle.Rush or AttackStyle.Thrust => new Vector2(0, -6),
            AttackStyle.Cleave => new Vector2(side * 12, 38),
            _ when heavy => new Vector2(side * 26, -Loft(hand, target, 100)),
            _ => new Vector2(side * 23, -Loft(hand, target, 53 * slope))
        };
        var cut = new Trail(hand, target, bend);
        cut.Ribbon(c, t, heavy ? .78f : .63f, heavy ? 23 : 14, tint, gain);
        Glow(c, cut.At(t), heavy ? 58 : 36, tint * (.75f * gain));
    }

    public static void Chain(Canvas c, Vector2 hand, Vector2 target, float t, Color tint)
    {
        var path = new Trail(hand, target, new Vector2(0, 29 + 44 * (1 - t)));
        var tip = path.At(t);
        int links = Math.Clamp((int)(Vector2.Distance(hand, tip) / 17), 1, 64);
        var previous = hand;
        for (int i = 1; i <= links; i++)
        {
            var p = path.At(t * i / links);
            Stroke(c, previous, p, 12, Ink);
            Stroke(c, previous, p, 8, Gold);
            if ((i & 1) == 0)
                Stroke(c, Vector2.Lerp(previous, p, .26f), Vector2.Lerp(previous, p, .74f), 4, Ink);
            else Stroke(c, previous, p, 3, Paper);
            previous = p;
        }
        var dir = path.Tangent(t);
        var cross = new Vector2(dir.Y, -dir.X);
        var barb = tip - dir * 16 + cross * 22;
        Stroke(c, tip - dir * 26, tip, 9, tint);
        Stroke(c, tip, barb, 8, tint);
        Stroke(c, barb, barb - dir * 14 - cross * 6, 5, Paper);
        Glow(c, tip, 34, tint);
    }

    public static void Fracture(Canvas c, Vector2 point, Color tint, float age)
    {
        float spread = Pose.Ease(0, .13f, age);
        float gain = 1 - Pose.Ease(.08f, .29f, age);
        if (gain <= 0) return;
        // The fracture branches away from the contact, leaving the centre
        // free for the ordinary damage burst and the defender's silhouette.
        for (int i = 0; i < 6; i++)
        {
            float angle = i * MathF.Tau / 6 + .21f;
            var n = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * spread;
            var side = new Vector2(n.Y, -n.X);
            var branch = point + 69 * n + 21 * side;
            var tip = point + (113 + i % 3 * 10) * n;
            Stroke(c, point + n * 14, branch, 8, Ink * gain);
            Stroke(c, branch, tip, 5, Ink * gain);
            Stroke(c, point + n * 14, branch, 4, tint * gain);
            Stroke(c, branch, tip, 2, tint * gain);
            Stroke(c, branch, branch + n * 17 + side * 24, 2, tint * gain);
        }
    }

    public static void Arrow(Canvas c, ActionClip clip, Vector2 hand, Vector2 target, Color tint, float t, int hit)
    {
        bool shard = clip.Move == Move.GlassHail || clip.Skill == SkillId.Needles;
        float height = clip.Skill switch
        {
            SkillId.Pin => 22,
            SkillId.Volley => 118,
            SkillId.Needles => 50 - hit * 48,
            _ => shard ? 105 : 59
        };
        var arc = new Trail(hand, target, new Vector2(0, -Loft(hand, target, height)));
        var tip = arc.At(t);
        var dir = arc.Tangent(t);
        var cross = new Vector2(dir.Y, -dir.X);
        float size = shard ? 56 : 92;
        var tail = tip - dir * size;
        arc.Ribbon(c, t, .24f, 5, tint, .52f);
        Stroke(c, tail, tip, 7, Ink);
        Stroke(c, tail, tip, 3, Paper);
        for (int side = -1; side <= 1; side += 2)
        {
            var barb = tip - dir * (shard ? 35 : 17) + cross * (side * 8);
            Stroke(c, tip, barb, 5, tint);
            if (shard) Stroke(c, tail, barb, 3, tint);
            else
                for (int i = 0; i < 3; i++)
                {
                    var feather = tail + dir * (13 + 6 * i);
                    Stroke(c, feather, feather - dir * 12 + cross * (side * 8), 4, Coral);
                }
        }
        Glow(c, tip, 34, tint);
    }
}
