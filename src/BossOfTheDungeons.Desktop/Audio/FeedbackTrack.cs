using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;

namespace BossOfTheDungeons.Desktop.Audio;

// Advance owns the cursor. Rendering a caption or hovering over a preview can
// never produce sound. Skipping drains only outstanding high-priority markers.
internal sealed class FeedbackTrack(Action<Cue> emit)
{
    private readonly List<CombatCue> _marks = [];
    private int _next;
    private float _time, _remaining, _impact;
    public CombatCue? Caption { get; private set; }
    public int Shake => _impact <= 0 ? 0 : (int)(5 * _impact * MathF.Sin(17 * _impact));

    public void Play(TurnFilm film, bool still)
    {
        Begin();
        foreach (var mark in film.Marks)
        {
            var e = mark.Event;
            string? name = (uint)e.Subject < film.Before.Enemies.Count ? film.Before.Enemies[e.Subject].Name : null;
            var cue = e.Kind == EventKind.Death && mark.Target == TurnFilm.Hero
                ? CombatCue.Fallen("Герой")
                : CombatCue.Describe(e.Kind, e.Status, name, "Герой", e.Amount, e.Critical);
            if (cue is { } hit)
                _marks.Add(hit with
                {
                    At = mark.At,
                    Heavy = hit.Heavy ||
                    e.Kind == EventKind.EnemyStrike && mark.Origin.Move is { } move && Intent.IsHeavy(move)
                });
        }
        Dispatch(still);
    }

    // Public events include non-animated status changes. Place each one on
    // the preceding visible beat; the same hit timing is used by PartyMotion.
    public void Play(RoomBattle? before, RoomBattle battle, RoomEvent[] beats, float interval, bool still)
    {
        Begin();
        if (before == null) emit(Cue.Gate);
        // A hero may fall during the opening or immediately after a rescue.
        // Tie each bell to that hero's last hit, even in a multi-target attack.
        Span<int> fatal = stackalloc int[battle.Heroes.Length];
        fatal.Fill(-1);
        foreach (var hero in battle.Heroes)
        {
            if (hero.Life > 0) continue;
            fatal[hero.Seat] = Array.FindLastIndex(battle.Events, e => e.Seat == hero.Seat &&
                e.Kind is EventKind.EnemyStrike or EventKind.WoundDamage or EventKind.Collapse or EventKind.Wave);
        }
        int i = 0;
        float contact = 0;
        for (int j = 0; j < battle.Events.Length; j++)
        {
            var e = battle.Events[j];
            if (i < beats.Length && ReferenceEquals(beats[i], e))
            {
                contact = (i++ + (e.Kind is EventKind.Strike or EventKind.EnemyStrike ? .55f : 0)) * interval;
            }
            if ((uint)e.Seat >= battle.Heroes.Length) continue;
            var name = (uint)e.Subject < battle.Enemies.Length ? battle.Enemies[e.Subject].Name : null;
            var cue = CombatCue.Describe(e.Kind, e.Status, name, battle.Heroes[e.Seat].Name, e.Amount, e.Critical);
            if (cue is { } hit && (name != null || e.Kind != EventKind.Afflicted))
                _marks.Add(hit with
                {
                    At = contact,
                    Heavy = hit.Heavy ||
                    e.ExecutedMove is { } move && Intent.IsHeavy(move)
                });
            if (fatal[e.Seat] == j)
                _marks.Add(CombatCue.Fallen(battle.Heroes[e.Seat].Name) with { At = contact });
        }
        // The public event tail may have truncated an earlier lethal hit.
        foreach (var hero in battle.Heroes)
            if (hero.Life == 0 && fatal[hero.Seat] < 0 && before != null &&
                (uint)hero.Seat < before.Heroes.Length && before.Heroes[hero.Seat].Life > 0)
                _marks.Add(CombatCue.Fallen(hero.Name) with { At = contact });
        Dispatch(still);
    }

    private void Begin()
    {
        Skip();
        Reset();
    }

    public void Advance(float delta)
    {
        _time += delta;
        _impact = Math.Max(0, _impact - delta * 5);
        _remaining -= delta;
        if (_remaining <= 0) Caption = null;
        Dispatch(false);
    }

    public void Skip()
    {
        Dispatch(true, skipping: true);
        _impact = 0;
    }

    public void Reset()
    {
        _marks.Clear();
        _next = 0;
        Caption = null;
        _remaining = _impact = _time = 0;
    }

    private void Dispatch(bool immediate, bool skipping = false)
    {
        // Several enemies struck on the same frame share an impact sound.
        int heard = 0;
        while (_next < _marks.Count && (immediate || _marks[_next].At <= _time))
        {
            var cue = _marks[_next++];
            if (skipping && cue.Priority < 3) continue;
            int bit = 1 << (int)cue.Sound;
            if ((heard & bit) == 0 || cue.Priority >= 3) emit(cue.Sound);
            heard |= bit;
            if (cue.Heavy && !immediate) _impact = 1;
            if (Caption is { } current && current.Priority > cue.Priority && _remaining > .45f) continue;
            Caption = cue;
            _remaining = cue.Priority >= 3 ? 2.4f : 1.15f;
        }
    }
}
