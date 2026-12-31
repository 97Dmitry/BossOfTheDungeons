using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

// Each server revision carries only the last committed action, including its
// reactions and enemy moves. Repainting a menu must not restart that action.
internal sealed class PartyMotion
{
    private float Interval => Math.Min(.46f, 4f / Math.Max(1, _beats.Length));
    private const int Floor = 431;
    private RoomView? _previous;
    private RoomEvent[] _beats = [];
    private float _elapsed;
    private int Step => (int)(_elapsed / Interval);
    internal RoomEvent? Current => Step < _beats.Length ? _beats[Step] : null;
    internal RoomBattle? Ending => Current == null ? null : _previous?.FinalBattle;
    public void Skip() => _beats = [];
    public static int Left(int seat, int heroes) => 24 + (2 * seat + 1) * 334 / heroes;
    public static int Right(int slot, int foes) => 748 + (2 * slot + 1) * 334 / foes;

    public void Update(RoomView? view, float delta, bool still, FeedbackTrack? feedback = null)
    {
        _elapsed += delta;
        var old = _previous?.Battle ?? _previous?.FinalBattle;
        var now = view?.Battle ?? view?.FinalBattle;
        if (still) Skip();
        if (view != null && _previous != null && _previous.Attempt == view.Attempt &&
            _previous.Generation == view.Generation && view.Revision < _previous.Revision)
        {
            // A delayed snapshot must not re-arm an already consumed revision.
            Skip();
            feedback?.Reset();
            return;
        }
        if (view == null || now == null || _previous == null ||
            _previous.Attempt != view.Attempt || _previous.Generation != view.Generation ||
            _previous.Revision == view.Revision && (old?.Heroes.Length != now.Heroes.Length ||
                old.Enemies.Length != now.Enemies.Length || old.Depth != now.Depth))
        {
            if (_previous != null && (view == null || _previous.Attempt != view.Attempt ||
                _previous.Generation != view.Generation))
                feedback?.Reset();
            Skip();
        }
        else if (_previous.Revision < view.Revision)
        {
            // Show a finishing blow only to a player who was watching this fight.
            if (view.FinalBattle != null && (_previous.Battle == null || _previous.Battle.Depth != now.Depth ||
                _previous.Revision + 1 != view.Revision))
            {
                Skip();
                _previous = view;
                return;
            }
            bool Visible(RoomEvent e) => (uint)e.Seat < now.Heroes.Length && e.Kind switch
            {
                EventKind.Guard or EventKind.Flask or EventKind.Revived or EventKind.WoundDamage or EventKind.Wave => true,
                EventKind.Leech or EventKind.Barrier => e.Skill is SkillId.Bandage or SkillId.Cover,
                EventKind.Strike or EventKind.EnemyStrike or EventKind.EnemyBlocked or EventKind.Ailment
                    or EventKind.Reflection or EventKind.Execution or EventKind.Explosion or EventKind.Death
                    or EventKind.Harvest or EventKind.Interrupted => (uint)e.Subject < now.Enemies.Length,
                _ => false
            };
            _beats = [.. now.Events.Where(Visible)];
            _elapsed = 0;
            if (_previous.Revision + 1 == view.Revision)
                feedback?.Play(_previous.Battle, now, _beats, Interval, still);
            else feedback?.Reset();
            if (still) Skip();
        }
        _previous = view;
    }

    internal bool PendingDeath(int slot)
    {
        for (int i = Step; i < _beats.Length; i++)
            if (_beats[i].Kind == EventKind.Death && _beats[i].Subject == slot) return true;
        return false;
    }

    private static bool HurtsHero(RoomEvent e) =>
        e.Kind is EventKind.EnemyStrike or EventKind.WoundDamage or EventKind.Wave;

    private int LastBlow(int seat)
    {
        for (int i = _beats.Length - 1; i >= Step; i--)
            if (_beats[i].Seat == seat && HurtsHero(_beats[i])) return i;
        return -1;
    }

