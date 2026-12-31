using BossOfTheDungeons.Desktop.Rendering.Enemies;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering;

// Painted frames own the spell emitters. The articulated paw and melee trails
// still use continuous paths between their key poses.
// A blade leaves a trace of where its tip was. Projectiles leave the hand
// at release and then travel independently of their owner's recovery.
internal readonly struct StrikePath
{
    private readonly ActionClip _clip;
    private readonly Fighter _actor;
    private readonly bool _enraged;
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
        _actor = actor;
        _enraged = clip.Actor >= 0 && film.Enraged(clip.Actor);
        bool player = clip.Actor < 0;
        _rig = player ? Skeleton.For(actor.Class) : Skeleton.For(actor.Kind);
        Ranger = player && actor.Class == CharacterClassEnum.Ranger;
        _seconds = seconds + (player ? 0 : (int)actor.Kind * .31f);
        var source = player ? FrameAtlas.Hero(actor.Class).Frames[Frames.Ready].Source :
            art.EnemyFrame(actor.Kind, _enraged).Source;
        float scale = (float)actor.Home.Size / Math.Max(source.Width, source.Height);
        _width = (int)(source.Width * scale);
        _height = (int)(source.Height * scale);
        TraceBlade = _rig.Form is RigType.Blade or RigType.Shield && _rig.Tool.Radius > 0 &&
            clip.Style is AttackStyle.Slash or AttackStyle.Overhead or AttackStyle.Crush or AttackStyle.Cleave;
        _grip = clip.Style switch
        {
            AttackStyle.Claw => BearArm.Claw(1),
            _ when !player && actor.Kind == EnemyKind.Widow =>
                _enraged ? new(.68f, .38f) : new(.64f, .70f),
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
    private Vector2 AtFrame(float at)
    {
        int frame = Frames.Action(_clip, at);
        var spot = _clip.Position(at);
        return _clip.Actor < 0 ? FrameSockets.Weapon(_actor.Class, frame, spot) :
            FrameSockets.Invocation(_actor.Kind, _enraged, frame, spot);
    }

    public Vector2 Emitter => AtFrame(_time);
    public (Vector2 Top, Vector2 Nock, Vector2 Bottom) Bow => FrameSockets.Bow(Frames.Action(_clip, _time), _position);

    public Vector2 Source(float contact)
    {
        if (_clip.Melee) return _clip.Actor < 0 ? Emitter : Project(_grip, _time);
        return AtFrame(Math.Min(_time, contact - _clip.Flight));
    }

    private Vector2 Tip(Vector2 tip, float at, float contact)
    {
        if (_clip.Actor >= 0) return Project(tip, at);
        // Sweep across the gap between the drawn poses. A second cut runs
        // in the opposite direction without a second trip to the defender.
        var spot = _clip.Position(contact);
        bool rising = _clip.StrikeTiming(contact).Hit % 2 == 1;
        var start = FrameSockets.Weapon(_actor.Class, rising ? 12 : 11, spot);
        var strike = FrameSockets.Weapon(_actor.Class, 13, spot);
        var end = FrameSockets.Weapon(_actor.Class, rising ? 11 : 12, spot);
        if (at >= contact) return Vector2.Lerp(strike, end, Pose.Ease(contact + .03f, contact + .14f, at));
        float progress = Pose.Ease(contact - _clip.Flight, contact, at);
        var arc = new Vector2(strike.X, start.Y);
        return Vector2.Lerp(Vector2.Lerp(start, arc, progress), Vector2.Lerp(arc, strike, progress), progress);
    }

    public void Trace(Canvas canvas, float contact, Color tint)
    {
        float age = _time - contact;
        float opacity = Pose.Ease(-_clip.Flight, -.055f, age) * (1 - Pose.Ease(.035f, .156f, age));
        if (opacity <= 0) return;
        var tip = new Vector2(_rig.Tool.X2, _rig.Tool.Y2);
        var last = Tip(tip, _time, contact);
        Trail.Glow(canvas, last, 54, tint * (.75f * opacity));
        for (int i = 1; i <= 10; i++)
        {
            var next = Tip(tip, _time - .012f * i, contact);
            float gain = opacity * (11 - i) / 10;
            Trail.Stroke(canvas, next, last, 16 - i, tint * (gain * .75f));
            Trail.Stroke(canvas, next, last, 6 - i / 2, Canvas.Paper * gain);
            last = next;
        }
    }
}
