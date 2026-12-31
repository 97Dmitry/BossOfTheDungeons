using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Pose;

namespace BossOfTheDungeons.Desktop.Rendering.Ranged;

// Both the brush strokes and the illumination follow the same contact clock,
// hand and arc, including the lower ceiling on the party stage.
internal readonly record struct FlightPath(ActionClip Clip, Vector2 Hand, Vector2 Target, int Slot, int Hit,
    int Floor, float Top, float Scale)
{
    // Released missiles leave the grip at a fixed point. Continuous effects
    // such as breath and the burning mantle track a second, moving joint.
    public Vector2 Joint { get; private init; } = Hand;

    public static FlightPath For(CombatFilm film, Mark mark, in StrikePath path)
    {
        var victim = film.Position(mark.Target);
        bool party = film.First < -1;
        var hand = mark.Origin.Art switch
        {
            RangedArt.Storm or RangedArt.Shock or RangedArt.Lance or RangedArt.Cauterize or
                RangedArt.Drain or RangedArt.Siphon or RangedArt.Collect or RangedArt.Breath => path.Emitter,
            _ => path.Source(mark.At)
        };
        var joint = mark.Origin.Art switch
        {
            RangedArt.EmberWard => path.Joint(.5f, .53f),
            _ => hand
        };
        return new(mark.Origin, hand, victim.Centre, mark.Target, mark.Hit, victim.Floor,
            party ? 208 : 92, party ? .74f : 1)
        { Joint = joint };
    }

    public Trail Comet
    {
        get
        {
            float rise = Math.Min(Hand.Y, Target.Y) - Top - 39;
            float loft = Math.Clamp((65 + Slot * 38) * Scale, 0, Math.Max(0, rise));
            return new(Hand, Target, -Vector2.UnitY * loft);
        }
    }

    public Trail Arc(float height) =>
        new(Hand, Target, -Vector2.UnitY * Trail.Loft(Hand, Target, height * Scale));

    public Trail Arrow(int flank = 0)
    {
        var target = Target;
        if (Clip.Art == RangedArt.Needles) target.Y += (Hit % 3 - 1) * 29 * Scale;
        if (Clip.Art == RangedArt.Volley) target.Y += flank * 34 * Scale;
        float height = Clip.Art switch
        {
            RangedArt.Needles => 79 - 63 * (Hit % 3),
            RangedArt.Volley => 93 + Slot * 35 - 60 * flank,
            RangedArt.Pin => 18,
            RangedArt.GlassHail => 62,
            _ => 52
        };
        return Shaft(Hand, target, height);
    }

    public Trail Shaft(Vector2 from, Vector2 target, float height)
    {
        float rise = Math.Min(height * Scale, Math.Abs(target.X - from.X) * .32f);
        float a = MathF.Sqrt(Math.Max(0, from.Y - Top - 12));
        float b = MathF.Sqrt(Math.Max(0, target.Y - Top - 12));
        return new(from, target, new(0, -Math.Min(rise, .25f * (a + b) * (a + b))));
    }

    public Vector2 Crown => new(Target.X - 46 * Clip.Direction * Scale, Top + 35 * Scale);
    public Vector2 Toll => Clip.Art == RangedArt.Requiem ? new(Target.X, Top + 8 + 94 * Scale) : Hand;
    public Vector2 Vault(float t) => new(Target.X, Floor - (Floor - Top - 12) * Ease(0, .63f, t));
    public float Chain(float t) => Ease(.21f, 1, t);
    public Trail Web => new(Hand, Target, new(0, -48 * Scale));
    public float Leader(float t) => Clip.Art == RangedArt.Shock ? t : Math.Clamp((t - .72f) / .28f, 0, 1);
    public float Spread(float t) => Ease(.02f, .8f, t);
    public Trail Vent => new(Hand, new(Target.X, Clip.Art == RangedArt.Forge ? Top + 16 : Floor - 5),
        new(0, Clip.Art == RangedArt.Forge ? 22 : 52));
    public Trail Smoke
    {
        get
        {
            bool rain = Clip.Art == RangedArt.Plague;
            var front = new Vector2(Target.X, rain ? Top + 63 * Scale : Floor - 43 * Scale);
            return new(Hand, front, new Vector2(0, rain ? -Trail.Loft(Hand, front, 35) : 57));
        }
    }

    // Some techniques form directly on the victim, first at a vent or above
    // the formation. Never sweep a moving lamp across empty air for them.
    public Vector2 Emitter(float t) => Clip.Art switch
    {
        RangedArt.Fireball => Comet.At(t),
        RangedArt.Arrow or RangedArt.Pin or RangedArt.Needles or RangedArt.Volley or RangedArt.GlassHail => Arrow().At(t),
        RangedArt.Shadow or RangedArt.Nightfall => Arc(63).At(t),
        RangedArt.Arcane => Arc(Clip.Foe switch
        {
            EnemyKind.Gardener => 44,
            EnemyKind.Tollkeeper => 42,
            EnemyKind.Namesake => 37,
            _ => 65
        }).At(t),
        RangedArt.Poison => Arc(89).At(t),
        RangedArt.Web => Web.At(t),
        RangedArt.Flare or RangedArt.Forge or RangedArt.Crucible => t < .57f
            ? Vent.At(Ease(0, .57f, t)) : Vector2.Lerp(Vent.To, Target, Ease(.57f, 1, t)),
        RangedArt.Plague or RangedArt.Smoke => t < .68f
            ? Smoke.At(Ease(0, .68f, t)) : Vector2.Lerp(Smoke.To, Target, Ease(.68f, 1, t)),
        RangedArt.Slow => Vector2.Lerp(Hand, Target, t * (2 - t)),
        RangedArt.Breath => Vector2.Lerp(Joint, Target, t),
        RangedArt.EmberWard => Vector2.Lerp(Joint + Vector2.UnitX * (141 * Scale), Target, Ease(.33f, 1, t)),
        RangedArt.Storm => Vector2.Lerp(Vector2.Lerp(Hand, Crown, Spread(t)), Target, Leader(t)),
        RangedArt.Requiem => Vector2.Lerp(Toll, Target, t),
        RangedArt.Sanctuary => Vector2.Lerp(Vault(t), Target, Ease(.57f, 1, t)),
        RangedArt.HeavyAir => Vector2.Lerp(new(Target.X, Top + 23), Target, Ease(.17f, 1, t)),
        RangedArt.Eclipse => Vector2.Lerp(new(Target.X, Top + 89 * Scale), Target, Ease(.49f, 1, t)),
        RangedArt.Bloom => Vector2.Lerp(new(Target.X, Floor), Target, Ease(0, .74f, t)),
        RangedArt.Fetters => Vector2.Lerp(new(Target.X, Floor - 3), Target, Chain(t)),
        RangedArt.Hex or RangedArt.Exile or RangedArt.Oblivion or RangedArt.Collect => Target,
        _ => Vector2.Lerp(Hand, Target, t)
    };
}
