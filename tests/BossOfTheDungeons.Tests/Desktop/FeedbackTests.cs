using BossOfTheDungeons.Application.Preferences;
using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Infrastructure.Persistence;
using BossOfTheDungeons.Tests.Simulation;
using NoAudioHardwareException = Microsoft.Xna.Framework.Audio.NoAudioHardwareException;

namespace BossOfTheDungeons.Tests.Desktop;

public class FeedbackTests
{
    [Theory]
    [InlineData(false, 0f)]
    [InlineData(false, 10f)]
    [InlineData(true, 0f)]
    public void TheKilnOnlyAnnouncesEachPhaseOnceEvenWhenSkipped(bool still, float elapsed)
    {
        var run = EchoCheckpoint.Before(13);
        var review = new BattleReview(run, run.Encounters[^1]);
        var turn = review.Turns.First(t => t.Result.Events.Any(e => e.Kind == EventKind.Enrage));
        var state = (run.Hero.Health, run.Depth, turn.Result.Next.Life);
        var history = run.History.ToArray();
        var order = TurnOrder.Read(turn.Result.Next);
        var effects = new List<Cue>();
        var track = new FeedbackTrack(effects.Add);
        var film = new TurnFilm(turn, run.Hero.Class);
        track.Play(film, still);
        for (int i = 0; i < 3; i++)
        {
            track.Advance(elapsed);
            _ = track.Caption;
            _ = film.Sample(0);
        }
        track.Skip();
        track.Skip();
        var phases = turn.Result.Events.Count(e => e.Kind is EventKind.Enrage or EventKind.ThirdPhase);
        Assert.Equal(phases, effects.Count(e => e == Cue.Phase));
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, run.Seed);
        game.Review();
        game.Confirm();
        Assert.Contains(game.Choices, choice => choice.Detail.Contains("Горн") && choice.Detail.Contains("фаза II"));
        Assert.Equal(state, (run.Hero.Health, run.Depth, turn.Result.Next.Life));
        Assert.Equal(history, run.History);
        Assert.Equal(order, TurnOrder.Read(turn.Result.Next));
        // Only a deliberate replay starts a new track.
        track.Play(new TurnFilm(turn, run.Hero.Class), false);
        track.Advance(10);
        Assert.Equal(2 * phases, effects.Count(e => e == Cue.Phase));
    }

    [Fact]
    public void APreviewStaysQuietAndOnlyTheConfirmedFilmDrivesItsContactSounds()
    {
        using var session = CampaignSession.Open();
        var game = Launch.Parse(["--demo"])!.Begin(session);
        var heard = new List<Cue>();
        var track = new FeedbackTrack(heard.Add);
        Assert.NotNull(game.Preview);
        game.Select(0);
        game.Select(1);
        track.Advance(10);
        Assert.Empty(heard);
        game.Confirm();
        var run = game.Run!;
        var film = new TurnFilm(run.LastAction!, run.Hero.Class);
        track.Play(film, false);
        float contact = film.Marks.First(m => m.Event.Kind == EventKind.Strike).At;
        track.Advance(contact - .01f);
        Assert.Empty(heard);
        track.Advance(.02f);
        Assert.Equal(1, heard.Count(c => c == Cue.Hit));
        Assert.Contains(Cue.Burn, heard);
        Assert.Contains("поджог", track.Caption!.Value.Text);
        var count = heard.Count;
        track.Advance(0);
        Assert.Equal(count, heard.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RepaintReconnectOrHandoffCannotAnnounceAnotherPlayersPhaseAgain(bool still)
    {
        var hero = new RoomHero(0, "Ива", CharacterClassEnum.Shadow, 80, 80, 2, 0, 10, 0, false, true, []);
        var foe = new RoomEnemy(0, "Горн без сна", EnemyKind.Kiln, 320, 640, 1, 8, 0, false, []);
        var strike = new RoomEvent(4, 1, EventKind.EnemyStrike, 0, 80, null, SkillId.Basic, false, 1);
        var battle = new RoomBattle(12, 4, 4, 0, [hero, hero with { Seat = 1, Name = "Лист" }],
            [foe], [], false, false, null);
        var start = new RoomView(Guid.NewGuid(), 1, 65, 75, 0, [], [], Battle: battle);
        var next = start with
        {
            Revision = 66,
            Sequence = 76,
            Battle = battle with
            {
                Heroes = [hero, battle.Heroes[1] with { Life = 0 }],
                Enemies = [foe with { Phase = 2 }],
                Events = [strike, strike with { Kind = EventKind.Enrage }]
            }
        };
        var heard = new List<Cue>();
        var track = new FeedbackTrack(heard.Add);
        var motion = new PartyMotion();
        void Receive(RoomView? view)
        {
            motion.Update(view, .01f, still, track);
            track.Advance(.01f);
        }
        Receive(start);
        Receive(next);
        Receive(next);
        Receive(next with { Sequence = 77 });
        track.Skip();
        motion.Skip();
        Assert.Contains("Лист", track.Caption!.Value.Text);
        Receive(start);
        Receive(next);
        track.Advance(10);
        Receive(null);
        Receive(next);
        Receive(next with { Generation = 2 });
        Receive(next with { Generation = 2, Revision = 71 });
        track.Advance(10);
        Assert.Single(heard, c => c == Cue.Phase);
        Assert.Single(heard, c => c == Cue.Bell);
        Assert.Null(track.Caption);
    }

    [Fact]
    public void AnOpeningBellIsTiedToTheFallenHeroAndNeverLeaksIntoTheNextAction()
    {
        var hero = new RoomHero(0, "Ива", CharacterClassEnum.Shadow, 0, 80, 2, 0, 10, 0, false, true, []);
        var foe = new RoomEnemy(0, "Страж", EnemyKind.Guard, 80, 80, 1, 8, 0, false, []);
        var blow = new RoomEvent(4, 0, EventKind.EnemyStrike, 0, 80, null, SkillId.Basic, false, 1);
        var battle = new RoomBattle(1, 1, 1, 1, [hero, hero with { Seat = 1, Name = "Лист", Life = 76 }],
            [foe], [blow, blow with { Seat = 1, Amount = 4 }], false, false, null);
        var sounds = new List<Cue>();
        var track = new FeedbackTrack(sounds.Add);
        var film = new PartyFilm(null, battle);
        track.Play(film, false, opening: true);
        track.Advance(film.Marks[0].At / film.Rate + .01f);
        Assert.Equal([Cue.Gate, Cue.Hit, Cue.Bell], sounds.Where(cue => cue != Cue.Step));
        Assert.Contains("Ива", track.Caption!.Value.Text);
        track.Advance((film.Marks[^1].At - film.Marks[0].At) / film.Rate);
        Assert.Equal(Cue.Hit, sounds[^1]);
        var next = battle with { Events = [blow with { Seat = 1, Kind = EventKind.Guard }] };
        track.Play(new PartyFilm(battle, next), true);
        Assert.Contains("Лист", track.Caption!.Value.Text);
        Assert.Single(sounds, c => c == Cue.Bell);
    }

    [Fact]
    public void MuteAvoidsOpeningTheDeviceAndFailedInitialisationLeavesCaptionsWorking()
    {
        int attempts = 0;
        using var mixer = new AudioMixer(_ =>
        {
            attempts++;
            throw new NoAudioHardwareException("No device");
        });
        var scene = new Soundscape(Region.Gates, true, false);
        Assert.True(Launch.Parse(["--mute", "--still", "--demo"])!.Mute);
        mixer.Update(scene, new(Muted: true), .1f);
        mixer.Play(Cue.Step);
        Assert.Equal(0, attempts);
        mixer.Update(scene, new(Music: 0, Ambience: 0), .1f);
        mixer.Play(Cue.Gate);
        Assert.False(mixer.Available);
        var run = EchoCheckpoint.Before(13);
        var turn = new BattleReview(run, 12).Turns.First(t => t.Result.Events.Any(e => e.Kind == EventKind.Enrage));
        var feedback = new FeedbackTrack(mixer.Play);
        feedback.Play(new TurnFilm(turn, run.Hero.Class), true);
        Assert.Contains("фаза II", feedback.Caption!.Value.Text);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public void ProfilesSurviveAColdStartAndNeverWriteIntoTheRun()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(root.FullName, "feedback.sqlite");
            var store = new FeedbackStore(path);
            Assert.Equal(new FeedbackOptions(), store.Load());
            Assert.False(File.Exists(path));
            var changed = new FeedbackOptions(0, 100, 25, true, false, true, false);
            Assert.True(store.TrySave(changed));
            Assert.Equal(changed, new FeedbackStore(path).Load());
            Assert.False(store.TrySave(changed with { Effects = -1 }));
            Assert.Equal(changed, store.Load());
            Assert.True(store.TrySave(changed with { Music = 75 }));
            Assert.Equal(75, store.Load().Music);
            Assert.Single(root.GetFiles());
            File.WriteAllText(path, "broken");
            Assert.Equal(new FeedbackOptions(), store.Load());
            Assert.False(store.TrySave(changed));
            Assert.Equal("broken", File.ReadAllText(path));
        }
        finally { root.Delete(true); }
    }
}
