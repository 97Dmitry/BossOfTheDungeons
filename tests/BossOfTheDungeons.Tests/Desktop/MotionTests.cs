using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Desktop;

public class MotionTests
{
    [Fact]
    public void PartyRevisionsPreserveRepeatHitsAndOnlyHideAFallenEnemyAfterItsDeathClip()
    {
        var strike = new RoomEvent(1, 0, EventKind.Strike, 0, 14, null, SkillId.DoubleStrike, false, 0);
        var foe = new RoomEnemy(0, "Страж", EnemyKind.Guard, 28, 28, 1, 8, 0, false, []);
        var hero = new RoomHero(0, "Ива", CharacterClassEnum.Shadow, 80, 80, 2, 0, 10, 0, false, true, []);
        var battle = new RoomBattle(1, 1, 1, 0, [hero, hero with { Seat = 1 }], [foe],
            [strike], false, false, null);
        var room = new RoomView(Guid.NewGuid(), 1, 1, 1, 0, [], [], Battle: battle);
        var motion = new PartyMotion();
        motion.Update(room, 0, false);
        Assert.Null(motion.Film);
        var finished = battle with
        {
            Enemies = [foe with { Health = 0 }],
            Events = [strike, strike, strike with { Kind = EventKind.Death }]
        };
        var next = room with { Revision = 2, Sequence = 2, Battle = null, FinalBattle = finished };
        motion.Update(next, 0, false);
        var film = Assert.IsType<PartyFilm>(motion.Film);
        var clip = Assert.Single(film.Actions);
        var hits = film.Marks.Where(m => m.Event.Kind == EventKind.Strike).ToArray();
        Assert.Equal(2, hits.Length);
        Assert.Equal(2, clip.Hits);
        Assert.Equal(SkillId.DoubleStrike, clip.Skill);
        Assert.Same(finished, motion.Ending);
        Assert.False(film.Actor(0).Hidden);
        motion.Update(next with { Sequence = 3 }, hits[0].At + .03f, false);
        Assert.Same(film, motion.Film);
        Assert.True(film.Sample(0).Recoil > 0);
        Assert.Equal(0, film.Sample(0).Death);
        motion.Update(next, hits[1].At - hits[0].At, false);
        Assert.True(film.Sample(0).Death > 0);
        motion.Update(next, film.Duration, false);
        Assert.Equal(1, film.Sample(0).Death);
        Assert.Null(motion.Ending);
        Assert.Null(motion.Film);
        motion.Update(next with { Revision = 3 }, 0, true);
        Assert.Null(motion.Film);
        motion.Update(next with { Revision = 4, Generation = 2 }, 0, false);
        Assert.Null(motion.Film);
        motion.Update(room, 0, false);
        motion.Update(next, 0, false);
        Assert.NotNull(motion.Ending);
        motion.Skip();
        motion.Update(next, 0, false);
        Assert.Null(motion.Ending);
    }

    [Fact]
    public void FullSkillBarAndRosterKeepTheirOwnHitRegions()
    {
        for (int count = 5; count <= 7; count++)
        {
            for (int i = 0; i < count; i++)
            {
                var cell = Stage.Skill(i, count);
                Assert.InRange(cell.Right, 1, 579);
                Assert.True(i == 0 || cell.Left > Stage.Skill(i - 1, count).Right);
            }
        }
        for (int count = 1; count <= 3; count++)
        {
            for (int i = 0; i < count; i++)
            {
                var cell = Stage.Target(i, count);
                Assert.True(cell.Right <= Stage.Width);
                Assert.True(i == 0 || cell.Left > Stage.Target(i - 1, count).Right);
                Assert.Equal(Stage.EnemyX(i, count), cell.Center.X);
                Assert.False(cell.Intersects(BattlePainter.Inspect));
                Assert.False(cell.Intersects(BattlePainter.ToMenu));
            }
        }
    }

    [Fact]
    public void FireballPlaysOncePerStruckEnemyThenBurnsWithoutAnotherProjectile()
    {
        using var session = CampaignSession.Open();
        var game = Launch.Parse(["--demo"])!.Begin(session);
        game.Confirm();
        var run = game.Run!;
        var count = run.History.Count;
        var turn = run.LastAction!;
        var reel = new TurnFilm(turn, run.Hero.Class);
        var hits = reel.Marks.Where(m => m.Event.Kind == EventKind.Strike).ToArray();
        Assert.Equal([0, 1], hits.Select(hit => hit.Target));
        Assert.Equal(41, hits.Sum(hit => hit.Event.Amount));
        Assert.Single(reel.Actions, a => a.Actor == TurnFilm.Hero);
        var burn = reel.Marks.Where(m => m.Event.Kind == EventKind.Ailment).ToArray();
        Assert.Equal(10, burn.Sum(hit => hit.Event.Amount));
        Assert.All(burn, hit => Assert.True(hit.At > hits[^1].At));
        Assert.All(reel.Marks, hit => Assert.InRange(hit.At, 0, reel.Duration));
        Assert.False(reel.Ended);
        reel.Advance(.1f);
        var pose = reel.Sample(TurnFilm.Hero);
        Assert.NotEqual(default, pose);
        Assert.Equal(pose, reel.Sample(TurnFilm.Hero));
        reel.Advance(10);
        Assert.True(reel.Ended);
        Assert.Equal(count, run.History.Count);
        Assert.Equal([24, 30], run.Battle!.Enemies.Select(e => e.Health));
    }

