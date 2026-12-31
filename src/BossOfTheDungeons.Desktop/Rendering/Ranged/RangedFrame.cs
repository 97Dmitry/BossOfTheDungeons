using BossOfTheDungeons.Desktop.Rendering.Enemies;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering.Ranged;

internal enum RangedArt
{
    None,
    Arrow, Pin, Volley, Needles, GlassHail,
    Arcane, Storm, Lance, Sparks, Shock, Sanctuary, Overtone, Vespers, Requiem, Toll,
    Shadow, Hex, Nightfall, Drain, Siphon, Collect, Eclipse, Oblivion, Plague, Smoke, Poison, Bloom,
    Fireball, Crucible, Cauterize, EmberWard, Breath, Flare, Forge,
    Web, Fetters, Slow, HeavyAir, Exile
}

internal enum BrushKind { Beam, Plume, Mist, Shard }

// One sample per confirmed contact. Hand follows the actor during preparation
// and is fixed at the release joint during flight. Target is the victim's chest.
internal readonly record struct RangedFrame(Canvas C, StrikePath Path, FlightPath Route,
    float Time, float Age, float Wind, float T, float Rest)
{
    public ActionClip Clip => Route.Clip;
    public Vector2 Hand => Route.Hand;
    public Vector2 Target => Route.Target;
    public int Slot => Route.Slot;
    public int Hit => Route.Hit;
    public int Floor => Route.Floor;
    public float Top => Route.Top;
    public float Scale => Route.Scale;
    public bool Primary => Slot == Clip.Target;
    public RangedArt Art => Clip.Art;
    public int Direction => Clip.Direction;
    public float Fade => 1 - Pose.Ease(.08f, 1, Rest);
    public bool Charging => Age < -Clip.Flight;
    public bool Ranger => Path.Ranger;
    public Vector2 Joint(float u, float v) => Path.Joint(u, v);

    public static void Draw(Canvas c, CombatFilm film, Illustrations art, Mark mark, float seconds)
    {
        var clip = mark.Origin;
        float age = film.Time - mark.At;
        if (!Active(clip, mark.Hit, age)) return;
        var path = new StrikePath(art, film, clip, seconds);
        var (wind, t, rest) = Progress(clip, mark.Hit, age);
        var frame = new RangedFrame(c, path, FlightPath.For(film, mark, path),
            film.Time - clip.Start, age, wind, t, rest);
        if (clip.Foe is { } kind)
        {
            Invocation.Draw(frame, kind);
            if (RelicImpact.Draw(frame)) return;
        }
        switch (clip.Art)
        {
            case RangedArt.Arrow or RangedArt.Pin or RangedArt.Volley or RangedArt.Needles or RangedArt.GlassHail:
                Archery.Draw(frame);
                break;
            case RangedArt.Arcane or RangedArt.Storm or RangedArt.Lance or RangedArt.Sparks or RangedArt.Shock or
                RangedArt.Sanctuary or RangedArt.Overtone or RangedArt.Vespers or RangedArt.Requiem or RangedArt.Toll:
                Tempest.Draw(frame);
                break;
            case RangedArt.Shadow or RangedArt.Hex or RangedArt.Nightfall or RangedArt.Drain or RangedArt.Siphon or
                RangedArt.Collect or RangedArt.Eclipse or RangedArt.Oblivion or RangedArt.Plague or RangedArt.Smoke or
                RangedArt.Poison or RangedArt.Bloom:
                Umbral.Draw(frame);
                break;
            case RangedArt.Fireball or RangedArt.Crucible or RangedArt.Cauterize or RangedArt.EmberWard or
                RangedArt.Breath or RangedArt.Flare or RangedArt.Forge:
                Inferno.Draw(frame);
                break;
            case RangedArt.Web or RangedArt.Fetters or RangedArt.Slow or RangedArt.HeavyAir or RangedArt.Exile:
                Bindings.Draw(frame);
                break;
            default: throw new InvalidOperationException($"Missing animation for {clip.Art}");
        }
    }

    private static float Windup(ActionClip clip, int hit) => hit == 0 ? clip.Motion.Wind : clip.Cadence * .75f;
    internal static bool Active(ActionClip clip, int hit, float age) =>
        age >= -clip.Flight - Windup(clip, hit) && age < clip.Motion.Recovery;
    internal static float Charge(ActionClip clip, int hit, float age) =>
        Math.Clamp(1 + (age + clip.Flight) / Windup(clip, hit), 0, 1);
    internal static (float Wind, float T, float Recovery) Progress(ActionClip clip, int hit, float age) =>
        (Charge(clip, hit, age), Math.Clamp(1 + age / clip.Flight, 0, 1), Math.Clamp(age / clip.Motion.Recovery, 0, 1));
}
