using BossOfTheDungeons.Desktop.Rendering.Enemies;
using BossOfTheDungeons.Desktop.Rendering.Ranged;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using EnemyMove = BossOfTheDungeons.Domain.Enemies.Move;

namespace BossOfTheDungeons.Desktop.Rendering;

internal enum Gesture { Swing, Cast, Bow, Guard, Drink, Mend, Stagger, Brace }
internal enum AttackStyle { Slash, Thrust, Overhead, Cleave, Rush, Hook, Bite, Claw, Crush, Shot, Spell, Support }

// Actor numbers are stable formation slots. Non-negative slots are foes,
// negative slots are heroes (-1 is seat zero in both clients).
internal readonly record struct Spot(int X, int Floor, int Size)
{
    public Vector2 Centre => new(X, Floor - Size * .43f);
}

// Distances are in stage pixels and all times are in seconds. A melee combo
// owns one trip out and back, no matter how many hits the resolver produced.
internal sealed class ActionClip
{
    public int Actor { get; }
    public int Target { get; }
    public SkillId Skill { get; }
    public Move? Move { get; }
    public EnemyKind? Foe { get; }
    public AttackStyle Style { get; }
    public Gesture Gesture { get; }
    public RangedArt Art { get; }
    public RangedMotion Motion { get; }
    public float Start { get; }
    public float Hit { get; }
    public float End { get; }
    public float Length => End - Start;
    public float Arrival { get; }
    public float Departure { get; }
    public float Flight { get; }
    public int Hits { get; }
    public bool MultipleTargets { get; }
    public float Cadence { get; }
    public int Direction => Actor < 0 ? 1 : -1;
    public int Travel { get; }
    public int Steps { get; }
    public bool Melee => Gesture == Gesture.Swing;
    private readonly Spot _home;
    private readonly int _targetX;
    private readonly float _follow;
    private readonly float _lane;
    private readonly bool _quick;
    private readonly int _nextHit, _nextTravel;
    private readonly float _shiftStart, _shiftTime;
    public bool ChangesTarget => _shiftTime > 0;

    public static ActionClip Player(int actor, int target, CharacterClassEnum hero, SkillId skill, ActionKind kind,
        float start, Spot from, Spot to, int hits = 1, bool multiple = false, (int Hit, Spot To)? follow = null)
    {
        var style = skill switch
        {
            SkillId.Basic => hero switch
            {
                CharacterClassEnum.Ranger => AttackStyle.Shot,
                CharacterClassEnum.Mage or CharacterClassEnum.ShadowMage => AttackStyle.Spell,
                CharacterClassEnum.Shadow or CharacterClassEnum.Thief => AttackStyle.Thrust,
                CharacterClassEnum.Paladin => AttackStyle.Rush,
                _ => AttackStyle.Slash
            },
            SkillId.Pin or SkillId.Volley => AttackStyle.Shot,
            SkillId.Smite when hero == CharacterClassEnum.Paladin => AttackStyle.Rush,
            SkillId.SteelStrike or SkillId.Smite or SkillId.Harvest => AttackStyle.Overhead,
            SkillId.Sunder => AttackStyle.Crush,
            SkillId.Sweep => AttackStyle.Cleave,
            SkillId.Bloodletting or SkillId.DoubleStrike => AttackStyle.Slash,
            SkillId.Filch or SkillId.DistillVenom => AttackStyle.Thrust,
            SkillId.Hook => AttackStyle.Hook,
            SkillId.Bulwark or SkillId.Ram => AttackStyle.Rush,
            _ => AttackStyle.Spell
        };
        Gesture? support = kind switch
        {
            ActionKind.Guard => Gesture.Guard,
            ActionKind.Flask => Gesture.Drink,
            ActionKind.Revive => Gesture.Mend,
            _ when skill == SkillId.Bandage => Gesture.Mend,
            _ when skill is SkillId.Cover or SkillId.Shout => Gesture.Guard,
            _ => null
        };
        return new(actor, target, skill, null, style, start, from, to, hits, multiple, support,
            hero is CharacterClassEnum.Shadow or CharacterClassEnum.Thief, RangedMotion.Player(hero, skill), follow: follow);
    }

    public static ActionClip Brace(int actor, int partner, float start, Spot from, Spot to) =>
        new(actor, partner, default, null, AttackStyle.Support, start, from, to, 1, false,
            Gesture.Brace, false, RangedArt.None);

