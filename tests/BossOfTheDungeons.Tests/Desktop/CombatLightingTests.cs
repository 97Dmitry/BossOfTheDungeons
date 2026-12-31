using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Desktop.Rendering.Ranged;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class CombatLightingTests
{
    private static readonly Spot Left = BattlePainter.HeroSpot, Right = new(1150, 544, 274);

    private static FlightPath Path(SkillId skill)
    {
        var clip = ActionClip.Player(-1, 0, CharacterClassEnum.Mage, skill, ActionKind.Attack, .5f, Left, Right);
        return new(clip, new(378, 303), Right.Centre, clip.Target, 0, Right.Floor, 92, 1);
    }

    [Fact]
    public void FireTravelsOnTheRenderedArcAndDecaysAtImpact()
    {
        var route = Path(SkillId.FireBall);
        var clip = route.Clip;
        var lights = new CombatLighting();
        CombatLighting.Light Read(float age)
        {
            lights.Clear();
            lights.Cast(route, age);
            return Assert.Single(lights.Sources);
        }
        var launch = Read(-clip.Flight);
        Assert.Equal(route.Hand, launch.Position);
        Assert.True(launch.Hue.R > launch.Hue.G && launch.Hue.G > launch.Hue.B);
        Assert.True(launch.At(route.Hand) > launch.At(Left.Centre));
        Assert.Equal(0, launch.At(route.Target));
        var flying = Read(-clip.Flight * .5f);
        Assert.Equal(route.Comet.At(.5f), flying.Position);
        Assert.True(flying.Position.Y < route.Hand.Y);
        var floor = new Vector2(flying.Position.X, route.Floor);
        Assert.InRange(flying.At(floor), .01f, flying.Power);
        Assert.True(lights.Highlight(flying.Position, Color.White).R > lights.Highlight(floor, Color.White).R);
        Assert.Equal(0, lights.Highlight(flying.Position, Color.White).A);
        Assert.Equal(Color.Transparent, lights.Highlight(flying.Position, Color.Transparent));
        var contact = Read(0);
        Assert.Equal(route.Target, contact.Position);
        Assert.True(contact.Power > flying.Power);
        Assert.True(contact.Power > Read(.06f).Power);
        Assert.True(Read(.10f).Power > Read(.19f).Power);
        lights.Clear();
        lights.Cast(route, clip.Motion.Recovery);
        Assert.Empty(lights.Sources);
    }

    [Fact]
    public void AStormHasOneChargingHandAndBranchesAboveTheMarkedEnemies()
    {
        var first = Path(SkillId.Storm);
        var second = first with { Slot = 1, Target = new Vector2(792, 430) };
        var lights = new CombatLighting();
        lights.Cast(first, -first.Clip.Flight);
        lights.Cast(second, -first.Clip.Flight);
        var lamp = Assert.Single(lights.Sources);
        Assert.Equal(first.Hand, lamp.Position);
        Assert.True(lamp.Hue.B > lamp.Hue.R);
        lights.Clear();
        lights.Cast(first, 0);
        lights.Cast(second, 0);
        Assert.Equal(4, lights.Sources.Count);
        foreach (var route in new[] { first, second })
        {
            Assert.Contains(lights.Sources, l => l.Position == route.Crown);
            Assert.Contains(lights.Sources, l => Vector2.Distance(l.Position, route.Target) < .001f);
        }
    }

    [Fact]
    public void AHostileJetEmitsAtTheLeadingEdgeAndAlongTheFlame()
    {
        var enemy = PartyFilm.EnemySpot(0, 2);
        var hero = PartyFilm.HeroSpot(0, 4);
        var breath = ActionClip.Enemy(0, ~0, EnemyKind.Chimera, Move.Burn, 0, enemy, hero);
        var path = new FlightPath(breath, enemy.Centre, hero.Centre, ~0, 0, hero.Floor, 208, .74f);
        var lights = new CombatLighting();
        lights.Cast(path, -breath.Flight * .5f);
        Assert.Equal(2, lights.Sources.Count);
        var tip = lights.Sources[0];
        Assert.Equal(Vector2.Lerp(path.Hand, path.Target, .5f), tip.Position);
        Assert.InRange(lights.Sources[1].Position.X, tip.Position.X, path.Hand.X);
        Assert.Equal(CombatLighting.Spectrum(Path(SkillId.FireBall).Clip), tip.Hue);
        Assert.NotEqual(CombatLighting.Spectrum(Path(SkillId.Hex).Clip), tip.Hue);
    }

    [Fact]
    public void DrainReturnsLightToTheCasterWhileTheImpactFades()
    {
        var path = Path(SkillId.Drain);
        var lights = new CombatLighting();
        CombatLighting.Light Current(float recovery)
        {
            lights.Clear();
            lights.Cast(path, path.Clip.Motion.Recovery * recovery);
            return Assert.Single(lights.Sources, l => l.Position != path.Target);
        }
        var early = Current(.25f);
        var late = Current(.75f);
        Assert.True(early.Position.X > late.Position.X);
        Assert.True(late.At(path.Hand) > early.At(path.Hand));
        Assert.True(early.At(path.Target) > late.At(path.Target));
    }

    [Fact]
    public void BracingIlluminatesBothDefendersAndLeavesTheOpposingSlotUnlit()
    {
        var hero = new RoomHero(0, "Ива", CharacterClassEnum.Paladin, 80, 80, 5, 0, 10, 0, false, true, []);
        var guard = new RoomEnemy(0, "Ржавый страж", EnemyKind.Guard, 28, 28, 1, 8, 0, false, []);
        var battle = new RoomBattle(1, 1, 1, 1, [hero, hero with { Seat = 1 }], [guard],
            [new(1, 1, EventKind.Braced, 0, 1, null, SkillId.Basic, false, null)], false, false, null);
        var film = new PartyFilm(null, battle);
        film.Advance(film.Current.Hit / film.Rate);
        var lights = new CombatLighting();
        Assert.True(lights.Begin(film, false));
        Assert.Equal(2, lights.Sources.Count);
        Assert.Contains(lights.Sources, l => l.Position == film.Position(~0).Centre);
        Assert.Contains(lights.Sources, l => l.Position == film.Position(~1).Centre);
        Assert.Equal(Color.Transparent, lights.Highlight(film.Position(0).Centre, Color.White));
    }

    [Fact]
    public void EachStrikeLightsOneWoundAndReducedFlashesDisableAllLightSources()
    {
        var before = Fight(Hero(), Foe(EnemyKind.Guard));
        var film = new TurnFilm(new(before, Command.Attack(SkillId.SteelStrike),
            new(before, [new(EventKind.Strike, 0, 12)])), CharacterClassEnum.Warrior);
        var lights = new CombatLighting();
        Assert.True(lights.Begin(film, false));
        Assert.Empty(lights.Sources);
        film.Advance(film.Current.Hit);
        Assert.True(lights.Begin(film, false));
        var hit = Assert.Single(lights.Sources);
        Assert.True(hit.At(film.Position(0).Centre) > 0);
        Assert.False(lights.Begin(film, true));
        Assert.Empty(lights.Sources);
        Assert.True(lights.Begin(film, false));
        Assert.Equal(hit, Assert.Single(lights.Sources));
        film.Advance(film.Duration);
        Assert.False(lights.Begin(film, false));
        Assert.Empty(lights.Sources);
    }
}
