using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;
using static BossOfTheDungeons.Desktop.Rendering.Pose;
using static BossOfTheDungeons.Desktop.Rendering.Ranged.BrushKind;
using static BossOfTheDungeons.Desktop.Rendering.Trail;
using static System.MathF;

namespace BossOfTheDungeons.Desktop.Rendering.Enemies;

internal static class ArmedImpact
{
    private static readonly Color Rust = new(239, 118, 52), Frost = new(75, 223, 255),
        Copper = new(255, 104, 13), Violet = new(191, 131, 255), Iron = new(103, 105, 117);

    public static void Draw(EnemyFrame f)
    {
        var metal = f.Kind switch
        {
            EnemyKind.Guard => Rust,
            EnemyKind.Revenant => Frost,
            EnemyKind.Ringer => Violet,
            EnemyKind.Smelter => Copper,
            _ => Gold
        };
        if (f.Path.TraceBlade)
            f.Path.Trace(f.C, f.Clip.Hit, metal);

        switch (f.Kind)
        {
            case EnemyKind.Guard:
                if (f.Clip.Move == Move.Slam) Hammer(f, Rust);
                else Cut(f, Rust, 0);
                break;
            case EnemyKind.Revenant:
                if (f.Clip.Move == Move.Crush) Hammer(f, Frost);
                else Cut(f, Frost, 0);
                // The blue second edge follows the same diagonal, out of phase.
                Cut(f, Frost, .045f);
                break;
            case EnemyKind.Keeper:
                if (f.Clip.Move is Move.Crush or Move.Fracture) Shackles(f);
                else if (f.Clip.Move == Move.Slam) Hammer(f, Gold);
                else Cut(f, f.Clip.Move == Move.Bleed ? Coral : Gold, 0);
                break;
            case EnemyKind.Ringer:
                Resonance(f);
                break;
            case EnemyKind.Bran:
                Hammer(f, Gold);
                if (f.Clip.Move == Move.Sentence) Verdict(f);
                break;
            case EnemyKind.Smelter:
                Hammer(f, Copper);
                Furnace(f, f.Path.Joint(.88f, .38f));
                break;
            case EnemyKind.Kiln:
                Furnace(f, f.Path.Joint(.86f, .65f));
                break;
            case EnemyKind.Cinderling:
                Claws(f);
                break;
        }
    }

    private static float Strength(EnemyFrame f) => f.C.ReduceFlashes ? .58f : 1;

    // A cut opens across the armour on contact. Its incandescent leading
    // edge continues past the body while the dark groove stays on the victim.
    private static void Cut(EnemyFrame f, Color tint, float delay)
    {
        float s = f.Scale, age = f.Age - delay;
        if (age < 0) return;
        var axis = new Vector2(-.76f, f.Clip.Move == Move.Fracture ? .65f : -.65f);
        var side = new Vector2(-axis.Y, axis.X);
        var centre = f.Target + side * (delay * 635 * s);
        var stroke = axis * (113 * s * Ease(0, .09f, age));
        float a = 1 - Ease(.07f, .29f, age);
        f.C.Brush(Shard, centre - stroke, centre + stroke, 22 * s, Ink * a);
        f.C.Brush(Shard, centre - stroke, centre + stroke, 13 * s, tint * a);
        f.C.Brush(Beam, centre - stroke, centre + stroke, 6 * s, Paper * (a * Strength(f)));
        if (delay > 0) return;
        for (int i = 0; i < 13; i++)
        {
            var start = centre + axis * (s * (i * 13 - 76));
            var v = side * ((i % 2 == 0 ? 1 : -1) * (168 + i * 71 % 283)) + axis * 194;
            var p = start + (v * age + Vector2.UnitY * (680 * age * age)) * s;
            if (p.Y > f.Floor) continue;
            f.C.Brush(Shard, p - v * (.08f * s), p, 5 * s, (i % 3 == 0 ? Paper : tint) * a);
        }
    }

