using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Desktop.Rendering.Canvas;

namespace BossOfTheDungeons.Desktop.Rendering;

internal sealed partial class BattlePainter
{
    public const int Height = 614;
    internal BossEntrance? Entrance { get; private set; }
    private TurnFilm? _film;
    public Dungeon? Room => _film?.Before.Room;
    public bool Playing => _film != null || Entrance != null;

    // A replay and a live move use the exact same start and end snapshots.
    public void Play(PlayedTurn turn, CharacterClassEnum hero, FeedbackTrack? feedback = null, bool still = false) =>
        Start(new TurnFilm(turn, hero), feedback, still);

    public void PlayOpening(Battle battle, CharacterClassEnum hero, FeedbackTrack? feedback = null, bool still = false)
    {
        Start(TurnFilm.Opening(battle, hero), feedback, still);
        if (!still) Entrance = BossEntrance.From(battle, hero);
    }

    private void Start(TurnFilm? film, FeedbackTrack? feedback, bool still)
    {
        Entrance = null;
        _film = still ? null : film;
        if (film != null) feedback?.Play(film, still);
    }

    public void Skip()
    {
        Entrance = null;
        _film = null;
    }

    public void Advance(float deltaSeconds)
    {
        if (Entrance != null)
        {
            if (Entrance.Advance(deltaSeconds)) Entrance = null;
            return;
        }
        if (_film == null) return;
        _film.Advance(deltaSeconds);
        if (_film.Ended) Skip();
    }

    internal static Spot HeroSpot => new(HeroX, Floor, 304);
    internal static Spot EnemySpot(Enemy enemy, int slot, int count) =>
        new(Stage.EnemyX(slot, count), Floor, Size(enemy, count));

    internal void DrawActors(CombatFilm film, float seconds)
    {
        actors.Lights.Draw(batch, art, film, seconds, c.ReduceFlashes);
        var clip = film.Current;
        float focus = clip.Focus(film.Time);
        void DrawActor(int slot)
        {
            var actor = film.Actor(slot);
            if (!film.Visible(slot)) return;
            var spot = film.Position(slot);
            var pose = film.Sample(slot);
            if (!film.InFocus(slot)) pose = pose with { Aside = focus };
            int frame = Frames.Sample(film, slot);
            if (slot < 0) Hero(actor.Class, spot.X, spot.Floor, spot.Size, seconds, false, pose, frame);
            else Enemy(actor.Kind, film.Enraged(slot), spot.X, spot.Floor, spot.Size, seconds, false, pose, frame);
        }

        // Hold the original target slot while the attacker passes the front rank.
        for (int i = film.First; i < film.EnemyCount; i++)
            if (!film.InFocus(i)) DrawActor(i);
        for (int i = film.First; i < film.EnemyCount; i++)
        {
            if (i == clip.Actor || !film.InFocus(i)) continue;
            var spot = film.Position(i);
            if (film.Visible(i) && film.Sample(i).Death == 0)
                Impact.Focus(c, spot, focus);
            DrawActor(i);
        }
        Impact.Footsteps(c, film, clip);
        DrawActor(clip.Actor);
        actors.Lights.Clear();
        Impact.Draw(c, film, art, seconds);
    }

    public void DrawMotion(float seconds, string? hall = null, bool practising = false)
    {
        if (Entrance != null)
        {
            DrawEntrance(Entrance, seconds, hall);
            return;
        }
        if (_film is not { } film) return;
        var before = film.Before;
        var room = before.Room;
        var action = film.Current;
        DrawActors(film, seconds);

        string actorName = action.Actor < 0 ? Archetypes.For(film.Class).Name : before.Enemies[action.Actor].Name;
        string title = action.Gesture switch
        {
            Gesture.Stagger => "Срыв",
            _ when action.Move is { } move => Intent.NameOf(move),
            Gesture.Guard => "Защита",
            Gesture.Drink => "Фляга",
            _ => Skill.Get(action.Skill).Name
        };
        c.Fill(0, 0, Stage.Width, 66, Ink * .95f);
        c.Fill(0, 65, Stage.Width, 1, Gold);
        c.Label(practising ? Journey.EncounterName(room) : hall ?? room.Location, 42, 12, 38, Paper, 496, title: true);
        c.Label(practising ? "Проба хода" : hall == null ? Position(room) : "Мастерская", 784, 20, 26, Gold, 301, true);
        c.Label($"Такт {before.Round} / {Battle.RoundLimit}", 1192, 20, 26, Gold, 183);
        c.Fill(0, 610, Stage.Width, 200, Ink);
        c.Fill(0, 610, Stage.Width, 2, Brass);
        var targets = action.Actor < 0
            ? BattleOrders.Targets(film.Marks.Where(m => m.Origin == action).Select(m => m.Event),
                index => film.Actor(index).Name)
            : "";
        string label = targets.Length > 0 ? $"{actorName}    →    {targets}" : action.Actor == action.Target ? actorName :
            $"{actorName}    →    {film.Actor(action.Target).Name}";
        c.Label(label, 55, 632, 28, Teal, 1320);
        c.Label(title, 55, 666, 44, Gold, 760, title: true);
        c.Label("Нажмите, чтобы пропустить", 1145, 676, 26, Muted, 488, true);
        int progress = (int)(1330 * film.Time / film.Duration);
        c.Fill(55, 754, 1330, 4, Brass);
        c.Fill(55, 754, progress, 4, Gold);
        c.Gem(55 + progress, 756, 9, Paper);
    }
}
