using BossOfTheDungeons.Desktop.Rendering.Enemies;
using BossOfTheDungeons.Desktop.Rendering.Ranged;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Battles;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal static class Impact
{
    public static void Focus(Canvas c, Spot spot, float strength)
    {
        var centre = new Vector2(spot.X, spot.Floor - 2);
        var point = centre + new Vector2(-spot.Size * .38f, 0);
        for (int i = 1; i <= 24; i++)
        {
            float angle = MathHelper.Pi * (1 - i / 24f);
            var next = centre + new Vector2(spot.Size * .38f * MathF.Cos(angle), 9 * MathF.Sin(angle));
            c.Line(point, next, 3, Gold * (.88f * strength));
            point = next;
        }
        c.Gem(spot.X, spot.Floor + 7, 6, Gold * strength);
    }

    public static void Footsteps(Canvas c, CombatFilm film, ActionClip clip)
    {
        bool retreat = film.Time > clip.Departure;
        if (!film.HasFootsteps(clip, retreat)) return;
        for (int i = 1; i <= clip.Steps; i++)
        {
            float at = clip.Plant(i, retreat);
            float t = (film.Time - at) / .205f;
            if (t is < 0 or >= 1) continue;
            var spot = clip.Position(at);
            float heel = ((retreat ? clip.Steps - i : i) % 2 == 0 ? -.21f : .21f) * spot.Size;
            for (int j = 0; j < 5; j++)
            {
                float x = heel + (retreat ? 1 : -1) * (8 + 14 * j) * t;
                float h = MathF.Sin(t * MathF.PI) * (5 + j % 3 * 7);
                c.Gem(spot.X + clip.Direction * (int)x, spot.Floor - (int)h, 2 + j % 3, Paper * (.56f * (1 - t)));
            }
        }
    }

    public static void Draw(Canvas c, CombatFilm film, Illustrations art, float seconds)
    {
        int count = film.EnemyCount;
        bool party = film.First < -1;
        int floor = film.Actor(-1).Home.Floor;
        Vector2 Centre(int actor) => film.Position(actor).Centre;
        Color Tone(ActionClip action) => Tint(action, film.Actor(action.Actor).Class);
        foreach (var clip in film.Actions)
        {
            float t = clip.Progress(film.Time);
            if (t is < 0 or > 1) continue;
            Vector2 origin = Centre(clip.Actor);
            if (clip.Skill == SkillId.Shout)
            {
                if (!c.ReduceFlashes) c.Light((int)Centre(clip.Target).X, floor - 85, 114, Coral * MathF.Sin(t * MathF.PI));
            }
            else if (clip.Gesture == Gesture.Guard)
                Shield(c, clip.Skill == SkillId.Cover ? Centre(clip.Target) : origin, clip.Actor < 0, t);
            else if (clip.Gesture == Gesture.Brace)
                Brace(c, film, clip);
            if (clip.Gesture is Gesture.Mend or Gesture.Drink)
                Renew(c, clip.Gesture == Gesture.Drink ? origin : Centre(clip.Target), t);
        }

        // Draw the entire volley under the labels, including overlapping flights.
        foreach (var mark in film.Marks)
            if (mark.Launches)
                RangedFrame.Draw(c, film, art, mark, seconds);
            else if (mark.Origin.Melee && mark.Event.Kind == EventKind.EnemyStrike)
                EnemyFrame.Draw(c, film, art, mark, seconds);
            else if (mark.Event.Status == Status.Burn && film.Time - mark.At is >= 0 and < .35f)
            {
                var at = Centre(mark.Target);
                float t = (film.Time - mark.At) / .35f;
                float scale = party ? .69f : 1;
                if (mark.Event.Kind == EventKind.Afflicted) Inferno.Ignite(c, at, scale, t);
                if (mark.Event.Kind == EventKind.Discharge) Inferno.Detonate(c, at, scale, t);
            }

        // A single hit can inflict several conditions. Give each actor one readable line.
        var conditions = new string?[count - film.First];
        Span<int> numbers = stackalloc int[count - film.First];
        numbers.Clear();
        foreach (var mark in film.Marks)
            if (mark.Hurts && film.Time - mark.At is >= 0 and < .35f)
                numbers[mark.Target - film.First]++;
        foreach (var mark in film.Marks)
        {
            var hit = mark.Event;
            var target = Centre(mark.Target);
            float age = film.Time - mark.At;
            if (age > .5f) continue;
            Color tint = Tone(mark.Origin);
            bool attack = hit.Kind is EventKind.Strike or EventKind.EnemyStrike;
            bool enemyContact = hit.Kind == EventKind.EnemyStrike && mark.Origin.Melee;
            if (hit.Kind == EventKind.Strike && mark.Origin.Melee)
            {
                var clip = mark.Origin;
                bool direct = mark.Target == clip.Target || clip.ChangesTarget;
                if (direct)
                    target.X -= clip.Direction * film.Actor(mark.Target).Home.Size * .16f;
                if (age >= -clip.Flight && age <= .43f && clip.Flight > 0)
                {
                    var path = new StrikePath(art, film, clip, seconds);
                    var hand = path.Source(mark.At);
                    if (path.TraceBlade && direct)
                    {
                        path.Trace(c, mark.At, tint);
                        if (age >= 0) After(c, clip, hand, target, tint, age, mark.Hit, traced: true);
                    }
                    else if (age <= 0) Contact(c, clip, hand, target, tint, 1 + age / clip.Flight, mark.Hit);
                    else After(c, clip, hand, target, tint, age, mark.Hit);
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
                    EventKind.Discharge => hit.Status == Status.Poison ? Color.YellowGreen : Color.Crimson,
                    EventKind.Reflection => Teal,
                    EventKind.Wave or EventKind.Collapse => Color.Crimson,
                    _ => tint
                };
                if (!enemyContact && (!attack || mark.Origin.Melee || hit.Critical && mark.Origin.Art != RangedArt.Fireball) &&
                    !(hit.Kind == EventKind.Discharge && hit.Status == Status.Burn))
                    Burst(c, target, tint, amount, hit.Critical);
                string value = hit.Kind switch
                {
                    EventKind.Ailment or EventKind.WoundDamage => $"Раны −{hit.Amount}",
                    EventKind.Reflection => $"Ответ −{hit.Amount}",
                    EventKind.Discharge when hit.Status is { } spent => $"{WoundSpending.Name(spent)} −{hit.Amount}",
                    EventKind.Collapse => "Обвал",
                    _ => $"−{hit.Amount}{(hit.Critical ? "!" : "")}"
                };
                int row = --numbers[mark.Target - film.First];
                int y = party ? (int)(target.Y - 69 - amount * 38 - row * 29) :
                    (int)(target.Y - 112 - amount * 64 - row * 46);
                int font = party ? 30 : hit.Critical ? 54 : 44;
                c.Label(value, (int)target.X, party ? Math.Max(196, y) : y, font,
                    (hit.Critical ? Gold : Paper) * (1 - Pose.Ease(.71f, 1, amount)), 248, true, true);
            }
            switch (hit.Kind)
            {
                case EventKind.Wound or EventKind.Afflicted when hit.Status is { } status && amount < 1:
                    if (!c.ReduceFlashes && (status != Status.Burn || hit.Kind == EventKind.Wound))
                        Affliction(c, target, status, amount);
                    ref string? caption = ref conditions[mark.Target - film.First];
                    string name = BattleOrders.EffectName(status);
                    if (caption == null) caption = name;
                    else if (!caption.Contains(name, StringComparison.Ordinal)) caption += $" · {name}";
                    break;
                case EventKind.Enrage or EventKind.ThirdPhase:
                    if (!c.ReduceFlashes) c.Light((int)target.X, (int)target.Y, 262, Color.OrangeRed * (1 - amount));
                    c.Label(hit.Kind == EventKind.Enrage ? "Фаза II" : "Фаза III", (int)target.X, party ? 241 : 131, party ? 28 : 47, Gold, 280, true, true);
                    break;
                case EventKind.Prayer:
                    Renew(c, target, amount);
                    break;
                case EventKind.Death:
                    Ash(c, target, age / .49f);
                    break;
            }
        }
        for (int i = film.First; i < count; i++)
        {
            if (party || conditions[i - film.First] is not { } caption) continue;
            int x = (int)Centre(i).X;
            c.Fill(x - 142, floor + 3, 284, 37, Ink * .9f);
            c.Label(caption, x, floor + 8, 24, Coral, 278, true, true);
        }
    }

    private static void Contact(Canvas c, ActionClip clip, Vector2 source, Vector2 target, Color tint, float t, int hit)
    {
        if (clip.Style == AttackStyle.Hook)
            WeaponTrail.Chain(c, source, target, t, tint);
        else WeaponTrail.Blade(c, clip, source, target, tint, t, hit);
    }

    private static void After(Canvas c, ActionClip clip, Vector2 source, Vector2 target, Color tint, float age, int hit, bool traced = false)
    {
        if (clip.Style == AttackStyle.Hook)
        {
            if (age < .18f) WeaponTrail.Chain(c, source, target, 1 - age / .18f, tint);
            return;
        }
        if (!traced && age < .13f)
            WeaponTrail.Blade(c, clip, source, target, tint, 1 + .24f * age / .13f, hit);
        if (clip.Style == AttackStyle.Crush)
            WeaponTrail.Fracture(c, target, tint, age);
        if (clip.Skill == SkillId.Smite)
        {
            var centre = target - Vector2.UnitY * 50;
            float fade = 1 - Pose.Ease(.025f, .27f, age);
            Trail.Stroke(c, target - Vector2.UnitY * 145, target + Vector2.UnitY * 89, 11, Gold * fade);
            Trail.Stroke(c, centre - Vector2.UnitX * 49, centre + Vector2.UnitX * 49, 8, Paper * fade);
            Trail.Glow(c, centre, 62, Gold * fade);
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
        if (clip.Skill is SkillId.DoubleStrike or SkillId.Needles or SkillId.Smoke or SkillId.Plague
            or SkillId.DistillVenom or SkillId.Hex) return Color.YellowGreen;
        if (clip.Skill == SkillId.EmberWard) return Color.OrangeRed;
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

    public static void Shield(Canvas c, Vector2 point, bool hero, float t)
    {
        Color color = hero ? Color.DeepSkyBlue : Gold;
        float gain = MathF.Sin(t * MathF.PI);
        point.X += hero ? 80 : -80;
        Crest(c, point, color, gain, .62f + .38f * gain);
    }

    private static void Brace(Canvas c, CombatFilm film, ActionClip clip)
    {
        float rise = Pose.Ease(clip.Start, clip.Hit, film.Time);
        float fade = 1 - Pose.Ease(clip.Hit + .23f, clip.End, film.Time);
        float strength = rise * fade;
        var a = film.Position(clip.Actor);
        var b = film.Position(clip.Target);
        var start = new Vector2(a.X, a.Floor - 9);
        var end = new Vector2(b.X, b.Floor - 9);
        var link = Vector2.Lerp(start, end, rise);
        c.Line(start, link, 4, Teal * fade);
        c.Gem((int)link.X, (int)link.Y, 9, Gold * fade);
        foreach (int slot in (ReadOnlySpan<int>)[clip.Actor, clip.Target])
        {
            var spot = film.Position(slot);
            var centre = spot.Centre + new Vector2(0, (1 - rise) * 55);
            float scale = Math.Min(1, spot.Size / 204f) * (.44f + .50f * rise);
            Crest(c, centre, Teal, strength, scale);
            c.Gem(spot.X, (int)centre.Y, 14, Gold * strength);
            c.Gem(spot.X, (int)centre.Y, 8, Ink * strength);
            if (film.Time < clip.Hit) continue;
            // A paladin's vow can grant a second barrier at the same instant.
            int gain = 0;
            foreach (var mark in film.Marks)
                if (mark.Origin == clip && mark.Target == slot && mark.Event.Kind == EventKind.Barrier && mark.At <= film.Time)
                    gain += mark.Event.Amount;
            if (gain <= 0) continue;
            int y = (int)centre.Y - 56;
            c.Fill(spot.X - 46, y - 2, 92, 33, Ink * (.88f * fade));
            c.Label($"+{gain} Б", spot.X, y, 27, Teal * fade, 86, true, true);
        }
    }

    private static void Crest(Canvas c, Vector2 point, Color color, float gain, float scale)
    {
        if (!c.ReduceFlashes) c.Light((int)point.X, (int)point.Y, (int)(198 * scale), color * gain);
        for (int j = 0; j < 2; j++)
        {
            float size = (j == 0 ? 1 : .86f) * scale;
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
