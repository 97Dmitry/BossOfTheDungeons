using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering;

// Positions are actor-local: +X faces the opponent and feet are at Y=1.
// The shared player/network poses contain no game state or simulation time.
internal readonly record struct Pose(float Lean = 0, float Swing = 0, float Reach = 0, float Crouch = 0,
    float Dash = 0, float Recoil = 0, float Death = 0)
{
    internal static float Ease(float a, float b, float t)
    {
        float v = Math.Clamp((t - a) / (b - a), 0, 1);
        return v * v * (3 - 2 * v);
    }

    private static float Pulse(float a, float peak, float b, float t) =>
        Ease(a, peak, t) * (1 - Ease(peak, b, t));

    public static Pose Attack(float progress, bool cast = false)
    {
        // Brake before the strike, make contact at 55%, then let the weapon follow through.
        float wind = Pulse(0, .23f, .49f, progress);
        float contact = Pulse(.22f, .55f, .96f, progress);
        float follow = Pulse(.35f, .63f, 1, progress);
        if (cast)
            return new(.46f * contact - .6f * wind, -.48f * wind + .22f * follow, contact, .35f * wind);
        return new(contact - .65f * wind, follow - wind, contact * .75f, .85f * wind + .34f * follow,
            Ease(.18f, .53f, progress) * (1 - Ease(.64f, .97f, progress)));
    }

    public static Pose Shoot(float progress)
    {
        float draw = Pulse(0, .22f, .35f, progress);
        float release = Pulse(.24f, .37f, .89f, progress);
        return new(-.46f * draw + .3f * release, -.1f * draw, release - draw * .65f, .2f * draw);
    }

    public static Pose Guard(float progress)
    {
        float lift = Ease(0, .28f, progress) * (1 - Ease(.7f, 1, progress));
        return new(.55f * lift, -.65f * lift, .62f * lift, lift);
    }

    public static Pose Heal(float progress)
    {
        float lift = Pulse(0, .45f, 1, progress);
        return new(-.6f * lift, -.9f * lift, -.38f * lift, .24f * lift);
    }

    public static Pose Hurt(float progress)
    {
        float force = Pulse(0, .21f, 1, progress);
        return new(-force, .36f * force, -.2f * force, .65f * force, Recoil: force);
    }

    public static Pose Fall(float progress) => new(Death: Math.Clamp(progress, 0, 1));
}

internal enum RigType { Blade, Shield, Caster, Bow, Beast, Serpent, Spirit, Wing, Spider }

// Hard equipment follows its grip instead of bending with cloth or joints underneath.
// Endpoints are measured in the facing-right bind pose.
internal readonly record struct Attachment(float X1, float Y1, float X2, float Y2, float Radius)
{
    public float Influence(Vector2 point)
    {
        if (Radius <= 0) return 0;
        var shaft = new Vector2(X2 - X1, Y2 - Y1);
        var offset = point - new Vector2(X1, Y1);
        float along = Math.Clamp(Vector2.Dot(offset, shaft) / shaft.LengthSquared(), 0, 1);
        return Pose.Ease(Radius + .065f, Radius, (offset - shaft * along).Length());
    }
}

