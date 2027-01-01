using System.Buffers.Binary;
using BossOfTheDungeons.Desktop.Rendering;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class FrameAnimationTests
{
    private static readonly Spot Left = BattlePainter.HeroSpot, Right = new(1150, 544, 274);

    private static (int Width, int Height) Sheet(string name)
    {
        using var stream = typeof(FrameAtlas).Assembly.GetManifestResourceStream($"BossOfTheDungeons.Desktop.Assets.{name}.png");
        Assert.NotNull(stream);
        Span<byte> header = stackalloc byte[24];
        stream.ReadExactly(header);
        return (BinaryPrimitives.ReadInt32BigEndian(header[16..]), BinaryPrimitives.ReadInt32BigEndian(header[20..]));
    }

    private static void Check(Strip strip, int count)
    {
        var (width, height) = Sheet(strip.Sheet);
        Assert.Equal(count, strip.Frames.Length);
        Assert.Distinct(strip.Frames.Select(cell => cell.Source));
        foreach (var cell in strip.Frames)
        {
            Assert.InRange(cell.Pivot, 1, cell.Width - 1);
            Assert.InRange(cell.X, 0, width - cell.Width);
            Assert.InRange(cell.Y, 0, height - cell.Height);
            Assert.True(cell.Height > 40);
        }
    }

    [Fact]
    public void EveryClassHasFiveRowsAndFallsToTheSameFloorInBothDirections()
    {
        foreach (var hero in Enum.GetValues<CharacterClassEnum>())
        {
            var strip = FrameAtlas.Hero(hero);
            Check(strip, 25);
            float scale = ActorRig.HeroScale(strip, Left.Size);
            var ready = strip.Frames[Frames.Ready].Place(Left, scale);
            var fallen = strip.Frames[^1].Place(Left, scale);
            Assert.True(fallen.Height < ready.Height * .5f);
            foreach (var cell in strip.Frames)
            {
                var right = cell.Place(Left, scale);
                var left = cell.Place(Left, scale, mirror: true);
                Assert.InRange(Math.Abs(right.Bottom - fallen.Bottom), 0, 1);
                Assert.InRange(Math.Abs(right.Left + left.Right - 2 * Left.X), 0, 1);
            }
        }
        foreach (var name in new[] { "PortraitsOne", "PortraitsTwo" })
        {
            var (width, height) = Sheet(name);
            Assert.Equal(width, height);
            Assert.True(width / 4 >= 220);
        }
    }

    [Fact]
    public void EverySubclassHasFourDistinctPortraitCellsAndStillModeHoldsTheFirst()
    {
        var paths = Enum.GetValues<Ascendancy>().Where(p => p != Ascendancy.None).ToArray();
        Assert.Equal(24, paths.Length);
        var used = new HashSet<(string Sheet, Microsoft.Xna.Framework.Rectangle Cell)>();
        foreach (var path in paths)
        {
            var animation = PathPortrait.For(path);
            var (width, height) = Sheet(animation.Sheet);
            var times = Enumerable.Range(0, 300).Select(t => t / 60f).ToArray();
            var frames = times.Select(t => animation.Source(width, height, t, false)).Distinct().ToArray();
            Assert.Equal(4, frames.Length);
            Assert.All(times, t => Assert.Equal(frames[0], animation.Source(width, height, t, true)));
            foreach (var cell in frames)
            {
                Assert.True(cell.Width >= 220 && cell.Height >= 220);
                Assert.InRange(cell.X, 0, width - cell.Width);
                Assert.InRange(cell.Y, 0, height - cell.Height);
                Assert.DoesNotContain(used, other => other.Sheet == animation.Sheet && cell.Intersects(other.Cell));
                Assert.True(used.Add((animation.Sheet, cell)));
            }
        }
        Assert.Equal(96, used.Count);
    }

    [Fact]
    public void TheGuardianLowersTheShieldThroughBothIntermediatePoses()
    {
        var guardian = PathPortrait.For(Ascendancy.Guardian);
        var (width, height) = Sheet(guardian.Sheet);
        float[] time = [0, 1.4f, 1.6f, 1.8f, 2.5f, 2.7f, 2.9f];
        Assert.Equal([0, 1, 2, 3, 2, 1, 0],
            time.Select(t => guardian.Source(width, height, t, false).Center.X * 4 / width));
    }

    [Fact]
    public void EachWitnessHasASeparatePortraitForEveryMood()
    {
        var (width, height) = Sheet("Witnesses");
        var cells = (from chapter in Enum.GetValues<StoryChapter>()
                     from mood in Enum.GetValues<StoryMood>()
                     select StoryPainter.Cell(chapter, mood)).ToArray();
        foreach (var cell in cells)
        {
            Assert.Equal(cell.Width, cell.Height);
            Assert.InRange(cell.X, 0, width - cell.Width);
            Assert.InRange(cell.Y, 0, height - cell.Height);
            Assert.Single(cells, other => other.Intersects(cell));
        }
    }

    [Fact]
    public void AllOpponentsAndPhaseChangesHaveTheirOwnFrames()
    {
        List<Strip> strips = [];
        foreach (var kind in Enum.GetValues<EnemyKind>())
        {
            strips.Add(FrameAtlas.Enemy(kind, false));
            strips.Add(FrameAtlas.Pursuit(kind, false));
            if (kind is EnemyKind.Keeper or EnemyKind.Tollkeeper or EnemyKind.Widow)
            {
                strips.Add(FrameAtlas.Enemy(kind, true));
                strips.Add(FrameAtlas.Pursuit(kind, true));
            }
        }
        Assert.Distinct(strips.Select(s => (s.Sheet, s.Frames[0].Source)));
        foreach (var strip in strips) Check(strip, 6);
    }

    [Fact]
    public void StillModeFreezesDistanceBasedStepsAndTimedPortraitFrames()
    {
        Assert.Equal([0, 1, 2, 3, 4, 0], Enumerable.Range(0, 6).Select(i => Frames.Walk(24 * i, true, false)));
        Assert.Equal(Frames.Ready, Frames.Walk(177, false, false));
        Assert.Equal(Frames.Ready, Frames.Walk(177, true, true));
        float[] time = [0, 1.8f, 2, 3, 3.7f, 4, 5];
        Assert.Equal([0, 1, 2, 3, 2, 1, 0], time.Select(t => Frames.Portrait(t, false)));
        Assert.All(time, t => Assert.Equal(0, Frames.Portrait(t, true)));
    }

    [Fact]
    public void RunningPlaysInBothDirectionsAndStopsForBothHits()
    {
        var clip = ActionClip.Player(-1, 0, CharacterClassEnum.Rogue, SkillId.DoubleStrike, ActionKind.Attack, .1f, Left, Right, 2);
        foreach (bool back in new[] { false, true })
        {
            var samples = Enumerable.Range(1, 99).Select(i => Frames.Action(clip, back
                ? clip.Departure + (clip.End - clip.Departure) * i / 100
                : clip.Start + (clip.Arrival - clip.Start) * i / 100));
            Assert.Equal([5, 6, 7, 8, 9], samples.Distinct().Order());
        }
        Assert.Equal(13, Frames.Action(clip, clip.Hit));
        Assert.Equal(13, Frames.Action(clip, clip.Hit + clip.Cadence));
        Assert.Equal(Frames.Ready, Frames.Action(clip, clip.End));
    }

    [Fact]
    public void ArchersReleaseAtLaunchAndHaveAlreadyRecoveredAtImpact()
    {
        var clip = ActionClip.Player(-1, 0, CharacterClassEnum.Ranger, SkillId.Pin, ActionKind.Attack, 0, Left, Right);
        Assert.Equal(12, Frames.Action(clip, clip.Hit - clip.Flight - .015f));
        Assert.Equal(13, Frames.Action(clip, clip.Hit - clip.Flight));
        Assert.NotEqual(13, Frames.Action(clip, clip.Hit));
        var bite = ActionClip.Enemy(0, -1, EnemyKind.Hound, Move.Strike, 0, Right, Left);
        var run = Enumerable.Range(1, 100).Select(i => Frames.Action(bite, bite.Arrival * i / 101));
        Assert.Equal([6, 7, 8, 9, 10, 11], run.Distinct().Order());
        Assert.Equal(1, Frames.Action(bite, bite.Hit - bite.Flight));
        Assert.Equal(2, Frames.Action(bite, bite.Hit));
    }

    private static RoomBattle Pair()
    {
        var hero = new RoomHero(0, "Ива", CharacterClassEnum.Paladin, 55, 55, 5, 0, 10, 0, false, true, []);
        var enemy = new RoomEnemy(0, "Страж", EnemyKind.Guard, 28, 28, 1, 8, 0, false, []);
        return new(1, 1, 1, 0, [hero, hero with { Seat = 1, Class = CharacterClassEnum.Ranger }], [enemy], [], false, false, null);
    }

    [Fact]
    public void BothPartnersBraceOnTheSameFrame()
    {
        var before = Pair();
        var film = new PartyFilm(before, before with
        {
            Events = [new(1, 1, EventKind.Braced, 0, 1, null, SkillId.Basic, false, null)]
        });
        film.Advance(film.Current.Hit / film.Rate);
        Assert.Equal(16, Frames.Sample(film, -1));
        Assert.Equal(16, Frames.Sample(film, -2));
        Assert.Equal(Frames.Wait, Frames.Sample(film, 0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHitReleasesTheSurvivorButTheFallenStayDown(bool fatal)
    {
        var before = Pair();
        var film = new PartyFilm(before, before with
        {
            Heroes = [before.Heroes[0], before.Heroes[1] with { Life = fatal ? 0 : 5 }],
            Events = [new(1, 1, EventKind.EnemyStrike, 0, fatal ? 55 : 50, null, SkillId.Basic, false, null, Move.Strike)]
        });
        List<int> sequence = [];
        float hit = film.Current.Hit;
        foreach (float t in new[] { .02f, .07f, .13f, .18f, .23f, .33f, .48f })
        {
            film.Advance((hit + t - film.Time) / film.Rate);
            Assert.Equal(Frames.Ready, Frames.Sample(film, -1));
            sequence.Add(Frames.Sample(film, -2));
        }
        Assert.Equal(fatal ? new[] { 18, 20, 21, 22, 23, 24, 24 } : [17, 18, 19, 19, 17, 15, 15], sequence);
    }
}
