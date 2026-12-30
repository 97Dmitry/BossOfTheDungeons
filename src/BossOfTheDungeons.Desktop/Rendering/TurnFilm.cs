using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Rendering;

internal enum Gesture { Swing, Cast, Bow, Guard, Drink, Mend, Stagger }

internal readonly record struct ActionClip(int Actor, int Target, Gesture Gesture, SkillId Skill,
    Move? Move, float Start, float Length)
{
    public float Hit => Start + Length * .55f;
    public float Progress(float time) => (time - Start) / Length;

    public Pose Sample(float time)
    {
        float t = Progress(time);
        return Gesture switch
        {
            Gesture.Guard => Pose.Guard(t),
            Gesture.Stagger => Pose.Hurt(t),
            Gesture.Drink or Gesture.Mend => Pose.Heal(t),
            Gesture.Bow => Pose.Shoot(t),
            _ => Pose.Attack(t, Gesture == Gesture.Cast)
        };
    }
}

internal readonly record struct Mark(BattleEvent Event, int Target, float At, ActionClip Origin, int Hit = 0)
{
    public bool Hurts => Event.Kind is EventKind.Strike or EventKind.Ailment or EventKind.Harvest
        or EventKind.Reflection or EventKind.Execution or EventKind.Explosion or EventKind.EnemyStrike
        or EventKind.WoundDamage or EventKind.Wave or EventKind.Collapse;
}

// A read-only edit of one resolved move, including any automatic reactions and enemy moves.
// The draw loop samples this track. No re-resolution, RNG, journal writes or callbacks.
internal sealed class TurnFilm
{
    internal const int Hero = -1;
    public Battle Before { get; }
    public CharacterClassEnum Class { get; }
    private readonly List<ActionClip> _actions = [];
    private readonly List<Mark> _marks = [];
    public IReadOnlyList<ActionClip> Actions => _actions;
    public IReadOnlyList<Mark> Marks => _marks;
    public float Time { get; private set; }
    public float Duration { get; }
    public bool Ended => Time >= Duration;
    public ActionClip Current => _actions.Last(clip => Time >= clip.Start);

    public TurnFilm(PlayedTurn turn, CharacterClassEnum hero)
        : this(turn.Before, turn.Command, turn.Result, hero) { }

    public static TurnFilm? Opening(Battle battle, CharacterClassEnum hero) =>
        battle.OpeningEvents.Any(e => e.Kind == EventKind.EnemyMove)
            ? new TurnFilm(battle, null, new Forecast(battle, battle.OpeningEvents), hero) : null;

    private TurnFilm(Battle before, Command? command, Forecast result, CharacterClassEnum hero)
    {
        Before = before;
        Class = hero;
        ActionClip clip = default;
        if (command is { } order)
        {
            var gesture = order.Kind switch
            {
                ActionKind.Guard => Gesture.Guard,
                ActionKind.Flask => Gesture.Drink,
                _ => Technique(hero, order.Skill)
            };
            clip = new(Hero, order.Target, gesture, order.Skill, null, 0, .56f);
            _actions.Add(clip);
        }
        float at = clip.Hit;
        int[] hits = new int[before.Enemies.Count];
        bool periodic = false;
        foreach (var e in result.Events)
        {
            if (e.Kind is EventKind.Reaction or EventKind.EnemyMove or EventKind.Interrupted)
            {
                float start = _actions.Count == 0 ? 0 : Math.Max(at + .12f, clip.Start + clip.Length - .08f);
                clip = e.Kind switch
                {
                    EventKind.Reaction => new(Hero, e.Subject, Technique(hero, e.Skill), e.Skill, null, start, .46f),
                    EventKind.Interrupted => new(e.Subject, e.Subject, Gesture.Stagger, default, e.InterruptedMove, start, .36f),
                    _ => new(e.Subject, e.Amount, EnemyGesture(e.ExecutedMove, before.Enemies[e.Subject].Kind), default, e.ExecutedMove, start,
                        e.ExecutedMove is { } move && Intent.IsHeavy(move) ? .56f : .45f)
                };
                _actions.Add(clip);
                at = clip.Hit;
                Array.Clear(hits);
                periodic = false;
            }
            int target = e.Kind switch
            {
                EventKind.EnemyStrike or EventKind.Wound or EventKind.WoundDamage or EventKind.Wave or
                    EventKind.Collapse or EventKind.Prayer or EventKind.Guard or EventKind.Flask or
                    EventKind.Barrier or EventKind.Leech or EventKind.Empowered => Hero,
                _ => e.Subject
            };
            // Damage over time has no projectile and follows the original hit.
            if (e.Kind is EventKind.Ailment or EventKind.WoundDamage or EventKind.Wave && !periodic)
            {
                at += .21f;
                periodic = true;
            }
            int hit = 0;
            if (e.Kind is EventKind.Explosion or EventKind.Reflection or EventKind.Execution) at += .055f;
            if (e.Kind is EventKind.Enrage or EventKind.ThirdPhase) at += .1f;
            float contact = at;
            if (e.Kind == EventKind.Strike)
            {
                // Area attacks may make multiple passes. Synchronise the same hit across
                // all targets even though resolution visits one enemy at a time.
                hit = hits[target]++;
                contact = clip.Hit + hit * .115f;
                at = Math.Max(at, contact);
            }
            _marks.Add(new(e, target, contact, clip, hit));
        }
        // Only enemies have explicit death events. The hero can also fall between moves.
        if (result.Next.Life == 0) _marks.Add(new(new(EventKind.Death), Hero, at, clip));
        _marks = _marks.OrderBy(mark => mark.At).ToList();
        Duration = Math.Max(clip.Start + clip.Length, at + (_marks.Any(m => m.Event.Kind == EventKind.Death) ? .47f : .32f));
    }

