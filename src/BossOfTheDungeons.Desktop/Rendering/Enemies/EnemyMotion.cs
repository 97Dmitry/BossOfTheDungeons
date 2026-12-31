using BossOfTheDungeons.Domain.Enemies;
using static BossOfTheDungeons.Desktop.Rendering.Pose;

namespace BossOfTheDungeons.Desktop.Rendering.Enemies;

// Reach is the stopping distance in attacker widths, before allowing for the
// size of the defender. Wind and recovery include a planted, load-bearing pose.
internal readonly record struct EnemyMotion(float Reach, float Wind, float Flight, float Recovery)
{
    internal static EnemyMotion? For(EnemyKind kind, Move? move) => kind switch
    {
        EnemyKind.Bear when move == Move.Slam => new(.45f, .43f, .26f, .48f),
        EnemyKind.Bear when move == Move.Bleed => new(.41f, .28f, .21f, .4f),
        EnemyKind.Bear => new(.43f, .34f, .24f, .39f),
        EnemyKind.Hound => new(.46f, .16f, .16f, move == Move.Bleed ? .31f : .21f),
        EnemyKind.Viper => new(.36f, .25f, .12f, .29f),
        EnemyKind.Leech => new(.275f, .29f, .19f, .34f),
        EnemyKind.Widow => new(.35f, .22f, .17f, .34f),
        EnemyKind.Chimera => new(.38f, .25f, .195f, .32f),
        EnemyKind.Briar => new(.59f, .23f, .29f, .35f),
        EnemyKind.Revenant => new(.44f, .35f, .25f, .35f),
        EnemyKind.Bran or EnemyKind.Keeper => new(.34f, .36f, .235f, .37f),
        EnemyKind.Smelter or EnemyKind.Kiln => new(.38f, .31f, .23f, .32f),
        EnemyKind.Ringer => new(.39f, .31f, .26f, .31f),
        EnemyKind.Cinderling => new(.31f, .22f, .21f, .31f),
        _ => null
    };

    internal static Pose Travel(EnemyKind kind, Pose run) => kind switch
    {
        EnemyKind.Bear => run with { Crouch = run.Crouch * 1.36f, Swing = 0, Stride = run.Stride * .7f },
        EnemyKind.Viper => run with { Swing = 0, Lean = run.Lean * .48f, Reach = run.Stride * .58f },
        EnemyKind.Leech => run with { Swing = 0, Lean = run.Stride * .43f, Crouch = run.Crouch * .65f },
        EnemyKind.Widow => run with { Lean = run.Lean * .37f, Crouch = run.Crouch * .4f },
        EnemyKind.Hound or EnemyKind.Chimera => run with { Crouch = -.89f * Math.Abs(run.Lift), Swing = 0 },
        EnemyKind.Briar => run with { Stride = run.Stride * .4f, Lift = 0 },
        _ => run
    };

    internal static Pose Strike(EnemyKind kind, Move? move, AttackStyle style, float phase)
    {
        float wind = Pulse(0, .32f, .545f, phase);
        float hit = Pulse(.32f, .55f, .94f, phase);
        float follow = Pulse(.47f, .68f, 1, phase);
        float pull = move == Move.Feed ? follow : 0;
        float snap = .33f * Pulse(.08f, .4f, .54f, phase) - Pulse(.46f, .55f, .83f, phase);
        var swing = Pose.Strike(style, phase, 0);
        return kind switch
        {
            EnemyKind.Bear => PawPose.Swipe(move, phase),
            // Compress the hind legs, spring up, then tug sideways on a tearing bite.
            EnemyKind.Hound => new(1.05f * hit - .8f * wind, -.48f * hit + (move == Move.Bleed ? 1.32f : .3f) * follow,
                1.34f * hit - .5f * wind - .6f * follow, wind - 1.55f * hit + .45f * follow, Jaw: snap),
            // The base of the coil stays anchored as the neck darts down.
            EnemyKind.Viper => new(1.42f * hit - wind - .53f * pull, 1.09f * hit - .58f * wind,
                1.52f * hit - 1.1f * wind - .53f * pull, 1.86f * hit - .64f * wind, Jaw: snap),
            EnemyKind.Leech => new(1.32f * hit - .68f * wind, .57f * hit - .28f * wind,
                1.29f * hit - .64f * wind - .48f * follow, 1.49f * hit - .61f * wind),
            EnemyKind.Widow => new(.8f * hit - .41f * wind, .57f * wind - .66f * hit,
                1.48f * hit - .62f * pull, 1.07f * wind - 1.43f * hit + .68f * follow,
                Stride: -.45f * wind + .55f * hit, Lift: hit),
            EnemyKind.Chimera => new(1.19f * hit - .77f * wind, -.42f * hit + .8f * follow,
                1.45f * hit, .78f * wind - .64f * hit + .62f * follow, Travel: -1.32f * wind + hit, Jaw: snap),
            EnemyKind.Briar => new(hit - .68f * wind - .89f * pull, .7f * hit - 1.33f * wind,
                1.75f * hit - .72f * pull, .8f * follow),
            EnemyKind.Guard when move == Move.Slam => new(1.39f * hit - .69f * wind,
                -2.52f * wind + .61f * hit + 1.06f * follow, 1.26f * hit, -.89f * wind + .76f * follow),
            EnemyKind.Revenant or EnemyKind.Keeper => swing with
            {
                Swing = -1.95f * wind - 1.11f * hit + (move == Move.Crush ? .72f : .36f) * follow,
                Reach = 1.42f * hit,
                Lean = 1.31f * hit - .73f * wind
            },
            EnemyKind.Bran or EnemyKind.Smelter or EnemyKind.Ringer or EnemyKind.Kiln => swing with
            {
                Swing = -1.7f * wind + .49f * hit + .82f * follow,
                Crouch = -.85f * wind + (move == Move.Sentence ? 1.61f : 1.2f) * follow
            },
            EnemyKind.Cinderling => new(hit - .68f * wind, .75f * follow - 1.3f * wind,
                1.55f * hit, -1.15f * wind + 1.12f * follow),
            _ => swing
        };
    }
}
