using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal static class Impact
{
    public static void Draw(Canvas c, TurnFilm film, int heroX, int floor)
    {
        int count = film.Before.Enemies.Count;
        Vector2 Centre(int actor) => new(actor < 0 ? heroX : Stage.EnemyX(actor, count), floor - 142);
        foreach (var clip in film.Actions)
        {
            float t = clip.Progress(film.Time);
            if (t is < 0 or > 1) continue;
            Vector2 origin = Centre(clip.Actor);
            if (clip.Gesture == Gesture.Guard) Shield(c, origin, clip.Actor < 0, t);
            if (clip.Gesture is Gesture.Mend or Gesture.Drink)
                Renew(c, clip.Gesture == Gesture.Drink ? origin : Centre(clip.Target), t);
            if (clip.Gesture == Gesture.Cast && !c.ReduceFlashes)
            {
                float strength = MathF.Sin(Pose.Ease(0, .53f, t) * MathF.PI);
                c.Light((int)origin.X, floor - 89, 190, Tint(clip, film.Class) * (.8f * strength));
            }
        }

        // A single hit can inflict several conditions. Give each actor one readable line.
        var conditions = new string?[count + 1];
        Span<int> numbers = stackalloc int[count + 1];
        numbers.Clear();
        foreach (var mark in film.Marks)
            if (mark.Hurts && film.Time - mark.At is >= 0 and < .35f)
                numbers[mark.Target + 1]++;
        foreach (var mark in film.Marks)
        {
            var hit = mark.Event;
            var target = Centre(mark.Target);
            float age = film.Time - mark.At;
            if (age > .5f) continue;
            Color tint = Tint(mark.Origin, film.Class);
            if (hit.Kind is EventKind.Strike or EventKind.EnemyStrike)
            {
                float t = (age + .19f) / .205f;
                if (t is >= 0 and <= 1)
                {
                    bool hero = mark.Origin.Actor < 0;
                    var source = Centre(mark.Origin.Actor) + new Vector2(hero ? 103 : -86, -46);
                    Contact(c, mark.Origin.Gesture, source, target, tint, t, mark.Hit);
                }
            }

            if (age < 0) continue;
            float amount = Math.Clamp(age / .35f, 0, 1);
            if (mark.Hurts && amount < 1)
            {
                tint = hit.Kind switch
                {
                    EventKind.Ailment or EventKind.Harvest or EventKind.WoundDamage => Color.Orange,
                    EventKind.Explosion => Color.OrangeRed,
                    EventKind.Reflection => Teal,
                    EventKind.Wave or EventKind.Collapse => Color.Crimson,
                    _ => tint
                };
                Burst(c, target, tint, amount, hit.Critical);
                string value = hit.Kind switch
                {
                    EventKind.Ailment or EventKind.WoundDamage => $"Раны −{hit.Amount}",
                    EventKind.Reflection => $"Ответ −{hit.Amount}",
                    EventKind.Collapse => "Обвал",
                    _ => $"−{hit.Amount}{(hit.Critical ? "!" : "")}"
                };
                int row = --numbers[mark.Target + 1];
                int y = (int)(target.Y - 112 - amount * 64 - row * 46);
                c.Label(value, (int)target.X, y, hit.Critical ? 54 : 44,
                    (hit.Critical ? Gold : Paper) * (1 - Pose.Ease(.71f, 1, amount)), 248, true, true);
            }
            switch (hit.Kind)
            {
                case EventKind.Wound or EventKind.Afflicted when hit.Status is { } status && amount < 1:
                    if (!c.ReduceFlashes) Affliction(c, target, status, amount);
                    ref string? caption = ref conditions[mark.Target + 1];
                    string name = Journey.EffectName(status);
                    if (caption == null) caption = name;
                    else if (!caption.Contains(name, StringComparison.Ordinal)) caption += $" · {name}";
                    break;
                case EventKind.Enrage or EventKind.ThirdPhase:
                    if (!c.ReduceFlashes) c.Light((int)target.X, (int)target.Y, 262, Color.OrangeRed * (1 - amount));
                    c.Label(hit.Kind == EventKind.Enrage ? "Фаза II" : "Фаза III", (int)target.X, 131, 47, Gold, 280, true, true);
                    break;
                case EventKind.Prayer:
                    Renew(c, target, amount);
                    break;
                case EventKind.Death:
                    Ash(c, target, age / .49f);
                    break;
            }
        }
        for (int i = TurnFilm.Hero; i < count; i++)
        {
            if (conditions[i + 1] is not { } caption) continue;
            int x = (int)Centre(i).X;
            c.Fill(x - 142, floor + 3, 284, 37, Ink * .9f);
            c.Label(caption, x, floor + 8, 24, Coral, 278, true, true);
        }
    }

    public static void Contact(Canvas c, Gesture gesture, Vector2 source, Vector2 target, Color tint, float t, int hit = 0)
    {
        if (c.ReduceFlashes) return;
        switch (gesture)
        {
            case Gesture.Swing: Cut(c, target, source.X < target.X, hit, tint, t); break;
            case Gesture.Bow: Arrow(c, source, target, t); break;
            default: Spell(c, source, target, tint, t); break;
        }
    }

    public static Color Tint(ActionClip clip, CharacterClassEnum hero)
    {
        if (clip.Move != null)
            return clip.Move switch
            {
                Move.Burn or Move.Flare or Move.Cast => Color.OrangeRed,
                Move.Poison or Move.Feed or Move.Bloom => Color.YellowGreen,
                Move.Shock or Move.GlassHail => Color.DeepSkyBlue,
                Move.Collect => Gold,
                Move.Siphon or Move.Toll or Move.Oblivion or Move.Eclipse => Color.MediumPurple,
                _ => Coral
            };
        var school = clip.Skill == SkillId.Basic ? Archetypes.For(hero).BasicType : Skill.Get(clip.Skill).Type;
        return school switch
        {
            DamageType.FireDamage => Color.OrangeRed,
            DamageType.MagicalDamage => Color.DeepSkyBlue,
            DamageType.ChaosDamage => Color.MediumPurple,
            DamageType.HolyDamage => Color.LightGoldenrodYellow,
            _ => Gold
        };
    }

    private static Vector2 Arc(Vector2 from, Vector2 to, float t, float height) =>
        Vector2.Lerp(from, to, t) - Vector2.UnitY * (height * 4 * t * (1 - t));

    private static void Spell(Canvas c, Vector2 start, Vector2 end, Color color, float t)
    {
        if (color == Color.DeepSkyBlue)
        {
            var previous = start;
            int links = 29;
            for (int i = 1; i <= links && i <= t * (links + 6); i++)
            {
                var point = Arc(start, end, (float)i / links, 88);
                if (i != links) point.Y += 37 * MathF.Sin(12 * i + (int)(t * 6) * 2.4f);
                c.Line(previous, point, 9, color * .57f);
                c.Line(previous, point, 3, Color.White);
                c.Light((int)point.X, (int)point.Y, 72, color * .66f);
                previous = point;
            }
            return;
        }
        for (int i = 9; i >= 0; i--)
        {
            float f = Math.Max(0, t - i * .027f);
            var point = Arc(start, end, f, 87);
            point.Y += i * MathF.Sin(14 * f);
            float gain = 1 - i * .096f;
            c.Light((int)point.X, (int)point.Y, 94 - 6 * i, color * gain);
            c.Light((int)point.X, (int)point.Y, 39 - 3 * i, Color.White * (gain * gain));
        }
    }

    private static void Arrow(Canvas c, Vector2 start, Vector2 end, float t)
    {
        var tip = Arc(start, end, t, 52);
        var tail = Arc(start, end, t - .16f, 52);
        c.Line(tail, tip, 6, Ink);
        c.Line(tail, tip, 3, Paper);
        c.Gem((int)tip.X, (int)tip.Y, 7, Gold);
        c.Light((int)tip.X, (int)tip.Y, 38, Gold);
    }

    private static void Cut(Canvas c, Vector2 target, bool hero, int hit, Color tint, float t)
    {
        float side = hero ? 1 : -1;
        float slope = hit % 2 == 0 ? 1 : -1;
        Vector2 Point(float p) => target + new Vector2((p * 2 - 1) * 133 * side, 235 * slope * (p * p - .54f));
        var last = Point(t);
        for (int i = 1; i <= 14; i++)
        {
            float f = t - i * .036f;
            if (f < 0) break;
            Vector2 point = Point(f);
            c.Line(last, point, 20 - i, tint * ((15 - i) / 18f));
            c.Line(last, point, Math.Max(1, (15 - i) / 2), Color.White);
            last = point;
        }
    }

    public static void Shield(Canvas c, Vector2 point, bool hero, float t)
    {
        Color color = hero ? Color.DeepSkyBlue : Gold;
        float gain = MathF.Sin(t * MathF.PI);
        point.X += hero ? 80 : -80;
        if (!c.ReduceFlashes) c.Light((int)point.X, (int)point.Y, 198, color * gain);
        for (int j = 0; j < 2; j++)
        {
            float size = (j == 0 ? 1 : .86f) * (.62f + .38f * gain);
            ReadOnlySpan<Vector2> corners = [new(0, -117), new(81, -83), new(62, 33), new(0, 102),
                new(-62, 33), new(-81, -83), new(0, -117)];
            for (int i = 1; i < corners.Length; i++)
                c.Line(point + size * corners[i - 1], point + size * corners[i], j == 0 ? 5 : 2,
                    (j == 0 ? Color.White : color) * gain);
        }
    }

    public static void Renew(Canvas c, Vector2 target, float t)
    {
        if (!c.ReduceFlashes) c.Light((int)target.X, (int)target.Y, 191, Teal * MathF.Sin(t * MathF.PI));
        for (int i = 0; i < 22; i++)
        {
            float f = (t + i * .39f) % 1;
            var point = target + new Vector2(102 * MathF.Sin(i * 3.55f + t * 1.5f), 131 - f * 290);
            c.Gem((int)point.X, (int)point.Y, 5, Teal * MathF.Sin(f * MathF.PI));
        }
    }

    public static void Burst(Canvas c, Vector2 target, Color tint, float t, bool critical)
    {
        if (c.ReduceFlashes) return;
        c.Light((int)target.X, (int)target.Y, critical ? 224 : 164, tint * (1 - t));
        c.Light((int)target.X, (int)target.Y, 91, Color.White * (1 - t));
        for (int i = 0; i < (critical ? 36 : 20); i++)
        {
            float angle = i * 2.4f;
            var velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (102 + i % 6 * 15);
            var pos = target + velocity * t + Vector2.UnitY * (98 * t * t);
            c.Line(pos, pos - velocity * .1f, 4, tint * (1 - t));
        }
    }

    private static void Affliction(Canvas c, Vector2 target, Status status, float t)
    {
        Color color = status switch
        {
            Status.Poison => Color.YellowGreen,
            Status.Burn => Color.OrangeRed,
            Status.Shock => Color.DeepSkyBlue,
            Status.Fracture => Gold,
            _ => Coral
        };
        if (t >= 1) return;
        for (int i = 0; i < 11; i++)
        {
            float phase = t * 9 + i * 2.38f;
            float rise = status == Status.Bleed ? t * 122 : 115 - t * 287;
            c.Light((int)(target.X + MathF.Cos(phase) * 105), (int)(target.Y + rise + MathF.Sin(phase) * 32),
                37, color * (1 - t));
        }
    }

    public static void Ash(Canvas c, Vector2 target, float t)
    {
        if (t >= 1) return;
        for (int i = 0; i < 49; i++)
        {
            float phase = Math.Max(0, (t - i % 7 * .05f) * 1.4f);
            var position = target + new Vector2(125 * MathF.Sin(i * 1.27f) + 52 * phase, 98 - i % 7 * 33 - 165 * phase);
            c.Gem((int)position.X, (int)position.Y, 3 + i % 4, Gold * MathF.Max(0, 1 - phase));
        }
    }
}
