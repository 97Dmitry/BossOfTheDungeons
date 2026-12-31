using BossOfTheDungeons.Domain.Enemies;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering.Enemies;

// One mark, one impact. The victim is taken from the resolved seat, even in a
// room update that starts part way through an enemy turn.
internal readonly record struct EnemyFrame(Canvas C, ActionClip Clip, StrikePath Path, EnemyKind Kind,
    Vector2 Source, Vector2 Target, int Floor, float Scale, float Age, float T)
{
    // Even an exhausted caster may attempt a basic physical attack.
    internal static Action<EnemyFrame>? Contact(EnemyKind kind) => kind switch
    {
        EnemyKind.Bear => ClawImpact.Draw,
        EnemyKind.Hound or EnemyKind.Viper or EnemyKind.Chimera or EnemyKind.Widow or
            EnemyKind.Briar or EnemyKind.Leech => FangImpact.Draw,
        EnemyKind.Guard or EnemyKind.Revenant or EnemyKind.Keeper or EnemyKind.Ringer or
            EnemyKind.Bran or EnemyKind.Smelter or EnemyKind.Kiln or EnemyKind.Cinderling => ArmedImpact.Draw,
        _ => null
    };

    internal static void Draw(Canvas c, CombatFilm film, Illustrations art, Mark mark, float seconds)
    {
        var clip = mark.Origin;
        float age = film.Time - mark.At;
        if (age < -clip.Flight || age > .43f || clip.Foe is not { } kind) return;
        var path = new StrikePath(art, film, clip, seconds);
        var victim = film.Position(mark.Target);
        var target = victim.Centre + new Vector2(.12f * victim.Size, 0);
        var frame = new EnemyFrame(c, clip, path, kind, path.Source(mark.At), target, victim.Floor,
            victim.Size / 300f, age, Math.Clamp(1 + age / clip.Flight, 0, 1));
        Contact(kind)?.Invoke(frame);
    }
}
