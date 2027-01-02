using BossOfTheDungeons.Desktop.Rendering.Ranged;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed record Fighter(int Slot, string Name, Spot Home, CharacterClassEnum Class, EnemyKind Kind,
    bool Hidden = false, bool Enraged = false, bool Fallen = false);

internal readonly record struct Mark(BattleEvent Event, int Target, float At, ActionClip Origin, int Hit = 0)
{
    public int? ForkSlot { get; init; }

    // Slow has no damage event. Animate the cast once even when the target
    // resists, without synthesising a strike, a recoil or a damage label.
    public bool Launches => Origin.Art != RangedArt.None &&
        (Event.Kind is EventKind.Strike or EventKind.EnemyStrike ||
            Event.Kind == EventKind.EnemyMove && Origin.Move == Move.Slow);

    public bool Hurts => Event.Kind is EventKind.Strike or EventKind.Ailment or EventKind.Harvest
        or EventKind.Reflection or EventKind.Execution or EventKind.Explosion or EventKind.EnemyStrike
        or EventKind.WoundDamage or EventKind.Wave or EventKind.Collapse or EventKind.Discharge;
}

// A formation is frozen until the whole action has played. Heroes keep their
// seats and defeated foes keep their slots, even in a finishing room snapshot.
internal class CombatFilm
{
    protected readonly record struct Beat(BattleEvent Event, int Hero);
    private readonly Fighter[] _heroes, _foes;
    private readonly List<ActionClip> _actions = [];
    private readonly List<Mark> _marks = [];
    public IReadOnlyList<ActionClip> Actions => _actions;
    public IReadOnlyList<Mark> Marks => _marks;
    public int First => -_heroes.Length;
    public int EnemyCount => _foes.Length;
    public Fighter Actor(int slot) => slot < 0 ? _heroes[~slot] : _foes[slot];
    public float Time { get; private set; }
    public float Duration { get; }
    public float Rate { get; }
    public bool Ended => Time >= Duration;
    private int _current;
    public ActionClip Current => _actions[_current];
    public void Advance(float dt)
    {
        Time = Math.Clamp(Time + dt * Rate, Time, Duration);
        while (_current + 1 < _actions.Count && Time >= _actions[_current + 1].Start) _current++;
    }

    protected CombatFilm(Fighter[] heroes, Fighter[] foes, Beat[] events, Command? command)
    {
        _heroes = heroes;
        _foes = foes;
        // A reaction starts another action. A public tail can start with an
        // enemy hit whose EnemyMove was already outside the 48-event window.
        int begin = 0;
        float start = 0;
        for (int i = 0; i <= events.Length; i++)
        {
            if (i < events.Length && events[i].Event.Kind is not
                (EventKind.Reaction or EventKind.EnemyMove or EventKind.Interrupted) &&
                !(events[i].Event.Kind == EventKind.EnemyStrike &&
                  (i == 0 || events[begin].Event.Kind != EventKind.EnemyMove))) continue;
            if (i > begin || command != null)
            {
                var group = events.AsSpan(begin, i - begin);
                var clip = Plan(group, command, start);
                _actions.Add(clip);
                start = Math.Max(clip.End, Schedule(clip, group) + .13f);
                command = null;
            }
            begin = i;
        }
        foreach (var hero in heroes)
        {
            if (!hero.Fallen || _actions.Count == 0) continue;
            var hit = _marks.FindLastIndex(m => m.Target == hero.Slot && m.Hurts);
            float at = hit < 0 ? _actions[^1].Hit : _marks[hit].At;
            _marks.Add(new(new(EventKind.Death), hero.Slot, at, hit < 0 ? _actions[^1] : _marks[hit].Origin));
        }
        _marks = [.. _marks.OrderBy(mark => mark.At)];
        Duration = Math.Max(start, _marks.Select(m => m.At + (m.Event.Kind == EventKind.Death ? .49f : .32f)).DefaultIfEmpty().Max());
        // Long network revisions have a bounded display time. Audio uses this
        // same clock; a new authoritative revision may always replace the film.
        Rate = heroes.Length == 1 ? 1 : Math.Max(1, Duration / 5);
    }

