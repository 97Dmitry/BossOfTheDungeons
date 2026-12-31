using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Desktop.Rendering.Ranged;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Desktop;

public class RangedTests
{
    private static readonly Spot Left = BattlePainter.HeroSpot, Right = new(1260, 544, 264);

    [Fact]
    public void EveryRangedMoveHasAFullCycleAndEveryEffectHasACaller()
    {
        var seen = new HashSet<RangedArt>();
        void Check(ActionClip clip)
        {
            if (clip.Gesture is not (Gesture.Cast or Gesture.Bow))
            {
                Assert.Equal(RangedArt.None, clip.Art);
                return;
            }
            Assert.NotEqual(RangedArt.None, clip.Art);
            seen.Add(clip.Art);
            Assert.Equal(0, clip.Travel);
            Assert.True(clip.Motion.Wind > 0 && clip.Flight > 0 && clip.Motion.Recovery > 0);
            float launch = clip.Hit - clip.Flight;
            Assert.Equal(clip.Start + clip.Motion.Wind, launch, .0001f);
            Assert.False(RangedFrame.Active(clip, 0, clip.Start - clip.Hit - .001f));
            Assert.True(RangedFrame.Active(clip, 0, -clip.Flight));
            Assert.Equal(1, RangedFrame.Charge(clip, 0, -clip.Flight));
            Assert.Equal(1, clip.Sample(launch).Reach, .0001f);
            Assert.True(RangedFrame.Active(clip, 0, 0));
            Assert.True(RangedFrame.Active(clip, 0, clip.End - clip.Hit - .001f));
            Assert.False(RangedFrame.Active(clip, 0, clip.End - clip.Hit + .001f));
            Assert.Equal(default, clip.Sample(clip.End));
        }

        foreach (var hero in Enum.GetValues<CharacterClassEnum>())
            foreach (var skill in Enum.GetValues<SkillId>())
                Check(ActionClip.Player(-1, 0, hero, skill, ActionKind.Attack, 0, Left, Right));
        foreach (var foe in Enum.GetValues<EnemyKind>())
            foreach (var move in Enum.GetValues<Move>())
                Check(ActionClip.Enemy(0, -1, foe, move, 0, Right, Left));
        Assert.DoesNotContain(RangedArt.None, seen);
        Assert.Equal(Enum.GetValues<RangedArt>().Length - 1, seen.Count);
    }

    [Fact]
    public void BasicProjectilesMatchTheAttackerAndGuardFiresNone()
    {
        ActionClip Basic(CharacterClassEnum hero) =>
            ActionClip.Player(-1, 0, hero, SkillId.Basic, ActionKind.Attack, 0, Left, Right);
        Assert.Equal(RangedArt.Arcane, Basic(CharacterClassEnum.Mage).Art);
        Assert.Equal(RangedArt.Shadow, Basic(CharacterClassEnum.ShadowMage).Art);
        Assert.Equal(RangedArt.Arrow, Basic(CharacterClassEnum.Ranger).Art);
        Assert.Equal(RangedArt.None, Basic(CharacterClassEnum.Thief).Art);
        Assert.Equal(RangedArt.Arrow, ActionClip.Enemy(0, -1, EnemyKind.Roy, Move.Strike, 0, Right, Left).Art);
        Assert.Equal(RangedArt.None, ActionClip.Enemy(0, -1, EnemyKind.Guard, Move.Strike, 0, Right, Left).Art);
        Assert.Equal(RangedArt.None, ActionClip.Enemy(0, 0, EnemyKind.Roy, Move.GlassHail, 0, Right, Right, true).Art);
        Assert.Equal(RangedArt.None, ActionClip.Player(-1, -1, CharacterClassEnum.Mage, SkillId.Basic,
            ActionKind.Guard, 0, Left, Left).Art);
    }

    [Fact]
    public void VolleyDrawsTheStringAndLetsGoWhileTheArrowIsInFlight()
    {
        var clip = ActionClip.Player(-1, 2, CharacterClassEnum.Ranger, SkillId.Volley, ActionKind.Attack,
            .5f, Left, Right, multiple: true);
        float release = clip.Hit - clip.Flight;
        var draw = clip.Sample(release - .08f);
        var free = clip.Sample(release + .16f);
        Assert.True(draw.Draw > .9f);
        Assert.Equal(0, draw.Loosed);
        Assert.Equal(0, free.Draw);
        Assert.Equal(1, free.Loosed);
        var bow = Skeleton.For(CharacterClassEnum.Ranger);
        var palm = bow.Bind(new(.505f, .318f));
        var limb = bow.Bind(new(.80f, .32f));
        float Length(Pose pose)
        {
            var bones = bow.Animate(1, pose);
            return bones.Project(limb).X - bones.Project(palm).X;
        }
        Assert.True(Length(draw) > Length(draw with { Draw = 0 }) + .06f);
        Assert.Equal(default, clip.Sample(clip.End));
    }