    [Fact]
    public void FastEnemyOpeningUsesTheActualEnemyMoveBeforePlayerInput()
    {
        var hero = Hero();
        var opening = Opening(hero, Foe(EnemyKind.Hound));
        Assert.Null(TurnFilm.Opening(opening, hero.Class));
        var state = Combat.Open(hero, opening, 37);
        var film = TurnFilm.Opening(state, hero.Class);
        Assert.NotNull(film);
        var move = Assert.Single(film.Actions);
        Assert.Equal(0, move.Actor);
        Assert.Equal(TurnFilm.Hero, move.Target);
        Assert.Equal(state.OpeningEvents.Single(e => e.Kind == EventKind.EnemyMove).ExecutedMove, move.Move);
        film.Advance(move.Hit + .05f);
        Assert.True(film.Sample(TurnFilm.Hero).Recoil > 0);
    }

    [Fact]
    public void TheRingerEnragesBeforeCastingAndTheHeroFallsAfterTheCounter()
    {
        var before = Fight(Hero(), Foe(EnemyKind.Ringer));
        var events = new BattleEvent[]
        {
            new(EventKind.Strike, 0, 330),
            new(EventKind.Enrage, 0),
            new(EventKind.EnemyMove, 0, -1, ExecutedMove: Move.Toll),
            new(EventKind.EnemyStrike, 0, before.Life)
        };
        var film = new TurnFilm(new(before, Command.Attack(SkillId.Pin),
            new(before with { Life = 0 }, events)), CharacterClassEnum.Ranger);
        Assert.Equal(Gesture.Bow, film.Current.Gesture);
        Assert.False(film.Enraged(0));
        film.Advance(film.Actions[1].Start);
        Assert.True(film.Enraged(0));
        Assert.Equal(Gesture.Cast, film.Current.Gesture);
        Assert.Equal(0, film.Sample(TurnFilm.Hero).Death);
        film.Advance(film.Duration);
        Assert.Equal(1, film.Sample(TurnFilm.Hero).Death);
    }

    [Fact]
    public void TheDefenderFallsOnlyAfterBothHitsOfTheDoubleStrikeReaction()
    {
        var before = Fight(Hero(), Foe(EnemyKind.Hound), Foe(EnemyKind.Oracle), Foe(EnemyKind.Bear));
        var events = new BattleEvent[]
        {
            new(EventKind.Guard),
            new(EventKind.Reaction, 2, Skill: SkillId.DoubleStrike),
            new(EventKind.Strike, 2, 8), new(EventKind.Strike, 2, 10),
            new(EventKind.Death, 2), new(EventKind.Explosion, 0, 10),
            new(EventKind.EnemyMove, 1, ExecutedMove: Move.Block),
            new(EventKind.EnemyBlocked, 1)
        };
        var film = new TurnFilm(new(before, Command.Guard, new(before, events)), CharacterClassEnum.Warrior);
        Assert.Equal(3, film.Actions.Count);
        Assert.Equal(SkillId.DoubleStrike, film.Actions[1].Skill);
        var hits = film.Marks.Where(m => m.Event.Kind == EventKind.Strike).ToArray();
        Assert.True(hits[1].At > hits[0].At);
        Assert.Equal(0, film.Sample(2).Death);
        film.Advance(hits[1].At + .15f);
        Assert.InRange(film.Sample(2).Death, .01f, .99f);
        Assert.Equal(0, film.Sample(1).Death);
        film.Advance(film.Duration);
        Assert.Equal(1, film.Sample(2).Death);
    }

    [Fact]
    public void ReadinessUsesForecastAndExcludesFallenTargets()
    {
        var state = Fight(Hero(), Foe(EnemyKind.Hound), Foe(EnemyKind.Viper));
        state.Enemies[0].Health = 0;
        state.Enemies[1].Readiness = Initiative.Threshold;
        var order = TurnOrder.Read(state);
        Assert.DoesNotContain(order, x => x.Actor == 0);
        Assert.Contains(order, x => x.Actor == 1 && x.Delay == 0);
        Assert.Contains(order, x => x.Actor == TurnFilm.Hero);
    }

    [Fact]
    public void EverySkeletonHasRootedFeetAndIndependentWeaponAndHeadMotion()
    {
        var rigs = Enum.GetValues<CharacterClassEnum>().Select(Skeleton.For)
            .Concat(Enum.GetValues<EnemyKind>().Select(Skeleton.For));
        foreach (var rig in rigs)
        {
            var rest = rig.Bind(new Vector2(.5f, 1));
            var chest = rig.Bind(new Vector2(.5f, .41f));
            var head = rig.Bind(new Vector2(.64f, .17f));
            var hand = rig.Bind(new Vector2(.95f, .45f));
            var breathe = rig.Animate(1.33f, default);
            if (!rig.Airborne) Assert.InRange(Vector2.Distance(breathe.Project(rest), rest.Point), 0, .002f);
            var swing = rig.Animate(.3f, Pose.Strike(AttackStyle.Slash, .55f, 0));
            var armTravel = swing.Project(hand) - hand.Point;
            var chestTravel = swing.Project(chest) - chest.Point;
            Assert.True((armTravel - chestTravel).Length() > .001f);
            Assert.True((swing.Project(head) - head.Point - chestTravel).Length() > .001f);
        }
    }
}