    private ActionClip Plan(ReadOnlySpan<Beat> group, Command? command, float start)
    {
        var first = group.IsEmpty ? default : group[0];
        var e = first.Event;
        int hero = group.IsEmpty ? -1 : first.Hero;
        if (command == null && e.Kind is EventKind.EnemyMove or EventKind.Interrupted or EventKind.EnemyStrike or EventKind.EnemyBlocked)
        {
            int foe = e.Subject;
            var move = e.Kind == EventKind.EnemyBlocked ? Move.Block : e.ExecutedMove ?? e.InterruptedMove;
            int victim = move switch
            {
                Move.Restore or Move.Aid or Move.Cleanse => (uint)e.Amount < EnemyCount ? e.Amount : foe,
                Move.Block or Move.Taunt => foe,
                _ when e.Kind == EventKind.Interrupted => foe,
                _ => hero
            };
            return ActionClip.Enemy(foe, victim, Actor(foe).Kind, move, start, Actor(foe).Home,
                Actor(victim).Home, e.Kind == EventKind.Interrupted);
        }

        int target = command?.Target ?? e.Subject;
        var skill = command?.Skill ?? e.Skill;
        var kind = command?.Kind ?? ActionKind.Guard;
        int nearest = EnemyCount, count = 0, hits = 0;
        int? primary = command?.Target;
        (int Hit, Spot To)? follow = null;
        Span<int> strikes = stackalloc int[EnemyCount];
        strikes.Clear();
        foreach (var beat in group)
        {
            var entry = beat.Event;
            if (entry.Kind == EventKind.Braced && (uint)entry.Subject < _heroes.Length && ~entry.Subject != beat.Hero)
                return ActionClip.Brace(beat.Hero, ~entry.Subject, start, Actor(beat.Hero).Home, Actor(~entry.Subject).Home);
            if (entry.Kind == EventKind.Strike)
            {
                if (strikes[entry.Subject]++ == 0)
                {
                    count++;
                    if (entry.PrimaryTarget is int chosen && chosen != entry.Subject && entry.HitIndex > 0)
                        follow = (entry.HitIndex, Actor(entry.Subject).Home);
                }
                primary ??= entry.PrimaryTarget;
                hits = Math.Max(hits, entry.PrimaryTarget.HasValue ? entry.HitIndex + 1 : strikes[entry.Subject]);
                nearest = Math.Min(nearest, entry.Subject);
                if (command == null && e.Kind != EventKind.Reaction)
                {
                    skill = entry.Skill;
                    hero = beat.Hero;
                }
                kind = ActionKind.Attack;
            }
            else if (command == null && (entry.Kind is EventKind.Revived or EventKind.Flask or EventKind.Guard or EventKind.Provoked ||
                entry.Skill is SkillId.Cover or SkillId.Bandage))
            {
                hero = entry.Owner is int owner && (uint)owner < _heroes.Length ? ~owner : beat.Hero;
                target = entry.Kind == EventKind.Provoked ? entry.Subject : beat.Hero;
                skill = entry.Skill;
                kind = entry.Kind switch
                {
                    EventKind.Revived => ActionKind.Revive,
                    EventKind.Flask => ActionKind.Flask,
                    EventKind.Guard => ActionKind.Guard,
                    _ => ActionKind.Attack
                };
            }
        }
        if (count > 0) target = primary is int slot && (uint)slot < EnemyCount && strikes[slot] > 0 ? slot : nearest;
        else if (kind is ActionKind.Guard or ActionKind.Flask || target < First || target >= EnemyCount) target = hero;
        return ActionClip.Player(hero, target, Actor(hero).Class, skill, kind, start,
            Actor(hero).Home, Actor(target).Home, hits, count > 1, count == 2 ? follow : null);
    }

    private float Schedule(ActionClip clip, ReadOnlySpan<Beat> group)
    {
        int first = _marks.Count;
        float at = clip.Hit, latest = at;
        Span<int> hits = stackalloc int[EnemyCount];
        hits.Clear();
        bool periodic = false;
        foreach (var beat in group)
        {
            var e = beat.Event;
            int target = e.Kind switch
            {
                EventKind.Braced => clip.Target,
                EventKind.EnemyMove or EventKind.Slowed when clip.Move == Move.Slow => clip.Target,
                EventKind.EnemyStrike or EventKind.PathEffect or EventKind.Antidote or EventKind.Wound or EventKind.WoundDamage or EventKind.Wave or
                    EventKind.Collapse or EventKind.Prayer or EventKind.Guard or EventKind.Flask or
                    EventKind.Barrier or EventKind.Leech or EventKind.Empowered or EventKind.Revived => beat.Hero,
                _ => (uint)e.Subject < EnemyCount ? e.Subject : clip.Target
            };
            int pass = 0;
            if (e.Kind == EventKind.Strike)
            {
                // A fan lands on several targets in one pass. A second cut can change target mid-combo.
                pass = e.PrimaryTarget.HasValue ? e.HitIndex : hits[target]++;
                at = clip.Contact(pass, Actor(target).Home);
            }
            else if (e.Kind == EventKind.Discharge) at += .24f;
            else if (!periodic && e.Kind is EventKind.Ailment or EventKind.WoundDamage or EventKind.Wave)
            {
                at = latest + .21f;
                periodic = true;
            }
            // Death resolution is queued after all targets. An early kill in
            // the last slot must never erase another target's second hit.
            else if (e.Kind == EventKind.Death) at = latest;
            else if (e.Kind is EventKind.Explosion or EventKind.Reflection or EventKind.Execution) at += .055f;
            else if (e.Kind is EventKind.Enrage or EventKind.ThirdPhase) at += .1f;
            _marks.Add(new(e, target, at, clip, pass));
            latest = Math.Max(latest, at);
        }
        if (clip.Art == RangedArt.Fireball && clip.MultipleTargets) ForkFireballs(first);
        return latest;
    }

