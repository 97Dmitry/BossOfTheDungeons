using BossOfTheDungeons.Desktop.Rendering.Ranged;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static BossOfTheDungeons.Desktop.Rendering.Pose;

namespace BossOfTheDungeons.Desktop.Rendering;

// Positions and durations are sampled from a film, never from the render rate.
// A skipped revision therefore has no particles or light leaking into the next.
internal sealed partial class CombatLighting
{
    internal readonly record struct Light(Vector2 Position, Color Hue, float Power, float Radius)
    {
        public float At(Vector2 point)
        {
            float d = Vector2.DistanceSquared(point, Position) / (Radius * Radius);
            if (d >= 1) return 0;
            // Smooth cut-off, finite even directly under the source.
            return Power * (1 - d) * (1 - d) / (1 + 3 * d);
        }
    }

    private readonly List<Light> _lights = new(8);
    private float _exposure = 1;
    internal IReadOnlyList<Light> Sources => _lights;
    public void Clear()
    {
        _lights.Clear();
        _exposure = 1;
    }

    public void Draw(SpriteBatch batch, Illustrations art, CombatFilm film, float seconds, bool reduceFlashes)
    {
        if (!Begin(film, reduceFlashes)) return;
        foreach (var mark in film.Marks)
        {
            float age = film.Time - mark.At;
            if (!mark.Launches || !RangedFrame.Active(mark.Origin, mark.Hit, age)) continue;
            var path = new StrikePath(art, film, mark.Origin, seconds);
            Cast(FlightPath.For(film, mark, path), age);
        }
        if (_lights.Count > 0) StageLight(batch, art, film);
    }

    internal bool Begin(CombatFilm film, bool reduceFlashes)
    {
        Clear();
        if (reduceFlashes || film.Ended) return false;
        var clip = film.Current;
        if (clip.Gesture is Gesture.Brace or Gesture.Guard or Gesture.Drink or Gesture.Mend)
            Support(film, clip);
        foreach (var mark in film.Marks)
        {
            float age = film.Time - mark.At;
            if (!mark.Launches && mark.Hurts && age is > -.07f and < .26f)
            {
                var spot = film.Position(mark.Target);
                var color = mark.Event.Kind switch
                {
                    EventKind.Discharge when mark.Event.Status == Status.Poison => Color.YellowGreen,
                    EventKind.Discharge when mark.Event.Status == Status.Bleed => Color.Crimson,
                    EventKind.Discharge or EventKind.Explosion or EventKind.WoundDamage or EventKind.Ailment => Color.OrangeRed,
                    EventKind.Reflection => Canvas.Teal,
                    _ => Impact.Tint(mark.Origin, film.Actor(mark.Origin.Actor).Class)
                };
                var at = spot.Centre;
                if (mark.Origin.Melee) at.X -= mark.Origin.Direction * spot.Size * .16f;
                float gain = mark.Event.Critical || mark.Event.Kind == EventKind.Discharge ? 1 : .62f;
                Emit(at, color, gain * Pulse(-.07f, 0, .26f, age), spot.Size * 1.18f);
            }
        }
        return true;
    }

    private void Support(CombatFilm film, ActionClip clip)
    {
        float gain = Pulse(clip.Start, clip.Hit, clip.End, film.Time);
        var hue = clip.Gesture switch
        {
            Gesture.Brace => Canvas.Teal,
            Gesture.Guard when clip.Skill == SkillId.Shout => Canvas.Coral,
            Gesture.Guard => clip.Actor < 0 ? Color.DeepSkyBlue : Canvas.Gold,
            _ => new Color(90, 255, 159)
        };
        var recipient = film.Position(clip.Target);
        Emit(recipient.Centre, hue, gain * .74f, recipient.Size * 1.6f);
        if (clip.Gesture != Gesture.Brace) return;
        var actor = film.Position(clip.Actor);
        Emit(actor.Centre, hue, gain * .74f, actor.Size * 1.6f);
    }