    public static ActionClip Enemy(int actor, int target, EnemyKind foe, Move? move, float start,
        Spot from, Spot to, bool interrupted = false)
    {
        Gesture? support = interrupted ? Gesture.Stagger : move switch
        {
            EnemyMove.Block or EnemyMove.Taunt => Gesture.Guard,
            EnemyMove.Restore or EnemyMove.Aid or EnemyMove.Cleanse => Gesture.Mend,
            _ => null
        };
        var body = Skeleton.For(foe).Form;
        var style = move switch
        {
            EnemyMove.Strike or EnemyMove.Bleed or EnemyMove.GlassHail when foe == EnemyKind.Roy => AttackStyle.Shot,
            EnemyMove.Strike or EnemyMove.Bleed or EnemyMove.Slam when foe == EnemyKind.Bear => AttackStyle.Claw,
            EnemyMove.Feed => AttackStyle.Bite,
            EnemyMove.Slam or EnemyMove.Crush or EnemyMove.Sentence => AttackStyle.Crush,
            EnemyMove.Poison when foe is EnemyKind.Viper or EnemyKind.Widow => AttackStyle.Bite,
            EnemyMove.Strike or EnemyMove.Bleed or EnemyMove.Fracture => body switch
            {
                RigType.Beast or RigType.Wing or RigType.Spider or RigType.Serpent => AttackStyle.Bite,
                RigType.Caster or RigType.Spirit => AttackStyle.Spell,
                _ when move == EnemyMove.Fracture => AttackStyle.Overhead,
                _ => AttackStyle.Slash
            },
            _ => AttackStyle.Spell
        };
        return new(actor, target, default, move, style, start, from, to, 1, false, support,
            foe is EnemyKind.Hound or EnemyKind.Viper or EnemyKind.Widow, RangedMotion.Enemy(foe, move), foe);
    }

    private ActionClip(int actor, int target, SkillId skill, Move? move, AttackStyle style, float start,
        Spot home, Spot to, int hits, bool multiple, Gesture? support, bool quick, RangedArt art, EnemyKind? foe = null,
        (int Hit, Spot To)? follow = null)
    {
        Actor = actor;
        Target = target;
        Skill = skill;
        Move = move;
        Foe = foe;
        Start = start;
        Style = support == null ? style : AttackStyle.Support;
        Gesture = support ?? style switch
        {
            AttackStyle.Shot => Gesture.Bow,
            AttackStyle.Spell => Gesture.Cast,
            _ => Gesture.Swing
        };
        Hits = Math.Max(1, hits);
        MultipleTargets = multiple;
        _home = home;
        _targetX = to.X;
        _quick = quick;
        int gap = Math.Abs(to.X - home.X);
        bool heavy = Style is AttackStyle.Overhead or AttackStyle.Crush;
        var strike = Melee && foe.HasValue ? EnemyMotion.For(foe.Value, move) : null;
        if (Melee)
        {
            // The stopping line is measured from the front of the defender.
            float reach = strike?.Reach ?? Style switch
            {
                AttackStyle.Bite or AttackStyle.Thrust or AttackStyle.Rush => .38f,
                AttackStyle.Hook => .56f,
                _ => .445f
            };
            int Distance(Spot stop) => Math.Max(0, Math.Abs(stop.X - home.X) - (int)(home.Size * reach + stop.Size * .19f));
            Travel = Distance(to);
            _nextTravel = follow.HasValue ? Distance(follow.Value.To) : Travel;
            Steps = Travel > 0 ? Math.Max(1, (int)MathF.Round(Travel / (home.Size * .54f))) : 0;
            _lane = Math.Min(1, Travel / 270f) * (home.Size > 245 ? 15 : 8);
        }

        float RunTime(int distance) => distance == 0 ? 0 : .14f + distance / (quick ? 2040f : foe == EnemyKind.Bear ? 1330f : 1560f);
        Arrival = start + RunTime(Travel);
        Art = Gesture is Gesture.Cast or Gesture.Bow ? art : RangedArt.None;
        Motion = RangedMotion.Timing(Art, gap);
        Cadence = Art != RangedArt.None ? Motion.Interval : quick ? .235f : .27f;
        Flight = Gesture switch
        {
            Gesture.Bow or Gesture.Cast => Motion.Flight,
            Gesture.Swing => strike?.Flight ?? (heavy || Style == AttackStyle.Cleave ? .22f : .155f),
            _ => 0
        };
        float wind = Gesture switch
        {
            Gesture.Bow or Gesture.Cast => Motion.Wind,
            Gesture.Brace => .37f,
            Gesture.Swing => strike?.Wind ?? (heavy ? .29f : quick ? .115f : .18f),
            _ => .22f
        };
        Hit = Arrival + wind + Flight;
        _follow = Gesture switch
        {
            Gesture.Cast or Gesture.Bow => Motion.Recovery,
            Gesture.Brace => .54f,
            Gesture.Swing => strike?.Recovery ?? (heavy ? .29f : .21f),
            _ => .25f
        };
        if (Melee && follow.HasValue)
        {
            _nextHit = follow.Value.Hit;
            _shiftStart = Hit + (_nextHit - .75f) * Cadence;
            _shiftTime = RunTime(Math.Abs(_nextTravel - Travel));
        }
        Departure = Hit + (Hits - 1) * Cadence + _follow + (ChangesTarget ? _shiftTime : multiple && Melee ? .16f : 0);
        End = Departure + RunTime(_nextTravel) * .85f;
    }

