using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;

namespace BossOfTheDungeons.Desktop.Audio;

// Advance owns the cursor. Rendering a caption or hovering over a preview can
// never produce sound. Skipping drains only outstanding high-priority markers.
internal sealed class FeedbackTrack(Action<Cue> emit)
{
    private List<CombatCue> _marks = [];
    private int _next;
    private float _time, _remaining, _impact;
    public CombatCue? Caption { get; private set; }
    public int Shake => _impact <= 0 ? 0 : (int)(5 * _impact * MathF.Sin(17 * _impact));

    public void Play(CombatFilm film, bool still, bool opening = false)
    {
        Begin();
        if (opening) emit(Cue.Gate);
        foreach (var mark in film.Marks)
        {
            var e = mark.Event;
            string? name = (uint)e.Subject < film.EnemyCount ? film.Actor(e.Subject).Name : null;
            var hero = film.Actor(mark.Target < 0 ? mark.Target : -1).Name;
            if (e.Kind == EventKind.Braced) hero = $"{film.Actor(mark.Origin.Actor).Name} и {hero}";
            var cue = e.Kind switch
            {
                EventKind.Death when mark.Target < 0 => CombatCue.Fallen(hero),
                EventKind.PathEffect => CombatCue.PathEffect(e, hero,
                    e.ProtectedSeat is int ally && (uint)ally < -film.First ? film.Actor(~ally).Name : null),
                _ => CombatCue.Describe(e.Kind, e.Status, name, hero, e.Amount, e.Critical)
            };
            if (cue is { } hit)
                _marks.Add(hit with
                {
                    At = mark.At / film.Rate,
                    Heavy = hit.Heavy ||
                    e.Kind == EventKind.EnemyStrike && mark.Origin.Move is { } move && Intent.IsHeavy(move)
                });
        }
        if (!still)
        {
            foreach (var clip in film.Actions)
            {
                if (!film.HasFootsteps(clip, false)) continue;
                bool retreat = film.HasFootsteps(clip, true);
                for (int step = 1; step <= clip.Steps; step++)
                {
                    _marks.Add(new(Cue.Step, "", clip.Plant(step, false) / film.Rate));
                    if (retreat) _marks.Add(new(Cue.Step, "", clip.Plant(step, true) / film.Rate));
                }
            }
            // Preserve event order when several impacts share one timestamp.
            _marks = [.. _marks.OrderBy(cue => cue.At)];
        }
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
            if (!cue.CaptionOnly)
            {
                if ((heard & bit) == 0 || cue.Priority >= 3) emit(cue.Sound);
                heard |= bit;
            }
            if (cue.Sound == Cue.Step) continue;
            if (cue.Heavy && !immediate) _impact = 1;
            if (Caption is { } current && current.Priority > cue.Priority && _remaining > .45f) continue;
            Caption = cue;
            _remaining = cue.Priority >= 3 ? 2.4f : 1.15f;
        }
    }
}