    internal static Gesture Technique(CharacterClassEnum hero, SkillId skill)
    {
        if (skill is SkillId.Pin or SkillId.Volley || skill == SkillId.Basic && hero == CharacterClassEnum.Ranger)
            return Gesture.Bow;
        return Skill.Get(skill).Type != DamageType.PhysicalDamage ||
            skill == SkillId.Basic && hero is CharacterClassEnum.Mage or CharacterClassEnum.ShadowMage
            ? Gesture.Cast : Gesture.Swing;
    }

    internal static Gesture EnemyGesture(Move? move, EnemyKind actor) => move switch
    {
        Move.Block or Move.Taunt => Gesture.Guard,
        Move.Strike or Move.Bleed or Move.GlassHail when actor == EnemyKind.Roy => Gesture.Bow,
        Move.Restore or Move.Aid or Move.Cleanse => Gesture.Mend,
        Move.Strike or Move.Slam or Move.Bleed or Move.Fracture or Move.Feed or Move.Crush or Move.Poison => Gesture.Swing,
        _ => Gesture.Cast
    };

    public void Advance(float dt) => Time = Math.Clamp(Time + dt, Time, Duration);

    public Pose Sample(int actor)
    {
        var pose = default(Pose);
        foreach (var clip in _actions)
            if (clip.Actor == actor && clip.Progress(Time) is >= 0 and <= 1)
                pose = clip.Sample(Time);
        foreach (var mark in _marks)
        {
            if (mark.At > Time) break;
            if (mark.Target != actor) continue;
            float age = Time - mark.At;
            if (mark.Event.Kind == EventKind.Death) return Pose.Fall(age / .46f);
            if (mark.Hurts && age < .24f) pose = Pose.Hurt(age / .24f);
        }
        return pose;
    }

    public bool Enraged(int slot) => Before.Enemies[slot].Enraged ||
        _marks.Any(m => m.Target == slot && m.At <= Time && m.Event.Kind == EventKind.Enrage);
}

// This is an estimate at current rates, not a second initiative clock. Ties remain grouped.
internal readonly record struct TurnOrder(int Actor, int Delay)
{
    public static TurnOrder[] Read(Battle state)
    {
        static int DelayOf(int readiness, float speed)
        {
            int rate = Math.Max(1, (int)MathF.Round(speed * 100));
            return Math.Max(0, (Initiative.Threshold - readiness + rate - 1) / rate);
        }

        var order = new List<TurnOrder>(state.Enemies.Count + 1);
        if (state.Life > 0) order.Add(new(TurnFilm.Hero, DelayOf(state.HeroReadiness, state.HeroInitiative)));
        for (int i = 0; i < state.Enemies.Count; i++)
            if (state.Enemies[i] is { Alive: true } enemy)
                order.Add(new(i, DelayOf(enemy.Readiness, enemy.Initiative)));
        return order.OrderBy(x => x.Delay).ToArray();
    }
}
