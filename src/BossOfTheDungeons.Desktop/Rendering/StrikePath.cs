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
    private readonly Vector2 _grip;
    public bool TraceBlade { get; }
    public bool Ranger { get; }

    public StrikePath(Illustrations art, CombatFilm film, ActionClip clip, float seconds)
    {
        _clip = clip;
        _time = film.Time;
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
            AttackStyle.Bite => new(.88f, _rig.Neck + .12f),
            AttackStyle.Shot when Ranger => new(.986f, .32f),
            AttackStyle.Shot when !player => new(.99f, .39f),
            AttackStyle.Spell when !player && actor.Kind == EnemyKind.Chimera => new(.89f, .39f),
            AttackStyle.Spell when !player && actor.Kind == EnemyKind.Kiln => new(.57f, .46f),
            AttackStyle.Spell when !player && actor.Kind == EnemyKind.Ringer => new(.81f, .39f),
            _ when _rig.Form == RigType.Caster => new(.87f, .32f),
            _ => new(_rig.Grip, .48f)
        };
    }

    private Vector2 Project(Vector2 point, float at)
    {
        var spot = _clip.Position(at);
        var bones = _rig.Animate(_seconds + at - _time, _clip.Sample(at));
        var local = bones.Project(_rig.Bind(point));
        return new(spot.X + _clip.Direction * (local.X - .5f) * _width, spot.Floor + (local.Y - 1) * _height);
    }

    public Vector2 Joint(float u, float v) => Project(new(u, v), _time);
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
