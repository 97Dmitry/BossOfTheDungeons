using BossOfTheDungeons.Desktop.Rendering.Enemies;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering;

// Sample the same bone, cell aspect ratio, facing and idle clock as ActorRig.
// A blade leaves a trace of where its tip was. Projectiles leave the hand
// at release and then travel independently of their owner's recovery.
internal readonly struct StrikePath
{
    private readonly ActionClip _clip;
    private readonly Skeleton _rig;
    private readonly float _seconds;
    private readonly int _width, _height;
    private readonly float _time;
    private readonly Pose _current;
    private readonly Spot _position;
    private readonly Vector2 _grip;
    public bool TraceBlade { get; }
    public bool Ranger { get; }

    public StrikePath(Illustrations art, CombatFilm film, ActionClip clip, float seconds)
    {
        _clip = clip;
        _time = film.Time;
        _current = film.Sample(clip.Actor);
        _position = film.Position(clip.Actor);
        var actor = film.Actor(clip.Actor);
        bool player = clip.Actor < 0;
        _rig = player ? Skeleton.For(actor.Class) : Skeleton.For(actor.Kind);
        Ranger = player && actor.Class == CharacterClassEnum.Ranger;
        _seconds = seconds + (player ? 0 : (int)actor.Kind * .31f);
        var source = player ? art.HeroFrame(actor.Class).Source : art.EnemyFrame(actor.Kind, film.Enraged(clip.Actor)).Source;
        float scale = (float)actor.Home.Size / Math.Max(source.Width, source.Height);
        _width = (int)(source.Width * scale);
        _height = (int)(source.Height * scale);
        TraceBlade = _rig.Form is RigType.Blade or RigType.Shield && _rig.Tool.Radius > 0 &&
            clip.Style is AttackStyle.Slash or AttackStyle.Overhead or AttackStyle.Crush or AttackStyle.Cleave;
        _grip = clip.Style switch
        {
            AttackStyle.Claw => BearArm.Claw(1),
            _ when !player && actor.Kind == EnemyKind.Widow =>
                film.Enraged(clip.Actor) ? new(.68f, .38f) : new(.64f, .70f),
            _ when !player && actor.Kind == EnemyKind.Leech => new(.633f, .37f),
            _ when !player && clip.Melee => actor.Kind switch
            {
                EnemyKind.Hound => new(.89f, .64f),
                EnemyKind.Viper => new(.82f, .27f),
                EnemyKind.Chimera => new(.89f, .53f),
                EnemyKind.Briar => new(.89f, .53f),
                EnemyKind.Kiln => new(.91f, .66f),
                _ when _rig.Tool.Radius > 0 => new(_rig.Tool.X2, _rig.Tool.Y2),
                _ => new(_rig.Grip, .48f)
            },
            AttackStyle.Shot when Ranger => new(.986f, .32f),
            AttackStyle.Shot when !player => new(.99f, .39f),
            AttackStyle.Spell when !player => actor.Kind switch
            {
                EnemyKind.Chimera => new(.89f, .53f),
                EnemyKind.Oracle => new(.914f, .354f),
                EnemyKind.Kiln => new(.575f, .57f),
                EnemyKind.Wisp => new(.736f, .43f),
                EnemyKind.Astronomer => new(.79f, .227f),
                EnemyKind.Namesake => new(.792f, .279f),
                EnemyKind.Gardener => new(.917f, .352f),
                EnemyKind.Iva => new(.814f, .157f),
                EnemyKind.Tollkeeper => new(.835f, .50f),
                EnemyKind.Ringer => new(.858f, .537f),
                EnemyKind.Smelter => new(.175f, .64f),
                EnemyKind.Cinderling => new(.71f, .275f),
                _ => new(_rig.Grip, .48f)
            },
            _ when _rig.Form == RigType.Caster => new(.87f, .32f),
            _ => new(_rig.Grip, .48f)
        };
    }

    private Vector2 Project(Vector2 point, float at)
    {
        // Current joints include recoil and a lethal reflection. Historical
        // samples follow the original swing or the instant of release.
        var spot = at == _time ? _position : _clip.Position(at);
        var pose = at == _time ? _current : _clip.Sample(at);
        var bones = _rig.Animate(_seconds + at - _time, pose);
        var local = bones.Project(_rig.Bind(point));
        if (pose.Paw.Weight > 0) local = new BearArm(_rig, bones, pose.Paw).Project(point, local);
        return new(spot.X + _clip.Direction * (local.X - .5f) * _width, spot.Floor + (local.Y - 1) * _height);
    }

    public Vector2 Joint(float u, float v) => Project(new(u, v), _time);
    public Vector2 Claw(int index, float at) => Project(BearArm.Claw(index), at);
    public Vector2 Source(float contact) => Project(_grip, _clip.Melee ? _time : Math.Min(_time, contact - _clip.Flight));

    public void Trace(Canvas canvas, float contact, Color tint)
    {
        float age = _time - contact;
        float opacity = Pose.Ease(-_clip.Flight, -.055f, age) * (1 - Pose.Ease(.035f, .156f, age));
        if (opacity <= 0) return;
        var tip = new Vector2(_rig.Tool.X2, _rig.Tool.Y2);
        var last = Project(tip, _time);
        Trail.Glow(canvas, last, 54, tint * (.75f * opacity));
        for (int i = 1; i <= 10; i++)
        {
            var next = Project(tip, _time - .012f * i);
            float gain = opacity * (11 - i) / 10;
            Trail.Stroke(canvas, next, last, 16 - i, tint * (gain * .75f));
            Trail.Stroke(canvas, next, last, 6 - i / 2, Canvas.Paper * gain);
            last = next;
        }
    }
}
