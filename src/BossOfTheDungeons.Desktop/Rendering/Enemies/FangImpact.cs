using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Pose;
using static BossOfTheDungeons.Desktop.Rendering.Ranged.BrushKind;
using static BossOfTheDungeons.Desktop.Rendering.Trail;
using static System.MathF;

namespace BossOfTheDungeons.Desktop.Rendering.Enemies;

// The mouth (or branch) follows its joint throughout the attack. Punctures
// and torn silk stay at the victim's position when the attacker pulls away.
internal static class FangImpact
{
    private static readonly Color Ivory = new(252, 221, 165), Bone = new(156, 99, 69),
        Blood = new(191, 30, 46), Thorn = new(111, 63, 28), Moss = new(152, 178, 59),
        Venom = new(166, 244, 36), Silk = new(197, 182, 232), Shell = new(94, 41, 101);

    public static void Draw(EnemyFrame f)
    {
        switch (f.Kind)
        {
            case EnemyKind.Hound: Hound(f); break;
            case EnemyKind.Viper: Viper(f); break;
            case EnemyKind.Leech: Maw(f); break;
            case EnemyKind.Chimera: Chimera(f); break;
            case EnemyKind.Widow: Widow(f); break;
            case EnemyKind.Briar: Briar(f); break;
        }

        if (f.Age < 0) return;
        switch (f.Clip.Move)
        {
            case Move.Feed: DrawBack(f); break;
            case Move.Poison: Splinters(f, Venom, true); break;
            case Move.Bleed: Splinters(f, Blood, true); break;
        }
    }

    // A ridge on the outside of each curved tooth catches the light.
    private static void Fang(EnemyFrame f, Vector2 root, Vector2 tip, Vector2 bow,
        float width, Color shell, Color ridge, float opacity)
    {
        if (opacity <= 0) return;
        var curve = new Trail(root, tip, bow);
        for (int layer = 0; layer < 3; layer++)
        {
            var last = root;
            var color = layer switch { 0 => Ink, 1 => shell, _ => ridge };
            for (int i = 1; i <= 10; i++)
            {
                float t = i * .1f;
                var point = curve.At(t);
                if (layer == 2) point += bow * (.27f * (1 - t));
                int w = Math.Max(1, (int)(f.Scale * width * (1.07f - t * t)));
                Stroke(f.C, last, point, layer switch { 0 => w + 2, 1 => w, _ => Math.Max(1, w / 4) }, color * opacity);
                last = point;
            }
        }
    }

    private static void Hound(EnemyFrame f)
    {
        bool tear = f.Clip.Move == Move.Bleed;
        float gain = Ease(0, .35f, f.T) * (1 - Ease(.025f, .15f, f.Age));
        if (gain <= 0) return;
        // The hinge closes in the mesh. Catch the light on the upper and
        // lower canines, then draw the punctures back with the head.
        var upper = f.Path.Joint(.956f, .564f);
        var lower = f.Path.Joint(.918f, .725f);
        var bite = (upper + lower) / 2;
        Fang(f, upper, bite + new Vector2(4, 5) * f.Scale, new(-5, 0), 9, Bone, Ivory, gain);
        Fang(f, lower, bite - new Vector2(4, 6) * f.Scale, new(-3, 0), 7, Bone, Ivory, gain);
        Glow(f.C, bite, (int)(39 * f.Scale), Ivory * (gain * f.T));
        if (tear && f.Age >= 0)
            for (int i = -1; i <= 1; i++)
            {
                var off = Vector2.UnitX * (i * 13 * f.Scale);
                f.C.Brush(Plume, bite + off, f.Target + off, f.Scale * 16, Blood * gain);
            }
    }

    private static void Viper(EnemyFrame f)
    {
        float gain = Ease(0, .31f, f.T) * (1 - Ease(.03f, .19f, f.Age));
        if (gain <= 0) return;
        bool venom = f.Clip.Move == Move.Poison;
        float pierce = Ease(.18f, 1, f.T);
        var contact = Vector2.Lerp(f.Source, f.Target, pierce);
        var axis = Vector2.Normalize(new Vector2(-.34f - (1 - pierce), 1));
        for (int i = -1; i <= 1; i += 2)
        {
            var offset = new Vector2(16, 5) * (i * f.Scale);
            var root = f.Source + offset - Vector2.UnitY * (18 * f.Scale);
            var tip = contact + offset + axis * (f.Scale * (17 + 13 * pierce));
            Fang(f, root, tip, new Vector2(-9, -3) * f.Scale, 18, Ivory, Paper, gain);
            if (venom)
            {
                f.C.Brush(Plume, root, tip, f.Scale * 12, Venom * gain);
                Glow(f.C, tip, (int)(41 * f.Scale), Venom * (.64f * gain));
            }
        }
        if (f.Clip.Move == Move.Strike)
        {
            var end = contact + new Vector2(-41, 13 * Sin(f.T * 10)) * f.Scale;
            Stroke(f.C, f.Source, end, 4, Coral * gain);
            for (int side = -1; side <= 1; side += 2)
                Stroke(f.C, end, end + new Vector2(-19, 9 * side) * f.Scale, 2, Coral * gain);
        }
    }