    // The wedge descends into the floor. Dust and fragments start when the
    // weight reaches the paving, with a different arc for each chip.
    private static void Hammer(EnemyFrame f, Color metal)
    {
        if (f.Age < 0) return;
        float s = f.Scale, t = f.Age;
        var foot = new Vector2(f.Target.X - 30 * s, f.Floor);
        var tip = Vector2.Lerp(f.Target, foot, Ease(0, .077f, t));
        float a = 1 - Ease(.072f, .22f, t);
        f.C.Brush(Shard, f.Target - Vector2.UnitY * (62 * s), tip, 35 * s, metal * a);
        f.C.Brush(Beam, f.Target, tip, 21 * s, Paper * (a * Strength(f)));
        t -= .07f;
        if (t <= 0) return;
        float fade = 1 - Ease(.14f, .35f, t);
        for (int i = -7; i <= 7; i++)
        {
            int side = Sign(i);
            if (side == 0) continue;
            float speed = side * (166 + Abs(i) * 55);
            var centre = foot + new Vector2(speed * t, -17 * (8 - Abs(i)) * t) * s;
            f.C.Brush(Mist, centre, centre + new Vector2(side * 89, -32) * s,
                62 * s, (i % 2 == 0 ? metal : Muted) * (.28f * fade));
            var chip = foot + new Vector2(speed * t, (-456 + i * i * 49 % 332 + 1070 * t) * t) * s;
            if (chip.Y > f.Floor) continue;
            var edge = new Vector2(Cos(i + t * 17), Sin(i + t * 17)) * (s * (7 + Abs(i)));
            f.C.Brush(Shard, chip - edge, chip + edge, 14 * s, Iron * fade);
            f.C.Brush(Shard, chip, chip + edge, 7 * s, metal * fade);
        }
    }

    // Two chains whip towards the collar and strain against one another.
    // Successive links alternate broadside and edge-on to show the twist.
    private static void Shackles(EnemyFrame f)
    {
        float s = f.Scale;
        float bind = Ease(.1f, 1, f.T);
        float release = Ease(.13f, .38f, f.Age);
        float a = bind * (1 - release);
        float bow = (1 - bind) * 93 + 48 * release;
        float shake = Sin(74 * Max(0, f.Age)) * (1 - Ease(0, .19f, f.Age)) * 11;
        for (int side = -1; side <= 1; side += 2)
        {
            var offset = new Vector2(-109, side * (61 + bow)) * s;
            var path = new Trail(f.Target - offset, f.Target + offset, Vector2.UnitY * (side * (bow + shake) * s));
            for (int i = 0; i < 17; i++)
            {
                float u = i / 16f;
                var point = path.At(u);
                var dir = path.Tangent(u) * s;
                var edge = new Vector2(-dir.Y, dir.X) * 2;
                float gain = a * Ease(0, .24f, u) * Ease(1, .76f, u);
                int width = Math.Max(2, (int)((i % 2 == 0 ? 11 : 5) * s));
                Stroke(f.C, point - dir * 9, point + dir * 9, width + 3, Ink * gain);
                Stroke(f.C, point - dir * 9, point + dir * 9, width, Brass * gain);
                Stroke(f.C, point - dir * 8 + edge, point + dir * 7 + edge, 2, Gold * gain);
                if (i % 2 == 0) Stroke(f.C, point - dir * 4, point + dir * 4, 3, Ink * gain);
            }
        }
        if (f.Clip.Move == Move.Fracture) Cut(f, Gold, 0);
    }

    private static void Resonance(EnemyFrame f)
    {
        if (f.Age < 0) return;
        // The mouth of the bell sends three curved wavefronts through the
        // contact. Each crest fans out while its trailing filaments peel off.
        for (int i = 0; i < 3; i++)
        {
            float t = (f.Age - i * .06f) / .31f;
            if (t is < 0 or > 1) continue;
            float a = (1 - Ease(.46f, 1, t)) * Strength(f);
            float s = f.Scale * Sqrt(t);
            var origin = f.Target - Vector2.UnitX * (149 * s);
            var arc = new Trail(origin + new Vector2(63, -118) * s,
                origin + new Vector2(63, 118) * s, new Vector2(-63, 0) * s);
            for (int j = 0; j < 20; j++)
            {
                var point = arc.At(j / 20f);
                var end = arc.At((j + 1) / 20f);
                float fade = Sin(PI * (j + .5f) / 20) * a;
                f.C.Brush(Beam, point + new Vector2(53 + 21 * Sin(j + 7 * t), 0) * s, point, 25 * s, Violet * (.56f * fade));
                Stroke(f.C, point, end, 4, (i == 0 ? Gold : Violet) * fade);
            }
        }
    }

