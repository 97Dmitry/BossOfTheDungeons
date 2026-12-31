using BossOfTheDungeons.Desktop.Rendering.Enemies;
using BossOfTheDungeons.Desktop.Rendering.Ranged;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering;

// Positions are actor-local: +X faces the opponent and feet are at Y=1.
// The shared player/network poses contain no game state or simulation time.
internal readonly record struct Pose(float Lean = 0, float Swing = 0, float Reach = 0, float Crouch = 0,
    float Recoil = 0, float Death = 0, float Stride = 0, float Lift = 0, float Travel = 0, float Aside = 0,
    float Draw = 0, float Loosed = 0, PawPose Paw = default, float Jaw = 0)
{
    internal static float Ease(float a, float b, float t)
    {
        float v = Math.Clamp((t - a) / (b - a), 0, 1);
        return v * v * (3 - 2 * v);
    }

    internal static float Pulse(float a, float peak, float b, float t) =>
        Ease(a, peak, t) * (1 - Ease(peak, b, t));

    public static Pose Run(float steps, float weight, bool back, bool quick)
    {
        // The leg cycle follows distance, so slowing down into a plant slows the feet too.
        float swing = MathF.Sin(steps * MathF.PI);
        float lift = MathF.Cos(steps * MathF.PI);
        float lean = back ? -.26f : quick ? .86f : .63f;
        return new(weight * (lean + .10f * swing), weight * (-.29f - .35f * swing), weight * .17f * swing,
            weight * (.19f + .46f * lift * lift), Stride: weight * swing, Lift: weight * lift, Travel: weight);
    }

    public static Pose Strike(AttackStyle style, float t, int hit)
    {
        float wind = Pulse(0, .29f, .53f, t);
        float contact = Pulse(.29f, .55f, .96f, t);
        float follow = Pulse(.36f, .61f, 1, t);
        bool reverse = (hit & 1) != 0;
        return style switch
        {
            AttackStyle.Overhead => new(1.05f * contact - .82f * wind, 1.24f * follow - 1.46f * wind,
                .95f * contact, .78f * follow - .24f * wind),
            AttackStyle.Crush => new(1.15f * follow - .6f * wind, 1.56f * follow - 1.3f * wind,
                contact, 1.34f * follow - .38f * wind),
            AttackStyle.Thrust => new(1.14f * contact - .56f * wind, .32f * contact + .33f * wind,
                1.38f * contact - .72f * wind, .84f * wind + .45f * contact),
            AttackStyle.Hook => new(contact - .54f * wind - .52f * follow, .94f * wind - 1.2f * follow,
                1.48f * contact - .63f * follow, .91f * wind),
            AttackStyle.Cleave => new(1.04f * contact - .8f * wind, .72f * wind - .78f * follow,
                1.1f * contact - .61f * wind, .91f * wind + .49f * follow),
            AttackStyle.Rush => new(1.43f * contact - .52f * wind, -.85f * contact,
                1.31f * contact, wind + .79f * follow),
            AttackStyle.Bite => new(1.08f * contact - .68f * wind, .78f * follow - .44f * wind,
                1.13f * contact - .31f * wind, .9f * wind - .17f * contact),
            _ => new(contact - .65f * wind, (reverse ? -1 : 1) * (1.13f * follow - wind),
                .85f * contact, .72f * wind + .34f * follow)
        };
    }

    public static Pose Cast(RangedArt art, float t)
    {
        float build = Pulse(0, .205f, .32f, t);
        float release = Pulse(.215f, .32f, .94f, t);
        float pull = Pulse(.36f, .71f, 1, t);
        float aim = build + release;
        return art switch
        {
            RangedArt.Needles or RangedArt.Lance or RangedArt.Sparks =>
                new(1.11f * release - .8f * build, .33f * release - .92f * build,
                    release - .62f * build, .54f * build + .41f * release),
            RangedArt.Drain or RangedArt.Siphon or RangedArt.Collect =>
                new(.89f * release - .82f * pull, -.51f * aim + .78f * pull, release - .8f * pull, .28f * aim),
            RangedArt.Nightfall or RangedArt.Eclipse or RangedArt.Sanctuary or RangedArt.HeavyAir or
                RangedArt.Plague or RangedArt.GlassHail or RangedArt.Storm or RangedArt.Exile =>
                new(-.66f * build + .41f * pull, -1.26f * aim + .65f * pull, release, .87f * build - .39f * release),
            RangedArt.Crucible or RangedArt.Flare or RangedArt.Forge or RangedArt.Fetters or RangedArt.Bloom =>
                new(-.6f * build + .81f * release, -1.31f * build + 1.12f * release, release, -.38f * build + .96f * release),
            RangedArt.Breath =>
                new(-.75f * build + .92f * release, .45f * release, release - .57f * build, .81f * build + .25f * release),
            RangedArt.Fireball =>
                new(-.88f * build + 1.14f * release, .89f * build - .73f * release,
                    release - .61f * build, .92f * build - .14f * release),
            _ => new(.71f * release - .62f * build, -.86f * build + .19f * release, release, .4f * build)
        };
    }

    public static Pose Shoot(RangedArt art, float progress)
    {
        float draw = Pulse(0, .26f, .37f, progress);
        float release = Pulse(.235f, .32f, .84f, progress);
        float aim = art is RangedArt.Volley or RangedArt.GlassHail ? 1.48f : .45f;
        float brace = art == RangedArt.Pin ? .9f : .55f;
        return new(-brace * draw + .24f * release, -aim * draw, release, .49f * draw,
            Draw: draw * (1 - Ease(.32f, .39f, progress)),
            Loosed: Ease(.314f, .339f, progress) * (1 - Ease(.89f, 1, progress)));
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
    Attachment Tool = default, Attachment Staff = default, Vector2 Hinge = default)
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
        EnemyKind.Viper => new(RigType.Serpent, .56f, .23f, .75f, 3.12f, Hinge: new(.62f, .302f)),
        EnemyKind.Leech => new(RigType.Serpent, .56f, .32f, .78f, 2.96f,
            new(.84f, .13f, .74f, .71f, .061f)),
        EnemyKind.Hound => new(RigType.Beast, .58f, .47f, .77f, 3.45f, Hinge: new(.77f, .61f)),
        EnemyKind.Bear => new(RigType.Beast, .48f, .39f, .74f, 2.26f),
        EnemyKind.Chimera => new(RigType.Wing, .62f, .44f, .80f, 2.8f, Hinge: new(.817f, .54f)),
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
        float Arm, float Weapon, float Train, float Foot, float Hard, float Staff, float Jaw);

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
        float foot = Pose.Ease(.54f, .92f, v) * Math.Clamp((u - .5f) * 7, -1, 1);
        float depth = .14f * MathF.Sqrt(Math.Max(0, 1 - 4 * (u - .5f) * (u - .5f)));
        float jaw = 0;
        if (Hinge != default)
        {
            float dy = v - Hinge.Y;
            float lever = Pose.Ease(Hinge.X, .97f, u) * Pose.Ease(.25f, .13f, Math.Abs(dy));
            jaw = lever * Math.Clamp(dy * .81f, -.024f, .073f);
        }
        return new(point, depth, spine, head, arm, weapon, train, foot, Tool.Influence(point), Staff.Influence(point), jaw);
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
        var head = Bend(Shoulder, Neck, .1f, -.06f * pose.Lean + .026f * trailing, -.07f * pose.Lean) *
            Matrix.CreateTranslation(creature ? .081f * pose.Reach : 0, 0, 0) * spine;
        float raise = Form switch { RigType.Bow => .035f, RigType.Shield => .11f, _ => .21f };
        var arm = Bend(Shoulder, Neck + .06f, .1f, raise * pose.Swing - .026f * breath,
            .25f * pose.Reach, -.13f * pose.Reach) * Matrix.CreateTranslation(
            (creature ? .089f : .038f) * pose.Reach, -.027f * pose.Reach, 0) * spine;
        var weapon = Bend(Grip, .48f, .11f, Form == RigType.Blade ? .31f * pose.Swing : .055f * pose.Swing) * arm;
        float flutter = Form is RigType.Wing or RigType.Spirit ? .14f : .042f;
        var train = Bend(.37f, .43f, .07f, trailing * flutter + .17f * pose.Travel,
            -.16f * pose.Lean, trailing * .12f) * spine;
        var staff = Bend(Staff.X1, Staff.Y1, .05f, .12f * pose.Lean + .015f * breath) * root;
        return new(root, spine, head, arm, weapon, train, staff, pose.Stride, pose.Lift, Form, pose.Draw, pose.Jaw);
    }
}