    [Fact]
    public void ThreeNeedlesCanOverlapButNeverChargeBeforeTheirOwnGesture()
    {
        var before = Fight(Hero(), Foe(EnemyKind.Widow));
        var strike = new BattleEvent(EventKind.Strike, 0, 4, Skill: SkillId.Needles);
        var film = new TurnFilm(new(before, Command.Attack(SkillId.Needles), new(before, [strike, strike, strike])),
            CharacterClassEnum.Thief);
        var clip = Assert.Single(film.Actions);
        Assert.Equal(RangedArt.Needles, clip.Art);
        Assert.Equal(3, film.Marks.Count);
        Assert.True(clip.Flight > clip.Cadence);
        for (int i = 1; i < 3; i++)
        {
            float launch = film.Marks[i].At - clip.Flight;
            Assert.InRange(launch, film.Marks[i - 1].At - clip.Flight, film.Marks[i - 1].At);
            Assert.False(RangedFrame.Active(clip, i, -clip.Flight - clip.Cadence));
            Assert.Equal(.5f, RangedFrame.Charge(clip, i, -clip.Flight - clip.Cadence * .375f), .0001f);
            Assert.True(RangedFrame.Active(clip, i - 1, launch - film.Marks[i - 1].At));
        }
    }

    [Fact]
    public void PublicEventsKeepTheArcherTheVictimsAndTheTypeOfRetaliation()
    {
        var keeper = new RoomHero(0, "Ива", CharacterClassEnum.Paladin, 72, 80, 5, 0, 10, 0, false, true, []);
        var archer = keeper with { Seat = 1, Class = CharacterClassEnum.Ranger, Name = "Лист" };
        var first = new RoomEnemy(0, "Ржавый страж", EnemyKind.Guard, 28, 28, 1, 8, 0, false, []);
        var second = first with { Index = 1, Name = "Огненная химера", Kind = EnemyKind.Chimera };
        var before = new RoomBattle(1, 1, 1, 1, [keeper, archer], [first, second], [], false, false, null);
        var shot = new RoomEvent(1, 1, EventKind.Strike, 0, 8, null, SkillId.Volley, false, 1);
        var film = new PartyFilm(before, before with
        {
            Events = [shot, shot with { Subject = 1 },
                new(2, 0, EventKind.EnemyMove, 1, -1, null, SkillId.Basic, false, null, Move.Burn),
                new(2, 0, EventKind.EnemyStrike, 1, 11, null, SkillId.Basic, false, null, Move.Burn)]
        });
        Assert.Equal(2, film.Actions.Count);
        var volley = film.Actions[0];
        Assert.Equal((~1, RangedArt.Volley, true), (volley.Actor, volley.Art, volley.MultipleTargets));
        Assert.Equal([0, 1], film.Marks.Where(m => m.Event.Kind == EventKind.Strike).Select(m => m.Target));
        var counter = film.Actions[1];
        Assert.True(counter.Start >= volley.End);
        Assert.Equal((1, ~0, RangedArt.Breath), (counter.Actor, counter.Target, counter.Art));
    }

    [Fact]
    public void PaintMasksAreFiniteAndTheFlameAnimationLoopsWithoutReadingANeighbour()
    {
        foreach (var shape in Enum.GetValues<BrushKind>())
        {
            var bounds = BrushAtlas.Source(shape);
            Assert.True(bounds.Left >= 0 && bounds.Top >= 0);
            Assert.True(BrushAtlas.Sample(shape, .52f, 0) > 0);
            for (int u = 0; u <= 16; u++)
                for (int v = -8; v <= 8; v++)
                    Assert.True(float.IsFinite(BrushAtlas.Sample(shape, u / 16f, v / 8f)));
        }
        var frames = new HashSet<Rectangle>();
        foreach (bool jet in new[] { false, true })
        {
            for (int i = 0; i < 24; i++)
                Assert.True(frames.Add(FlameAtlas.Source(jet, i / 48f)));
            Assert.Equal(FlameAtlas.Source(jet, 0), FlameAtlas.Source(jet, .5f));
        }
    }
}
