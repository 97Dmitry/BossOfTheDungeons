using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Trail;

namespace BossOfTheDungeons.Desktop.Rendering;

internal static class SpellTrail
{
    private static bool Chime(ActionClip clip) => clip.Move == Move.Toll ||
        clip.Skill is SkillId.Overtone or SkillId.Vespers or SkillId.Requiem;

    private static bool Drain(ActionClip clip) => clip.Move is Move.Collect or Move.Siphon || clip.Skill == SkillId.Drain;

    public static void Cast(Canvas c, ActionClip clip, Vector2 source, Vector2 target, Color tint, float t)
    {
        if (clip.Move == Move.Shock || clip.Skill is SkillId.Storm or SkillId.Sparks or SkillId.Lance)
        {
            Bolt(c, source, target, tint, t, clip.Skill == SkillId.Lance);
            return;
        }
        if (Chime(clip))
        {
            for (int i = 0; i < 3; i++)
            {
                float f = t - i * .12f;
                if (f <= 0) break;
                var point = Vector2.Lerp(source, target, f);
                var radius = new Vector2(18, 60) * (.55f + f);
                Ring(c, point, radius, tint * (.98f - i * .24f), 5 - i);
                if (i == 0) Ring(c, point, radius * .87f, Paper, 2);
            }
            return;
        }

        bool rain = clip.Skill is SkillId.Plague or SkillId.Nightfall or SkillId.HeavyAir;
        bool fire = tint == Color.OrangeRed;
        float loft = Loft(source, target, rain ? 174 : fire ? 86 : 52);
        var path = new Trail(source, target, new Vector2(0, -loft));
        var tip = path.At(t);
        if (rain)
        {
            for (int i = -2; i <= 2; i++)
            {
                float phase = t - Math.Abs(i) * .046f;
                if (phase <= 0) continue;
                var drop = path with { To = target + new Vector2(i * 42, -Math.Abs(i) * 11) };
                drop.Ribbon(c, phase, .16f, 6, tint);
                Glow(c, drop.At(phase), 30, tint);
            }
            return;
        }
        if (fire)
        {
            var dir = path.Tangent(t);
            var side = new Vector2(-dir.Y, dir.X);
            path.Ribbon(c, t, .31f, 29, Color.OrangeRed);
            for (int i = 0; i < 13; i++)
            {
                float f = (i * .618f + t * 1.8f) % 1;
                Vector2 ember = path.At(Math.Max(0, t - f * .24f)) +
                    side * (MathF.Sin(i * 5) * (12 + f * 27));
                Stroke(c, ember, ember - dir * (19 - f * 14), 3, Gold * (1 - f));
            }
            Glow(c, tip, 94, Color.OrangeRed);
            Glow(c, tip, 46, Color.Yellow);
            Glow(c, tip, 25, Paper);
            c.Gem((int)tip.X, (int)tip.Y, 9, Paper);
            return;
        }

        path.Ribbon(c, t, .26f, 11, tint);
        Glow(c, tip, 67, tint);
        bool dark = Drain(clip) || clip.Move is Move.Eclipse or Move.Oblivion;
        c.Gem((int)tip.X, (int)tip.Y, dark ? 15 : 10, dark ? Ink : Paper);
        for (int i = 0; i < 3; i++)
        {
            float angle = t * 9 + i * MathF.Tau / 3;
            var point = tip + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 27;
            c.Gem((int)point.X, (int)point.Y, 5, tint);
        }
        if (dark) Ring(c, tip, new Vector2(18), tint);
    }

    private static void Bolt(Canvas c, Vector2 source, Vector2 target, Color tint, float t, bool lance)
    {
        // Grow one stable set of branches. A moving, re-randomised line would
        // strobe during slow playback and could touch a target before its hit.
        var path = new Trail(source, target, new Vector2(0, lance ? 0 : -Loft(source, target, 61)));
        int segments = Math.Clamp((int)(Vector2.Distance(source, target) / 30), 8, 36);
        var last = source;
        for (int i = 1; i <= segments; i++)
        {
            float u = (float)i / segments;
            var point = path.At(u);
            if (i < segments)
                point.Y += MathF.Sin(i * 5.2f + target.X) * (i % 2 == 0 ? 25 : -17);
            float progress = Math.Clamp(t * segments - i + 1, 0, 1);
            var end = Vector2.Lerp(last, point, progress);
            Stroke(c, last, end, lance ? 11 : 7, tint * .74f);
            if (!c.ReduceFlashes) Stroke(c, last, end, 3, Paper);
            if (progress < 1) break;
            if (i % 4 == 2 && i < segments - 1)
            {
                var branch = point + new Vector2(15, i % 8 == 2 && point.Y >= 282 ? -39 : 39);
                Stroke(c, point, branch, 3, tint);
                Stroke(c, branch, branch + new Vector2(-11, branch.Y - point.Y), 2, tint * .72f);
                Glow(c, point, 45, tint * .58f);
            }
            last = point;
        }
        if (lance) path.Ribbon(c, t, .25f, 11, Paper);
    }

    public static void After(Canvas c, ActionClip clip, Vector2 source, Vector2 target, Color tint, float age)
    {
        if (Drain(clip))
        {
            // The dark charge unravels back to the hand. Only the combat
            // result can grant health or mana, so no recovery glyph is drawn.
            for (int i = 0; i < 3; i++)
            {
                float t = (age - .032f * i) / .36f;
                if (t is < 0 or > 1) continue;
                var wisp = new Trail(target, source, new Vector2(0, 55 - 45 * i));
                float amount = 1 - Pose.Ease(.78f, 1, t);
                wisp.Ribbon(c, t, .24f, 7, tint, amount);
                Glow(c, wisp.At(t), 42, tint * amount);
            }
            return;
        }
        float fade = 1 - Pose.Ease(.025f, .27f, age);
        if (fade <= 0) return;
        if (Chime(clip) || clip.Skill is SkillId.Slow or SkillId.HeavyAir)
            Ring(c, target, new Vector2(32 + age * 330), tint * fade);
        if (clip.Skill is SkillId.Smite or SkillId.Sanctuary)
        {
            var vertical = new Vector2(0, 1);
            var horizontal = new Vector2(49, 0);
            var centre = target - vertical * 50;
            Stroke(c, target - vertical * 145, target + vertical * 89, 11, Gold * fade);
            Stroke(c, centre - horizontal, centre + horizontal, 8, Paper * fade);
            Glow(c, centre, 62, Gold * fade);
        }
    }
}