    private void Emit(Vector2 at, Color color, float power, float radius)
    {
        if (power > .005f) _lights.Add(new(at, color, power, radius));
    }

    internal static Color Spectrum(ActionClip clip) => clip.Art switch
    {
        RangedArt.Arcane when clip.Foe == EnemyKind.Gardener => new(175, 244, 78),
        RangedArt.Arcane when clip.Foe == EnemyKind.Namesake => new(252, 76, 80),
        RangedArt.Arcane when clip.Foe == EnemyKind.Tollkeeper => Canvas.Gold,
        RangedArt.Fireball or RangedArt.Crucible or RangedArt.Cauterize or RangedArt.EmberWard or
            RangedArt.Breath or RangedArt.Flare or RangedArt.Forge or RangedArt.Pin => new(255, 99, 22),
        RangedArt.Storm or RangedArt.Lance or RangedArt.Overtone => new(54, 185, 255),
        RangedArt.Arcane => new(135, 101, 255),
        RangedArt.Drain => new(233, 54, 117),
        RangedArt.Hex or RangedArt.Plague or RangedArt.Poison or RangedArt.Bloom or RangedArt.Smoke or
            RangedArt.Needles => new(153, 241, 53),
        RangedArt.Shadow or RangedArt.Nightfall or RangedArt.Siphon or RangedArt.Shock or
            RangedArt.Toll or RangedArt.Requiem or RangedArt.Oblivion or RangedArt.Exile => new(168, 88, 255),
        RangedArt.Web => new(167, 193, 255),
        RangedArt.Slow or RangedArt.HeavyAir or RangedArt.Volley or RangedArt.GlassHail => Canvas.Teal,
        RangedArt.Arrow when clip.Actor >= 0 => Canvas.Teal,
        _ => Canvas.Gold
    };

    internal void Cast(FlightPath path, float age)
    {
        var clip = path.Clip;
        if (!RangedFrame.Active(clip, path.Hit, age)) return;
        var (charge, t, rest) = RangedFrame.Progress(clip, path.Hit, age);
        float gain = clip.Art switch
        {
            RangedArt.Arrow or RangedArt.Volley or RangedArt.Needles => .27f,
            RangedArt.Shadow or RangedArt.Web or RangedArt.Smoke => .6f,
            RangedArt.Fireball or RangedArt.Breath or RangedArt.Storm or RangedArt.Forge => 1,
            _ => .82f
        };
        var color = Spectrum(clip);
        float radius = (345 + 246 * gain) * path.Scale;
        // A volley has many victims but a single hand and windup.
        if (path.Lead)
            Emit(path.Hand, color, gain * .84f * Ease(0, 1, charge) * (1 - Ease(0, .24f, t)), radius);
        if (t <= 0 || !path.Visible(t)) return;

        float contact = Ease(.86f, 1, t) * (1 - Ease(0, .6f, rest));
        float power = gain * Ease(0, .17f, t) * (.8f + .47f * contact) * (1 - Ease(0, 1, rest));
        var position = path.Emitter(t);
        Emit(position, color, power, radius * (1 + contact * .18f));
        // Long jets and electrical arcs continue emitting behind the front.
        if (clip.Art is RangedArt.Breath or RangedArt.Cauterize or RangedArt.Shock)
            Emit(Vector2.Lerp(path.Joint, position, .38f), color,
                .54f * power * Ease(.1f, .72f, t) * (1 - Ease(0, .68f, rest)), radius);
        else if (clip.Art == RangedArt.Storm)
            Emit(path.Crown, new(113, 90, 255), .51f * power * path.Spread(t), radius * .85f);
        else if (rest > 0 && clip.Art is RangedArt.Drain or RangedArt.Siphon or RangedArt.Collect)
            Emit(Vector2.Lerp(path.Target, path.Hand, Ease(.06f, .9f, rest)), color,
                gain * .7f * MathF.Sin(rest * MathF.PI), radius * .72f);
    }
}