// The bind points describe the anatomies and equipment in the different sprite cells.
// In particular a serpent's coil, a biped's feet and a floating wisp have different constraints.
internal readonly record struct Skeleton(RigType Form, float Shoulder, float Neck, float Grip, float Rate,
    Attachment Tool = default, Attachment Staff = default)
{
    public bool Airborne => Form == RigType.Spirit;

    public static Skeleton For(CharacterClassEnum hero) => hero switch
    {
        CharacterClassEnum.Warrior => new(RigType.Blade, .53f, .31f, .63f, 2.45f,
            new(.54f, .51f, .97f, .33f, .083f)),
        CharacterClassEnum.Shadow => new(RigType.Blade, .69f, .29f, .78f, 3.64f,
            new(.79f, .5f, .97f, .63f, .068f)),
        CharacterClassEnum.Mage => new(RigType.Caster, .64f, .34f, .76f, 2.17f,
            new(.89f, .36f, .88f, .21f, .066f), new(.15f, .94f, .33f, .13f, .045f)),
        CharacterClassEnum.ShadowMage => new(RigType.Caster, .61f, .33f, .76f, 2.07f,
            new(.87f, .37f, .88f, .29f, .083f), new(.20f, .95f, .33f, .17f, .052f)),
        CharacterClassEnum.Rogue => new(RigType.Blade, .51f, .34f, .63f, 2.93f,
            new(.62f, .46f, .96f, .28f, .087f)),
        CharacterClassEnum.Thief => new(RigType.Blade, .67f, .31f, .76f, 3.37f,
            new(.91f, .33f, .92f, .46f, .079f)),
        CharacterClassEnum.Paladin => new(RigType.Shield, .62f, .31f, .74f, 2.22f,
            new(.86f, .27f, .85f, .65f, .125f)),
        CharacterClassEnum.Ranger => new(RigType.Bow, .52f, .28f, .72f, 2.7f,
            new(.8f, .11f, .79f, .54f, .145f)),
        _ => throw new ArgumentOutOfRangeException(nameof(hero))
    };

    public static Skeleton For(EnemyKind enemy) => enemy switch
    {
        EnemyKind.Viper => new(RigType.Serpent, .56f, .23f, .75f, 3.12f),
        EnemyKind.Leech => new(RigType.Serpent, .56f, .32f, .78f, 2.96f,
            new(.84f, .13f, .74f, .71f, .061f)),
        EnemyKind.Hound or EnemyKind.Bear => new(RigType.Beast, .58f, .47f, .77f, 3.45f),
        EnemyKind.Chimera => new(RigType.Wing, .62f, .44f, .80f, 2.8f),
        EnemyKind.Widow => new(RigType.Spider, .52f, .43f, .69f, 3.5f),
        EnemyKind.Guard => new(RigType.Shield, .48f, .3f, .68f, 2.1f,
            new(.66f, .57f, .97f, .37f, .065f)),
        EnemyKind.Revenant => new(RigType.Blade, .54f, .27f, .67f, 1.99f,
            new(.55f, .49f, .97f, .77f, .092f)),
        EnemyKind.Keeper => new(RigType.Blade, .49f, .31f, .65f, 1.86f,
            new(.34f, .59f, .86f, .78f, .109f)),
        EnemyKind.Tollkeeper => new(RigType.Caster, .56f, .28f, .81f, 1.75f,
            new(.84f, .28f, .84f, .56f, .137f), new(.38f, .32f, .27f, .52f, .105f)),
        EnemyKind.Oracle or EnemyKind.Wisp => new(RigType.Spirit, .61f, .34f, .78f, 2.6f),
        EnemyKind.Astronomer => new(RigType.Caster, .56f, .3f, .74f, 2.2f,
            new(.76f, .25f, .72f, .21f, .174f)),
        EnemyKind.Gardener => new(RigType.Caster, .56f, .3f, .74f, 2.2f,
            Staff: new(.3f, .94f, .21f, .1f, .041f)),
        EnemyKind.Ringer => new(RigType.Blade, .48f, .29f, .58f, 1.87f,
            new(.26f, .64f, .81f, .39f, .107f)),
        EnemyKind.Iva => new(RigType.Caster, .56f, .3f, .74f, 2.2f,
            new(.78f, .055f, .78f, .495f, .069f)),
        EnemyKind.Kiln => new(RigType.Shield, .5f, .3f, .68f, 1.94f),
        EnemyKind.Smelter => new(RigType.Shield, .5f, .3f, .68f, 1.94f,
            new(.74f, .49f, .88f, .38f, .117f)),
        EnemyKind.Bran => new(RigType.Shield, .5f, .3f, .68f, 1.94f,
            new(.22f, .68f, .85f, .59f, .107f)),
        EnemyKind.Roy => new(RigType.Bow, .5f, .3f, .68f, 2.85f,
            new(.56f, .44f, .95f, .41f, .107f)),
        EnemyKind.Namesake => new(RigType.Caster, .55f, .31f, .71f, 2.6f,
            new(.69f, .41f, .81f, .38f, .136f)),
        EnemyKind.Briar or EnemyKind.Cinderling => new(RigType.Blade, .55f, .31f, .71f, 2.88f),
        _ => throw new ArgumentOutOfRangeException(nameof(enemy))
    };

    public readonly record struct Joint(Vector2 Point, float Depth, float Spine, float Head,
        float Arm, float Weapon, float Train, float Foot, float Hard, float Staff);

    public Joint Bind(Vector2 point)
    {
        float u = point.X, v = point.Y;
        bool low = Form is RigType.Beast or RigType.Wing or RigType.Spider;
        bool animal = low || Form == RigType.Serpent;
        float spine = Pose.Ease(.95f, low ? .46f : .56f, v);
        float head = Pose.Ease(Neck + .12f, Neck - .08f, v) * Pose.Ease(Shoulder - .24f, Shoulder, u);
        float arm = Pose.Ease(Shoulder - .07f, Grip + .05f, u);
        if (animal) arm *= Pose.Ease(.77f, .48f, v);
        else if (Form != RigType.Bow)
            arm *= Pose.Ease(.79f, .5f, v) * Pose.Ease(Neck - .17f, Neck + .08f, v);
        float weapon = Pose.Ease(Grip - .09f, Grip + .1f, u);
        float train = Pose.Ease(.42f, .15f, u) * Pose.Ease(.97f, .77f, v);
        float foot = Pose.Ease(.63f, .96f, v) * (2 * u - 1);
        float depth = .14f * MathF.Sqrt(Math.Max(0, 1 - 4 * (u - .5f) * (u - .5f)));
        return new(point, depth, spine, head, arm, weapon, train, foot, Tool.Influence(point), Staff.Influence(point));
    }

    // Rigid rotations around local bone pivots, composed from hips to weapon.
    public Bones Animate(float seconds, Pose pose)
    {
        static Matrix Bend(float x, float y, float z, float roll, float yaw = 0, float pitch = 0) =>
            Matrix.CreateTranslation(-x, -y, -z) * Matrix.CreateFromYawPitchRoll(yaw, pitch, roll)
            * Matrix.CreateTranslation(x, y, z);

        float breath = MathF.Sin(seconds * Rate);
        float trailing = MathF.Sin(seconds * Rate - 1.1f);
        float collapse = Pose.Ease(.09f, .98f, pose.Death);
        bool creature = Form is RigType.Beast or RigType.Wing or RigType.Spider or RigType.Serpent;
        float rise = Airborne ? -.038f * (1 + breath) : 0;
        var root = Bend(.5f, 1, 0, -.54f * collapse, .13f * collapse, -.85f * collapse) *
            Matrix.CreateTranslation(-.055f * pose.Recoil, rise, 0);
        float shift = Form == RigType.Serpent ? .038f * breath : .005f * trailing;
        var spine = Bend(.5f, .64f, .09f, .14f * pose.Lean + .017f * breath,
            .18f * pose.Lean, -.11f * pose.Crouch) * Matrix.CreateTranslation(
            shift + .041f * pose.Lean, .05f * pose.Crouch - .012f * breath, .035f * pose.Lean) * root;
        var head = Bend(Shoulder, Neck, .1f, -.06f * pose.Lean + .026f * trailing, -.07f * pose.Lean) * spine;
        float raise = Form switch { RigType.Bow => .035f, RigType.Shield => .11f, _ => .21f };
        var arm = Bend(Shoulder, Neck + .06f, .1f, raise * pose.Swing - .026f * breath,
            .25f * pose.Reach, -.13f * pose.Reach) * Matrix.CreateTranslation(
            (creature ? .089f : .038f) * pose.Reach, -.027f * pose.Reach, 0) * spine;
        var weapon = Bend(Grip, .48f, .11f, Form == RigType.Blade ? .31f * pose.Swing : .055f * pose.Swing) * arm;
        float flutter = Form is RigType.Wing or RigType.Spirit ? .14f : .042f;
        var train = Bend(.37f, .43f, .07f, trailing * flutter + .1f * pose.Dash,
            -.16f * pose.Lean, trailing * .12f) * spine;
        var staff = Bend(Staff.X1, Staff.Y1, .05f, .12f * pose.Lean + .015f * breath) * root;
        return new(root, spine, head, arm, weapon, train, staff, pose.Dash, Form == RigType.Serpent);
    }
}

