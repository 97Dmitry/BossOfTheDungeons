using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Desktop.Audio;

namespace BossOfTheDungeons.Desktop.Rendering;

// Each server revision carries only the last committed action, including its
// reactions and enemy moves. Repainting a menu must not restart that action.
internal sealed class PartyMotion
{
    private RoomView? _previous;
    internal BossEntrance? Entrance { get; private set; }
    internal PartyFilm? Film { get; private set; }
    internal RoomBattle? Ending => Film == null ? null : _previous?.FinalBattle;
    public void Skip()
    {
        Entrance = null;
        Film = null;
    }
    public static int Left(int seat, int heroes) => 24 + (2 * seat + 1) * 334 / heroes;
    public static int Right(int slot, int foes) => 748 + (2 * slot + 1) * 334 / foes;

    public void Update(RoomView? view, float delta, bool still, FeedbackTrack? feedback = null)
    {
        if (Entrance != null)
        {
            if (Entrance.Advance(delta)) Entrance = null;
        }
        else Film?.Advance(delta);
        if (Film?.Ended == true) Skip();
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
            if (_previous.Revision + 1 != view.Revision ||
                view.FinalBattle != null && (_previous.Battle == null || _previous.Battle.Depth != now.Depth))
            {
                feedback?.Reset();
                Skip();
                _previous = view;
                return;
            }
            var film = new PartyFilm(_previous.Battle, now);
            Entrance = !still && _previous.Battle == null && view.Battle != null
                ? BossEntrance.From(now, film, view.HallTitle) : null;
            feedback?.Play(film, still, opening: _previous.Battle == null);
            Film = still || film.Ended ? null : film;
        }
        _previous = view;
    }

    public void Draw(BattlePainter actors, RoomBattle battle, float time, bool still)
    {
        if (Film != null)
        {
            actors.DrawActors(Film, time);
            return;
        }
        foreach (var h in battle.Heroes)
        {
            if (h.Life == 0) continue;
            var spot = PartyFilm.HeroSpot(h.Seat, battle.Heroes.Length);
            actors.Hero(h.Class, spot.X, spot.Floor, spot.Size, time, still);
        }
        foreach (var e in battle.Enemies)
        {
            if (e.Health <= 0) continue;
            var spot = PartyFilm.EnemySpot(e.Index, battle.Enemies.Length);
            actors.Enemy(e.Kind, e.Phase > 1, spot.X, spot.Floor, spot.Size, time, still);
        }
    }
}