    private void ForkFireballs(int first)
    {
        // A victim killed on the first pass has no projectile on the echo.
        for (int i = first; i < _marks.Count; i++)
        {
            var shot = _marks[i];
            if (!shot.Launches) continue;
            int nearest = shot.Target;
            bool split = false;
            for (int j = first; j < _marks.Count; j++)
            {
                var other = _marks[j];
                if (!other.Launches || other.Hit != shot.Hit || other.Target == shot.Target) continue;
                nearest = Math.Min(nearest, other.Target);
                split = true;
            }
            if (split) _marks[i] = shot with { ForkSlot = nearest };
        }
    }

    public Pose Sample(int slot)
    {
        var clip = Current;
        bool acting = clip.Actor == slot || clip.Gesture == Gesture.Brace && clip.Target == slot;
        var pose = acting ? clip.Sample(Time) : default;
        foreach (var mark in _marks)
        {
            if (mark.At > Time) break;
            if (mark.Target != slot) continue;
            float age = Time - mark.At;
            if (mark.Event.Kind == EventKind.Death)
            {
                var fall = Pose.Fall(age / .46f);
                return fall with { Paw = pose.Paw };
            }
            if (mark.Hurts && age < .24f)
            {
                var hurt = Pose.Hurt(age / .24f);
                // A reflection can hit during the follow-through. Preserve
                // the articulated limb while the torso takes the recoil.
                pose = pose.Paw.Weight > 0 ? pose with { Recoil = hurt.Recoil } : hurt;
            }
        }
        return pose;
    }

    public bool Enraged(int slot) => Actor(slot).Enraged ||
        _marks.Any(m => m.Target == slot && m.At <= Time && m.Event.Kind == EventKind.Enrage);

    public bool HasFootsteps(ActionClip clip, bool retreat)
    {
        if (clip.Steps == 0 || clip.Actor >= 0 &&
            Skeleton.For(Actor(clip.Actor).Kind).Form is RigType.Spirit or RigType.Serpent) return false;
        return !retreat || !_marks.Any(m => m.Event.Kind == EventKind.Death &&
            m.Target == clip.Actor && m.Origin == clip);
    }

    public bool InFocus(int slot)
    {
        if (Current.Actor == slot || Current.Target == slot) return true;
        foreach (var m in _marks)
            if (m.Origin == Current && m.Hurts && m.Target == slot) return true;
        return false;
    }

    public bool Visible(int slot)
    {
        if (Actor(slot).Hidden) return false;
        foreach (var m in _marks)
            if (m.Target == slot && m.Event.Kind == EventKind.Revived) return m.At <= Time;
        return true;
    }

    public Spot Position(int slot)
    {
        // A lethal reflection leaves the attacker where it fell, including
        // during the next action while its ashes are still visible.
        foreach (var m in _marks)
        {
            if (m.At > Time) break;
            if (m.Target == slot && m.Event.Kind == EventKind.Death && m.Origin.Actor == slot)
                return m.Origin.Position(m.At);
        }
        var clip = Current;
        if (slot == clip.Actor) return clip.Position(Time);
        var spot = Actor(slot).Home;
        if (!clip.Melee || InFocus(slot)) return spot;
        // Make space beside the destination without lifting feet off a narrow bridge.
        float depth = clip.Focus(Time);
        int gap = spot.X - clip.Position(clip.Arrival).X;
        float aside = Math.Max(0, spot.Size * .80f - Math.Abs(gap));
        int offset = (int)(depth * Math.Min(aside, spot.Size * .31f)) * Math.Sign(gap);
        return new(spot.X + offset, spot.Floor - (int)(6 * depth), (int)(spot.Size * (1 - .08f * depth)));
    }
}