internal readonly record struct Bones(Matrix Root, Matrix Spine, Matrix Head, Matrix Arm, Matrix Weapon,
    Matrix Train, Matrix Staff, float Stride, bool Coiled)
{
    public Vector2 Project(Skeleton.Joint joint)
    {
        var bind = new Vector3(joint.Point, joint.Depth);
        var body = Vector3.Transform(bind, Spine);
        if (joint.Head > 0) body = Vector3.Lerp(body, Vector3.Transform(bind, Head), joint.Head);
        if (joint.Arm > 0)
        {
            var limb = Vector3.Lerp(Vector3.Transform(bind, Arm), Vector3.Transform(bind, Weapon), joint.Weapon);
            body = Vector3.Lerp(body, limb, joint.Arm);
        }
        if (joint.Train > 0) body = Vector3.Lerp(body, Vector3.Transform(bind, Train), joint.Train);
        var lower = Vector3.Transform(bind, Root);
        if (!Coiled)
        {
            lower.X += joint.Foot * Stride * .094f;
            lower.Y -= Math.Max(0, -joint.Foot) * MathF.Sin(Stride * MathF.PI) * .19f;
        }
        var posed = Vector3.Lerp(lower, body, joint.Spine);
        if (joint.Hard > 0) posed = Vector3.Lerp(posed, Vector3.Transform(bind, Weapon), joint.Hard);
        if (joint.Staff > 0) posed = Vector3.Lerp(posed, Vector3.Transform(bind, Staff), joint.Staff);
        float perspective = 1 / (1 - (posed.Z - joint.Depth) * .24f);
        return new(.5f + (posed.X - .5f) * perspective, 1 + (posed.Y - 1) * perspective);
    }
}