    public float Progress(float time) => (time - Start) / Length;
    public float Contact(int hit, Spot target)
    {
        if (ChangesTarget) return Hit + hit * Cadence + (hit >= _nextHit ? _shiftTime : 0);
        // A sweep propagates from the first struck rank through the rest.
        float delay = Melee ? Math.Min(Math.Abs(target.X - _targetX) / 4000f, .16f) : 0;
        return Hit + hit * Cadence + delay;
    }

    private const float Ramp = .18f;
    private static float Run(float t)
    {
        // Constant speed between short acceleration and braking phases.
        t = Math.Clamp(t, 0, 1);
        if (t < Ramp) return t * t / (2 * Ramp * (1 - Ramp));
        if (t > 1 - Ramp) return 1 - Run(1 - t);
        return (t - Ramp * .5f) / (1 - Ramp);
    }

    // Invert the travel curve at a foot plant, independently of frame rate.
    public float Plant(int step, bool retreat)
    {
        float distance = (float)step / Steps;
        float near = Math.Min(distance, 1 - distance);
        float t = near * (1 - Ramp) + Ramp * .5f;
        if (t < Ramp) t = MathF.Sqrt(near * 2 * Ramp * (1 - Ramp));
        if (distance > .5f) t = 1 - t;
        return retreat ? Departure + t * (End - Departure) : Start + t * (Arrival - Start);
    }

    public float Approach(float time)
    {
        if (Travel == 0) return 0;
        if (time < Arrival) return Run((time - Start) / (Arrival - Start));
        return time <= Departure ? 1 : Run((End - time) / (End - Departure));
    }

    public Spot Position(float time)
    {
        float p = Approach(time);
        float shift = ChangesTarget ? Run((time - _shiftStart) / _shiftTime) : 0;
        float travel = Travel + (_nextTravel - Travel) * shift;
        return _home with
        {
            X = _home.X + Direction * (int)MathF.Round(travel * p),
            Floor = _home.Floor + (int)MathF.Round(_lane * MathF.Sin(p * 2.45f) + 15 * MathF.Sin(shift * MathF.PI))
        };
    }

    public bool Crossing(float time, out float distance)
    {
        distance = 0;
        if (!ChangesTarget || time < _shiftStart || time >= _shiftStart + _shiftTime) return false;
        distance = Run((time - _shiftStart) / _shiftTime) * (_nextTravel - Travel) / (_home.Size * .54f);
        return true;
    }

    public float Focus(float time) => Pose.Ease(Start, Start + .16f, time) * (1 - Pose.Ease(End - .18f, End, time));

    public Pose Sample(float time)
    {
        float t = Progress(time);
        if (t is <= 0 or >= 1) return default;
        if (Crossing(time, out float distance)) return Pose.Run(distance, 1, distance < 0, _quick);
        if (Melee && (time < Arrival || time > Departure))
        {
            float p = Approach(time);
            bool back = time > Departure;
            float weight = Pose.Ease(0, .17f, p) * (1 - Pose.Ease(.81f, 1, p));
            var run = Pose.Run(p * Steps, weight, back, _quick);
            return Foe is { } foe ? EnemyMotion.Travel(foe, run) : run;
        }
        if (Gesture is Gesture.Guard or Gesture.Brace) return Pose.Guard(t);
        if (Gesture == Gesture.Stagger) return Pose.Hurt(t);
        if (Gesture is Gesture.Drink or Gesture.Mend) return Pose.Heal(t);

        var (phase, hit) = StrikeTiming(time);
        return Gesture switch
        {
            Gesture.Bow => Pose.Shoot(Art, phase),
            Gesture.Cast => Pose.Cast(Art, phase),
            _ when Foe is { } kind => EnemyMotion.Strike(kind, Move, Style, phase),
            _ => Pose.Strike(Style, phase, hit)
        };
    }

    // Both the painted animation and its effects peak on contact for blades
    // and on release for projectiles, including overlapping flights.
    public (float Phase, int Hit) StrikeTiming(float time)
    {
        if (ChangesTarget) time -= Math.Clamp(time - _shiftStart, 0, _shiftTime);
        float peak = Melee ? .55f : .32f;
        float first = Melee ? Hit : Hit - Flight;
        int hit = Math.Clamp((int)MathF.Floor((time - first) / Cadence + .75f), 0, Hits - 1);
        float age = time - (first + Cadence * hit);
        float before = hit == 0 ? first - Arrival : Cadence * .75f;
        float after = hit + 1 == Hits ? _follow + (Melee ? 0 : Flight) : Cadence * .25f;
        float phase = age <= 0 ? peak * (1 + age / before) : peak + (1 - peak) * age / after;
        return (phase, hit);
    }
}