    // The scales engraved on Bran's maul swing out of balance as it lands.
    private static void Verdict(EnemyFrame f)
    {
        float a = Ease(.1f, .86f, f.T) * (1 - Ease(.1f, .38f, f.Age));
        float s = f.Scale * (.56f + .44f * f.T);
        float angle = -.37f * (1 - f.T) + .32f * Sin(Max(0, f.Age) * 24);
        var arm = new Vector2(Cos(angle), Sin(angle)) * (85 * s);
        var pivot = f.Target - Vector2.UnitY * ((53 + 46 * (1 - f.T)) * s);
        f.C.Brush(Shard, pivot - Vector2.UnitY * (21 * s), pivot + Vector2.UnitY * (112 * s), 14 * s, Gold * a);
        Stroke(f.C, pivot - arm, pivot + arm, 5, Gold * a);
        for (int side = -1; side <= 1; side += 2)
        {
            var hinge = pivot + side * arm;
            var pan = hinge + Vector2.UnitY * (45 * s);
            var edge = Vector2.UnitX * (28 * s);
            Stroke(f.C, hinge, pan - edge, 2, Gold * a);
            Stroke(f.C, hinge, pan + edge, 2, Gold * a);
            f.C.Brush(Shard, pan - edge, pan + edge, 17 * s, Brass * a);
            Stroke(f.C, pan - edge, pan + edge, 3, Paper * (a * Strength(f)));
        }
    }

    private static void Furnace(EnemyFrame f, Vector2 iron)
    {
        float s = f.Scale;
        float heat = Ease(.07f, .8f, f.T) * (1 - Ease(0, .13f, f.Age)) * Strength(f);
        // Fire rolls backwards off the hot metal during the swing.
        var wake = f.Kind == EnemyKind.Kiln ? new Vector2(102, -15) : new Vector2(43, -101);
        f.C.Fire(iron + wake * s, iron, 56 * s, f.Age + f.Clip.Flight, heat);
        if (f.Age <= 0) return;
        float t = f.Age;
        for (int i = 0; i < 17; i++)
        {
            float speed = i * 79 % 790 - 485;
            var velocity = f.Kind == EnemyKind.Kiln
                ? new Vector2(-330 - i % 5 * 95, speed * .74f)
                : new Vector2(speed, -137 - i * 151 % 290);
            var position = f.Target + (velocity * t + Vector2.UnitY * (1380 * t * t)) * s;
            if (position.Y >= f.Floor) continue;
            var tail = position - (velocity + Vector2.UnitY * (2760 * t)) * (.074f * s);
            float a = (1 - Ease(.12f, .39f, t)) * Strength(f);
            f.C.Brush(Plume, tail, position, (9 + i % 4 * 3) * s, Copper * a);
            f.C.Brush(Shard, Vector2.Lerp(tail, position, .52f), position, 7 * s, Gold * a);
        }
    }

    private static void Claws(EnemyFrame f)
    {
        float s = f.Scale;
        float t = f.T + Max(0, f.Age) * 4;
        float heat = Ease(.08f, .63f, t) * (1 - Ease(.02f, .17f, f.Age));
        var wrist = f.Path.Joint(.84f, .72f);
        for (int i = -1; i <= 1; i++)
        {
            var tip = wrist + new Vector2(i * 6, i * 13) * s;
            var strike = f.Target + new Vector2(i * 15, i * 21) * s;
            var arc = new Trail(tip, strike, new Vector2(-10, -37 + i * 6) * s);
            arc.Ribbon(f.C, t, .63f, (int)(12 * s), Copper, heat * Strength(f));
            if (f.Age < 0) continue;
            var tear = new Vector2(-83, 62) * (s * Ease(0, .11f, f.Age));
            float a = 1 - Ease(.11f, .35f, f.Age);
            f.C.Brush(Shard, strike - tear * .58f, strike + tear, 16 * s, Ink * a);
            f.C.Brush(Shard, strike - tear * .58f, strike + tear, 8 * s, Copper * a);
            var root = strike + tear * .42f;
            f.C.Fire(root - Vector2.UnitY * (73 * s), root, 31 * s,
                f.Age + i * .1f + .1f, a * Strength(f));
        }
    }
}