    public void Draw(BattlePainter actors, Canvas c, RoomBattle battle, float time, bool still)
    {
        var heroes = battle.Heroes;
        var foes = battle.Enemies;
        int heroSize = Math.Min(232, 661 / heroes.Length);
        int enemySize = Math.Min(241, 663 / foes.Length);
        var beat = Current;
        float t = _elapsed / Interval - Step;
        int seat = beat?.Seat ?? -1, slot = beat?.Subject ?? -1;
        int heroX = Left(seat, heroes.Length), enemyX = Right(slot, foes.Length);
        bool defending = beat?.Kind == EventKind.EnemyStrike;
        bool attack = defending || beat?.Kind == EventKind.Strike;
        bool incoming = beat != null && HurtsHero(beat);
        float contact = Math.Clamp((t - (attack ? .55f : 0)) / (attack ? .45f : 1), 0, 1);
        var gesture = beat?.Kind switch
        {
            EventKind.Strike => TurnFilm.Technique(heroes[seat].Class, beat.Skill),
            EventKind.EnemyStrike => TurnFilm.EnemyGesture(beat.ExecutedMove, foes[slot].Kind),
            EventKind.Guard or EventKind.EnemyBlocked or EventKind.Barrier => Gesture.Guard,
            EventKind.Flask or EventKind.Revived or EventKind.Leech => Gesture.Mend,
            _ => Gesture.Stagger
        };
        var clip = new ActionClip(defending ? slot : TurnFilm.Hero, defending ? TurnFilm.Hero : slot,
            gesture, beat?.Skill ?? SkillId.Basic, beat?.ExecutedMove, 0, 1);
        Pose active = clip.Sample(t);
        int travel = (int)(active.Dash * Math.Max(0, enemyX - heroX - .4f * (heroSize + enemySize)));

        void Hero(RoomHero h)
        {
            int fatal = h.Life == 0 ? LastBlow(h.Seat) : -1;
            if (h.Life == 0 && fatal < 0) return;
            bool selected = seat == h.Seat && beat?.Kind is not (EventKind.Death or EventKind.EnemyBlocked or EventKind.Interrupted);
            Pose pose = default;
            if (selected && incoming) pose = fatal == Step ? Pose.Fall(contact) : Pose.Hurt(contact);
            else if (selected && gesture != Gesture.Stagger) pose = active;
            int x = Left(h.Seat, heroes.Length) + (selected && !defending ? travel : 0);
            actors.Hero(h.Class, x, Floor, heroSize, time, still, pose);
        }

        void Enemy(RoomEnemy e)
        {
            if (e.Health <= 0 && !PendingDeath(e.Index)) return;
            Pose pose = slot != e.Index ? default : beat?.Kind switch
            {
                EventKind.EnemyStrike or EventKind.EnemyBlocked or EventKind.Interrupted => active,
                EventKind.Death => Pose.Fall(t),
                _ => Pose.Hurt(contact)
            };
            int x = Right(e.Index, foes.Length) - (slot == e.Index && defending ? travel : 0);
            actors.Enemy(e.Kind, e.Phase > 1, x, Floor, enemySize, time, still, pose);
        }

        foreach (var h in heroes)
            if (beat?.Kind != EventKind.Strike || h.Seat != seat) Hero(h);
        foreach (var e in foes)
            if (!defending || e.Index != slot) Enemy(e);
        if (beat == null) return;
        if (defending) Enemy(foes[slot]);
        else if (attack) Hero(heroes[seat]);

        var player = new Vector2(heroX, Floor - heroSize * .45f);
        var monster = new Vector2(enemyX, Floor - enemySize * .45f);
        Vector2 target = incoming ? player : monster;
        if (gesture == Gesture.Guard)
            Impact.Shield(c, beat.Kind == EventKind.EnemyBlocked ? monster : player, beat.Kind != EventKind.EnemyBlocked, t);
        else if (gesture == Gesture.Mend) Impact.Renew(c, player, t);
        else if (beat.Kind == EventKind.Death) Impact.Ash(c, target, t);
        else if (beat.Kind != EventKind.Interrupted)
        {
            Color tint = attack ? Impact.Tint(clip, heroes[seat].Class) : Coral;
            if (attack && t is >= .18f and <= .55f)
                Impact.Contact(c, gesture, defending ? monster : player, target, tint, (t - .18f) / .37f);
            if (contact <= 0) return;
            Impact.Burst(c, target, tint, contact, beat.Critical);
            c.Label($"−{beat.Amount}{(beat.Critical ? "!" : "")}", (int)target.X, 272 - (int)(contact * 70),
                39, beat.Critical ? Gold : Paper, 148, true, true);
        }
    }
}