internal readonly record struct Bones(Matrix Root, Matrix Spine, Matrix Head, Matrix Arm, Matrix Weapon,
    Matrix Train, Matrix Staff, float Stride, float Lift, RigType Form, float Draw, float Jaw)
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
        if (Form == RigType.Serpent)
        {
            lower.X += .056f * Lift * MathF.Sin(bind.Y * 9);
            lower.Y -= MathF.Abs(.025f * Stride * joint.Foot);
        }
        else if (Form != RigType.Spirit)
        {
            // Front and rear legs exchange support. A grounded foot moves back
            // against the root while the opposite knee and heel clear the floor.
            float foot = joint.Foot;
            if (Form == RigType.Spider) foot *= MathF.Cos(19 * bind.X);
            float lift = Math.Max(0, foot * Lift);
            lower.X += .152f * foot * Stride + .065f * lift * (1 - Math.Abs(foot));
            lower.Y -= .114f * lift;
        }
        var posed = Vector3.Lerp(lower, body, joint.Spine);
        posed.Y += Jaw * joint.Jaw;
        if (joint.Hard > 0) posed = Vector3.Lerp(posed, Vector3.Transform(bind, Weapon), joint.Hard);
        if (joint.Staff > 0) posed = Vector3.Lerp(posed, Vector3.Transform(bind, Staff), joint.Staff);
        if (Form == RigType.Bow && Draw > 0)
        {
            // Pull the rear hand towards the cheek, brace the bow hand, then
            // allow the limbs to spring back as the string returns to rest.
            float stringHand = Pose.Ease(.16f, 0, Math.Abs(bind.X - .5f)) *
                Pose.Ease(.12f, 0, Math.Abs(bind.Y - .32f));
            float bow = Pose.Ease(.62f, .74f, bind.X) * Pose.Ease(.69f, .57f, bind.Y);
            posed.X += Draw * (.063f * bow - .041f * stringHand);
        }
        float perspective = 1 / (1 - (posed.Z - joint.Depth) * .24f);
        return new(.5f + (posed.X - .5f) * perspective, 1 + (posed.Y - 1) * perspective);
    }
}