    private static void Maw(EnemyFrame f)
    {
        float grip = Ease(.4f, 1, f.T) * (1 - Ease(.05f, .18f, f.Age));
        float gain = Ease(0, .45f, f.T) * (1 - Ease(.07f, .21f, f.Age));
        if (gain <= 0) return;
        // The circular mouth turns as the hooks bite inwards. Release them
        // towards the moving head as it pulls away from the torso.
        var bite = Vector2.Lerp(f.Source, f.Target, grip);
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Tau / 12 + .49f * grip;
            var axis = new Vector2(Cos(angle), Sin(angle)) * f.Scale;
            var hook = new Vector2(-axis.Y, axis.X);
            var root = f.Source + axis * (32 + 11 * grip);
            var tip = bite + axis * (25 - 18 * grip + i % 2 * 6);
            Fang(f, root, tip, hook * 7, 11, Bone, Ivory, gain);
        }
        if (f.Age >= 0) Splinters(f, Blood, true);
    }

    private static void Chimera(EnemyFrame f)
    {
        // The winged lion rakes downwards. Three ember trails curl off the
        // claws and continue falling after the paw has left the target.
        float gain = Ease(0, .3f, f.T) * (1 - Ease(.06f, .32f, f.Age));
        if (gain <= 0) return;
        float rake = Ease(.53f, 1, f.T);
        var paw = Vector2.Lerp(f.Source, f.Target, rake);
        var sweep = new Vector2(-.75f, 1) * f.Scale;
        for (int i = -1; i <= 1; i++)
        {
            var offset = new Vector2(19, 12) * (i * f.Scale);
            var root = paw + offset - sweep * (78 + 12 * i);
            var tip = paw + offset + sweep * (69 * Ease(0, .09f, f.Age));
            if (!f.C.ReduceFlashes)
                f.C.Fire(root, tip, 35 * f.Scale, f.T * .23f + Max(0, f.Age) + i * .07f + .1f, gain * .78f);
            var arc = new Trail(root, tip, new Vector2(12, 9) * f.Scale);
            arc.Ribbon(f.C, 1, 1, 11, Color.OrangeRed, gain);
            f.C.Brush(Shard, arc.At(.68f), tip, 13 * f.Scale, Ivory * gain);
        }
        if (f.Age >= 0) Splinters(f, Gold, false);
    }

    private static void Widow(EnemyFrame f)
    {
        bool venom = f.Clip.Move == Move.Poison;
        float gain = Ease(0, .28f, f.T) * (1 - Ease(.08f, .29f, f.Age));
        float close = Ease(.41f, 1, f.T);
        var press = Vector2.Lerp(f.Source, f.Target, close);
        var tooth = venom ? Venom : Silk;
        for (int side = -1; side <= 1; side += 2)
        {
            var baseJoint = f.Source + new Vector2(9, side * 12) * f.Scale;
            var elbow = press + new Vector2(-5, side * (43 - 21 * close)) * f.Scale;
            var tip = press + new Vector2(-21, -side * (15 * close - 8)) * f.Scale;
            Fang(f, baseJoint, elbow, new Vector2(1, side * 8) * f.Scale, 13, Shell, Silk, gain);
            Fang(f, elbow, tip, new Vector2(-9, 0) * f.Scale, 12, Shell, tooth, gain);
            if (venom)
                f.C.Brush(Plume, elbow, tip, 12 * f.Scale, Venom * gain);
        }

        // Silk sticks at contact. Slack arcs spring tight between radial
        // threads before the web tears away towards the retreating mandibles.
        if (f.Age < 0) return;
        float unfold = Ease(0, .13f, f.Age);
        float release = Ease(.16f, .41f, f.Age);
        float fade = 1 - release;
        var centre = Vector2.Lerp(f.Target, f.Source, release * .47f);
        var extent = new Vector2(79, 91) * (f.Scale * unfold * (1 - .5f * release));
        var last = centre + extent * Vector2.UnitX;
        for (int i = 1; i <= 8; i++)
        {
            float angle = i * (PI / 4);
            var point = centre + new Vector2(Cos(angle), Sin(angle)) * extent;
            Stroke(f.C, centre, point, 2, Silk * fade);
            for (int ring = 1; ring <= 3; ring++)
            {
                var a = Vector2.Lerp(centre, last, ring * .3f);
                var b = Vector2.Lerp(centre, point, ring * .3f);
                var mid = Vector2.Lerp((a + b) * .5f, centre, .24f - .15f * unfold);
                Stroke(f.C, a, mid, 2, tooth * (.8f * fade));
                Stroke(f.C, mid, b, 2, Silk * (.8f * fade));
            }
            last = point;
        }
    }

    private static void Briar(EnemyFrame f)
    {
        bool hook = f.Clip.Move == Move.Bleed;
        bool bind = f.Clip.Move == Move.Feed;
        float gain = Ease(0, .22f, f.T) * (1 - Ease(.13f, .4f, f.Age));
        float extension = Ease(0, 1, f.T) * (1 - Ease(.1f, .39f, f.Age));
        int fingers = bind ? 2 : 3;
        for (int j = 0; j < fingers; j++)
        {
            float side = bind ? 2 * j - 1 : j - 1;
            var root = f.Source + Vector2.UnitY * (side * 14 * f.Scale);
            var last = root;
            var bend = new Vector2(-28, side * (bind ? 74 : 32) + (hook ? -36 : 0)) * f.Scale;
            var end = f.Target + new Vector2(bind ? -49 : -18, side * (bind ? -19 : 23)) * f.Scale;
            var branch = new Trail(root, end, bend);
            for (int i = 1; i <= 21; i++)
            {
                float t = i * extension / 21;
                var point = branch.At(t);
                var axis = branch.Tangent(t);
                var normal = new Vector2(axis.Y, -axis.X);
                point += normal * (5 * Sin(t * 14 - f.T * 6) * Sin(PI * t) * f.Scale);
                int w = Math.Max(1, (int)((16 - 14 * t) * f.Scale));
                Stroke(f.C, last, point, w + 3, Ink * gain);
                Stroke(f.C, last, point, w, Thorn * gain);
                Stroke(f.C, last, point, Math.Max(1, w / 3), Moss * gain);
                if (i % 4 == 2)
                {
                    var barb = point + (normal * (i % 8 == 2 ? 26 : -26) - axis * (hook ? 21 : 8)) * (f.Scale * extension);
                    f.C.Brush(Shard, point, barb, 12 * f.Scale, (hook ? Coral : Ivory) * gain);
                }
                last = point;
            }
        }
        if (f.Age >= 0 && !hook && !bind) Splinters(f, Moss, false);
    }

    private static void DrawBack(EnemyFrame f)
    {
        // Feed draws ichor back from the wound; the game resolves healing
        // separately. Anchor the return to the moving feeding joint.
        for (int i = 0; i < 7; i++)
        {
            float u = (f.Age - i * .023f) / .265f;
            if (u is <= 0 or >= 1) continue;
            var bend = new Vector2(-24, 47 * Sin(i * 2.4f)) * f.Scale;
            var arc = new Trail(f.Target, f.Source, bend);
            var drop = arc.At(u);
            var tail = arc.At(Max(0, u - .45f));
            float gain = Sin(PI * u);
            f.C.Brush(Plume, tail, drop, 20 * f.Scale, Blood * gain);
            f.C.Brush(Beam, tail, drop, 6 * f.Scale, Coral * gain);
        }
    }

    private static void Splinters(EnemyFrame f, Color tint, bool liquid)
    {
        float gain = 1 - Ease(.12f, .41f, f.Age);
        if (gain <= 0) return;
        var gravity = Vector2.UnitY * (1662 * f.Scale);
        for (int i = 0; i < 15; i++)
        {
            float t = f.Age - i % 4 * .014f;
            if (t <= 0) continue;
            var speed = new Vector2(-83 + 316 * Cos(i * 2.4f), -127 + 261 * Sin(i * 2.4f)) * f.Scale;
            var pos = f.Target + speed * t + gravity * (.5f * t * t);
            if (pos.Y > f.Floor) continue;
            var tail = pos - (speed + gravity * t) * .047f;
            f.C.Brush(liquid ? Plume : Shard, tail, pos, (7 + i % 4) * f.Scale, tint * gain);
            if (liquid) f.C.Brush(Beam, tail, pos, 3 * f.Scale, Ivory * (.72f * gain));
        }
    }
}
