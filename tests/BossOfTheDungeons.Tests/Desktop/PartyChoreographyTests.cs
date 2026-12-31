using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Rendering;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class PartyChoreographyTests
{
    private static RoomBattle Formation()
    {
        var hero = new RoomHero(0, "Ива", CharacterClassEnum.Paladin, 80, 80, 5, 0, 10, 0, false, true, []);
        var foe = new RoomEnemy(0, "Ржавый страж", EnemyKind.Guard, 28, 28, 1, 8, 0, false, []);
        return new RoomBattle(1, 1, 1, 0, [hero, hero with { Seat = 1, Name = "Лист", Class = CharacterClassEnum.Shadow }],
            [foe, foe with { Index = 1 }], [], false, false, null);
    }

    [Fact]
    public void ARescuedAllyAppearsAtTheSparkEvenIfTheNextBlowIsFatal()
    {
        var ready = Formation();
        var before = ready with { Heroes = [ready.Heroes[0], ready.Heroes[1] with { Life = 0 }] };
        var film = new PartyFilm(before, before with
        {
            Events = [
                new(1, 1, EventKind.Revived, -1, 20, null, SkillId.Basic, false, 0),
                new(2, 1, EventKind.EnemyMove, 0, -1, null, SkillId.Basic, false, null, Move.Slam),
                new(2, 1, EventKind.EnemyStrike, 0, 20, null, SkillId.Basic, false, null, Move.Slam)
            ]
        });
        var spark = Assert.Single(film.Marks, m => m.Event.Kind == EventKind.Revived);
        Assert.Equal((~0, ~1), (spark.Origin.Actor, spark.Target));
        Assert.False(film.Visible(~1));
        film.Advance((spark.At - .01f) / film.Rate);
        Assert.False(film.Visible(~1));
        film.Advance(.02f / film.Rate);
        Assert.True(film.Visible(~1));
        Assert.Equal(0, film.Sample(~1).Death);
        var blow = Assert.Single(film.Marks, m => m.Event.Kind == EventKind.EnemyStrike);
        Assert.Equal(blow.At, Assert.Single(film.Marks, m => m.Event.Kind == EventKind.Death).At);
        film.Advance((blow.At - film.Time + .05f) / film.Rate);
        Assert.True(film.Sample(~1).Death > 0);
    }

    [Fact]
    public void CoverUsesTheCasterAsActorAndTheProtectedSeatAsTarget()
    {
        var before = Formation();
        var film = new PartyFilm(before, before with
        {
            Heroes = [before.Heroes[0], before.Heroes[1] with { Barrier = 14 }],
            Events = [new(1, 1, EventKind.Barrier, -1, 14, null, SkillId.Cover, false, 0)]
        });
        var clip = Assert.Single(film.Actions);
        Assert.Equal((~0, ~1, Gesture.Guard), (clip.Actor, clip.Target, clip.Gesture));
        Assert.Equal(clip.Target, Assert.Single(film.Marks).Target);
        Assert.Equal(0, clip.Travel);
    }

    [Fact]
    public void AChallengeAuraStartsNoAttackButAnExplicitShoutTargetsTheRightEnemy()
    {
        var battle = Formation();
        var provoked = new RoomEvent(1, 0, EventKind.Provoked, 1, 0, null, SkillId.Basic, false, 0);
        var opening = new PartyFilm(null, battle with { Events = [provoked] });
        Assert.True(opening.Ended);
        Assert.Empty(opening.Actions);
        var shout = new PartyFilm(battle, battle with { Events = [provoked with { Skill = SkillId.Shout }] });
        var clip = Assert.Single(shout.Actions);
        Assert.Equal((~0, 1), (clip.Actor, clip.Target));
        Assert.False(clip.Melee);
    }

    [Fact]
    public void MissingRevisionsDiscardTheComboAndItsPendingCuesUntilANewActionArrives()
    {
        var battle = Formation();
        var room = new RoomView(Guid.NewGuid(), 1, 1, 1, 0, [], [], Battle: battle);
        var strike = new RoomEvent(1, 1, EventKind.Strike, 1, 7, null, SkillId.DoubleStrike, false, 1);
        var combo = room with { Revision = 2, Sequence = 2, Battle = battle with { Events = [strike, strike] } };
        var sounds = new List<Cue>();
        var feedback = new FeedbackTrack(sounds.Add);
        var motion = new PartyMotion();
        motion.Update(room, 0, false, feedback);
        motion.Update(combo, 0, false, feedback);
        Assert.NotNull(motion.Film);
        motion.Update(combo with { Revision = 5, Sequence = 5 }, .01f, false, feedback);
        Assert.Null(motion.Film);
        feedback.Advance(10);
        Assert.Empty(sounds);
        motion.Update(combo with { Revision = 6, Sequence = 6 }, 0, false, feedback);
        Assert.Equal(2, Assert.IsType<PartyFilm>(motion.Film).Current.Hits);
        feedback.Advance(10);
        Assert.Contains(Cue.Hit, sounds);
    }

    [Fact]
    public void ATruncatedTailRetainsTheProjectedEnemyMoveAndRejectsInvalidSlots()
    {
        var battle = Formation();
        var hit = new RoomEvent(7, 1, EventKind.EnemyStrike, 1, 8, null, SkillId.Basic, false, null, Move.Slam);
        var film = new PartyFilm(battle, battle with
        {
            Events = [hit with { Seat = -1 }, hit with { Subject = battle.Enemies.Length }, hit]
        });
        var clip = Assert.Single(film.Actions);
        Assert.Equal((1, ~1, AttackStyle.Crush), (clip.Actor, clip.Target, clip.Style));
        Assert.Equal(clip.Target, Assert.Single(film.Marks).Target);
    }
}
