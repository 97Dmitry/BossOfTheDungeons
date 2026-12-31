using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Desktop.Rendering.Enemies;
using BossOfTheDungeons.Desktop.Rendering.Ranged;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class EnemyMotionTests
{
    private static readonly Spot Den = new(1112, 544, 289);

    [Fact]
    public void EveryPhaseAndEveryExhaustedBasicAttackHasAContact()
    {
        foreach (var kind in Enum.GetValues<EnemyKind>())
        {
            var enemy = Bestiary.Get(kind);
            IEnumerable<Move> moves = enemy.Pattern.Append(Move.Strike);
            if (enemy.Boss) moves = moves.Concat(enemy.SecondPhase);
            foreach (var move in moves.Distinct())
            {
                var clip = ActionClip.Enemy(0, -1, kind, move, 0, Den, BattlePainter.HeroSpot);
                if (clip.Melee) Assert.NotNull(EnemyFrame.Contact(kind));
                else if (move != Move.Block) Assert.NotEqual(RangedArt.None, clip.Art);
            }
        }
        Assert.Equal<Action<EnemyFrame>>(FangImpact.Draw, EnemyFrame.Contact(EnemyKind.Leech)!);
    }

    [Theory]
    [InlineData(EnemyKind.Oracle, true)]
    [InlineData(EnemyKind.Wisp, false)]
    public void SlowIsShownOnceOnTheDefenderWithoutInventingDamage(EnemyKind kind, bool applied)
    {
        var before = Fight(Hero(), Foe(kind));
        var events = new List<BattleEvent> { new(EventKind.EnemyMove, 0, -1, ExecutedMove: Move.Slow) };
        if (applied) events.Add(new(EventKind.Slowed, Amount: 20));
        var film = new TurnFilm(new(before, Command.Guard, new(before, [.. events])), CharacterClassEnum.Ranger);
        var launch = Assert.Single(film.Marks, m => m.Launches);
        Assert.Equal(RangedArt.Slow, launch.Origin.Art);
        Assert.Equal(TurnFilm.Hero, launch.Target);
        Assert.DoesNotContain(film.Marks, m => m.Hurts);
    }

    private static Vector2 Talon(ActionClip clip, float time, int claw)
    {
        var rig = Skeleton.For(EnemyKind.Bear);
        var pose = clip.Sample(time);
        var bones = rig.Animate(time, pose);
        var tip = BearArm.Claw(claw);
        var point = new BearArm(rig, bones, pose.Paw).Project(tip, bones.Project(rig.Bind(tip)));
        var spot = clip.Position(time);
        return new(spot.X + (.5f - point.X) * spot.Size, spot.Floor + (point.Y - 1) * (int)(spot.Size * 376f / 428));
    }

    [Theory]
    [InlineData(Move.Strike)]
    [InlineData(Move.Bleed)]
    [InlineData(Move.Slam)]
    public void TheForelegLiftsThenAllThreeTalonsCrossTheDefender(Move move)
    {
        var hero = BattlePainter.HeroSpot;
        var clip = ActionClip.Enemy(0, -1, EnemyKind.Bear, move, .54f, Den, hero);
        Assert.Equal(AttackStyle.Claw, clip.Style);
        Assert.Equal(3, ClawImpact.Count);
        Assert.Equal(default, clip.Sample(clip.Arrival).Paw);
        Assert.Equal(default, clip.Sample(clip.End).Paw);
        Assert.Equal(Den, clip.Position(clip.End));
        var marks = new List<Trail>();
        for (int i = 0; i < ClawImpact.Count; i++)
        {
            var raised = Talon(clip, clip.Hit - clip.Flight, i);
            var impact = Talon(clip, clip.Hit, i);
            var follow = Talon(clip, clip.Hit + .125f, i);
            Assert.True(raised.Y + 55 < impact.Y);
            Assert.True(follow.Y > impact.Y + 29);
            Assert.InRange(Vector2.Distance(hero.Centre, impact), 0, hero.Size * .34f);
            var scar = ClawImpact.Scar(move, impact, 1, i);
            Assert.True(scar.From.Y < scar.To.Y && scar.From.X > scar.To.X);
            foreach (var other in marks)
                Assert.True(Vector2.Distance(scar.At(.5f), other.At(.5f)) > 19);
            marks.Add(scar);
        }
    }

    [Fact]
    public void TheHeavyBlowLoadsLongerAndFallsMoreSteeplyThanTheRake()
    {
        ActionClip Bear(Move move) => ActionClip.Enemy(0, -1, EnemyKind.Bear, move, 0, Den, BattlePainter.HeroSpot);
        var heavy = Bear(Move.Slam);
        var strike = Bear(Move.Strike);
        var rake = Bear(Move.Bleed);
        Assert.True(heavy.Hit - heavy.Arrival > strike.Hit - strike.Arrival);
        Assert.True(strike.Hit - strike.Arrival > rake.Hit - rake.Arrival);
        float Slope(ActionClip clip) => ClawImpact.Scar(clip.Move, Vector2.Zero, 1, 1).Tangent(.5f).Y;
        Assert.True(Slope(heavy) > Slope(strike) && Slope(strike) > Slope(rake));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void APartyBearHitsTheSeatInThePublicEventEvenWithATruncatedMove(int seat)
    {
        var hero = new RoomHero(0, "Ива", CharacterClassEnum.Paladin, 80, 80, 5, 0, 10, 0, false, true, []);
        var bear = new RoomEnemy(0, "Медведь", EnemyKind.Bear, 28, 28, 1, 8, 0, false, []);
        var room = new RoomBattle(1, 1, 1, 0, [.. Enumerable.Range(0, 4).Select(i => hero with { Seat = i })],
            [bear, bear with { Index = 1 }, bear with { Index = 2 }],
            [new(5, seat, EventKind.EnemyStrike, 2, 8, null, SkillId.Basic, false, null, Move.Bleed)], false, false, null);
        var film = new PartyFilm(null, room);
        var clip = Assert.Single(film.Actions);
        Assert.Equal((2, ~seat, AttackStyle.Claw), (clip.Actor, clip.Target, clip.Style));
        Assert.Equal(clip.Hit, Assert.Single(film.Marks).At);
        var contact = Talon(clip, clip.Hit, 1);
        var target = film.Actor(~seat).Home;
        Assert.InRange(Vector2.Distance(contact, target.Centre), 0, target.Size * .38f);
        film.Advance(clip.Hit + .04f);
        Assert.True(film.Sample(2).Paw.Weight > .95f);
        for (int i = 0; i < 4; i++)
            Assert.Equal(i == seat, film.Sample(~i).Recoil > 0);
    }

    [Fact]
    public void ReflectionDoesNotSnapTheArmBackToTheGround()
    {
        var before = Fight(Hero(), Foe(EnemyKind.Bear));
        BattleEvent[] events = [
            new(EventKind.EnemyMove, 0, -1, ExecutedMove: Move.Slam),
            new(EventKind.EnemyStrike, 0, 12), new(EventKind.Reflection, 0, 2)];
        var film = new TurnFilm(new(before, Command.Guard, new(before, events)), CharacterClassEnum.Warrior);
        var reflection = Assert.Single(film.Marks, m => m.Event.Kind == EventKind.Reflection);
        film.Advance(reflection.At + .04f);
        Assert.True(film.Sample(0).Recoil > 0);
        Assert.Equal(film.Current.Sample(film.Time).Paw, film.Sample(0).Paw);
        Assert.True(film.Sample(0).Paw.Weight > 0);
    }

    [Fact]
    public void GuardAndInterruptNeverStartASwipe()
    {
        foreach (var clip in new[] {
            ActionClip.Enemy(0, 0, EnemyKind.Bear, Move.Block, 0, Den, Den),
            ActionClip.Enemy(0, 0, EnemyKind.Bear, Move.Slam, 0, Den, Den, interrupted: true) })
        {
            Assert.False(clip.Melee);
            Assert.Equal(0, clip.Travel);
            Assert.Equal(default, clip.Sample(clip.Hit).Paw);
        }
    }

    [Theory]
    [InlineData(EnemyKind.Hound, Move.Bleed)]
    [InlineData(EnemyKind.Viper, Move.Poison)]
    [InlineData(EnemyKind.Chimera, Move.Strike)]
    public void TheJawClosesAtTheBiteAndTheFeetRemainPlanted(EnemyKind kind, Move move)
    {
        var rig = Skeleton.For(kind);
        var clip = ActionClip.Enemy(0, -1, kind, move, 0, Den, BattlePainter.HeroSpot);
        var bite = clip.Sample(clip.Hit);
        Assert.True(clip.Sample(clip.Hit - clip.Flight * .5f).Jaw > 0);
        Assert.True(bite.Jaw < 0);
        var rest = rig.Animate(1, bite with { Jaw = 0 });
        var snap = rig.Animate(1, bite);
        var foot = rig.Bind(new(.52f, 1));
        var tooth = rig.Bind(new(.95f, rig.Hinge.Y + .09f));
        Assert.Equal(rest.Project(foot), snap.Project(foot));
        Assert.True(snap.Project(tooth).Y < rest.Project(tooth).Y - .02f);
    }
}
