using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Rendering;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class BossEntranceTests
{
    [Fact]
    public void EveryGuardianHasItsOwnSignAndReturnsToTheExactBattleMark()
    {
        HashSet<string> hints = [];
        HashSet<Microsoft.Xna.Framework.Color> colors = [];
        var hero = Hero(CharacterClassEnum.Mage);
        foreach (var kind in Enum.GetValues<EnemyKind>())
        {
            var enemy = Foe(kind);
            var shot = BossEntrance.From(Opening(hero, enemy), hero.Class);
            if (!enemy.Boss)
            {
                Assert.Null(shot);
                continue;
            }

            Assert.NotNull(shot);
            Assert.True(hints.Add(shot.Hint));
            Assert.True(colors.Add(GateSign.Accent(kind)));
            Assert.Equal(0f, shot.Title);
            Assert.True(shot.Hero(0).Position.X < 0);
            Assert.False(shot.Advance(1.5f));
            Assert.Equal(1f, shot.Title);
            var (boss, close) = shot.Guardian(0);
            Assert.Equal(kind, boss);
            Assert.InRange(close.X + close.Size / 2, 0, Stage.Width);
            Assert.InRange(close.Floor - close.Size, 66, Stage.Height);
            Assert.True(close.Size > BattlePainter.EnemySpot(enemy, 0, 1).Size);
            Assert.Equal((boss, close), shot.Guardian(0));
            Assert.True(shot.Advance(3f));
            Assert.Equal(BossEntrance.Duration, shot.Time);
            Assert.Equal(0f, shot.Title);
            Assert.Equal(BattlePainter.Height, shot.BackdropHeight);
            Assert.Equal((hero.Class, BattlePainter.HeroSpot), shot.Hero(0));
            Assert.Equal((kind, BattlePainter.EnemySpot(enemy, 0, 1)), shot.Guardian(0));
        }
        Assert.Equal(9, hints.Count);
    }

    [Fact]
    public void TheReleaseFrameMatchesTheGateEffectAndResolvesBeforeThePullback()
    {
        var hero = Hero();
        foreach (var kind in Enum.GetValues<EnemyKind>().Where(k => Bestiary.Get(k).Boss))
        {
            var shot = Assert.IsType<BossEntrance>(BossEntrance.From(Opening(hero, Foe(kind)), hero.Class));
            Assert.Equal(0, shot.Frame(0));
            shot.Advance(-shot.Contact(0) - .1f);
            Assert.Equal(1, shot.Frame(0));
            shot.Advance(.11f);
            Assert.True(shot.Contact(0) > 0);
            Assert.Equal(2, shot.Frame(0));
            shot.Advance(.32f);
            Assert.Equal(0, shot.Frame(0));
            shot.Advance(.2f);
            Assert.Equal(-1, shot.Frame(0));
            Assert.Equal(0f, shot.PullBack);
        }
    }

    [Fact]
    public void BothEchoGuardiansEnterTogetherWithoutChangingSlots()
    {
        var hero = Hero();
        var pair = new[] { Foe(EnemyKind.Widow), Foe(EnemyKind.Ringer) };
        var battle = Battle.Begin(hero, new Dungeon(24, Route.Boss, [], pair));
        var shot = Assert.IsType<BossEntrance>(BossEntrance.From(battle, hero.Class));
        Assert.Equal(2, shot.Guardians);
        Assert.Contains("унаследует", shot.Hint);
        Assert.True(shot.Guardian(0).Position.Floor < shot.Guardian(1).Position.Floor);
        shot.Advance(1.7f);
        var left = shot.Guardian(0).Position;
        var right = shot.Guardian(1).Position;
        Assert.True(left.X + left.Size / 2 <= right.X - right.Size / 2);
        Assert.True(right.X + right.Size / 2 <= Stage.Width);
        shot.Advance(2f);
        for (int i = 0; i < 2; i++)
            Assert.Equal((pair[i].Kind, BattlePainter.EnemySpot(pair[i], i, 2)), shot.Guardian(i));
    }

    private static RoomView Enter(RoomView lobby)
    {
        var hero = new RoomHero(0, "Ива", CharacterClassEnum.Mage, 42, 50, 10, 0, 9.5f, 0, false, true, []);
        var kind = EnemyKind.Astronomer;
        var ruler = new RoomEnemy(0, Bestiary.Get(kind).Name, kind, 100, 100, 1, 10, 0, false, []);
        var cast = new RoomEvent(1, 0, EventKind.EnemyMove, 0, 0, null, SkillId.Basic, false, null, Move.Eclipse);
        var strike = cast with { Kind = EventKind.EnemyStrike, Amount = 8 };
        return lobby with
        {
            Revision = lobby.Revision + 1,
            Sequence = lobby.Sequence + 1,
            Battle = new RoomBattle(27, 1, 100, 0, [hero, hero with { Seat = 1, Name = "Лис" }], [ruler],
                [cast, strike], true, true, District.Observatory)
        };
    }

    [Fact]
    public void PartyIntroductionPromisesInheritanceOnlyAtTheEchoGates()
    {
        var lobby = new RoomView(Guid.NewGuid(), 1, 9, 14, 0, [], []);
        var room = Enter(lobby).Battle!;
        RoomEnemy Guardian(int index, EnemyKind kind) =>
            room.Enemies[0] with { Index = index, Kind = kind, Name = Bestiary.Get(kind).Name };
        var pair = room with
        {
            Depth = 24,
            Atlas = false,
            Trial = false,
            District = null,
            Events = [],
            Enemies = [Guardian(0, EnemyKind.Keeper), Guardian(1, EnemyKind.Widow)]
        };
        var film = new PartyFilm(null, pair);
        Assert.Contains("унаследует", BossEntrance.From(pair, film)!.Hint);
        var workshop = BossEntrance.From(pair, film, "Сторожка")!;
        Assert.DoesNotContain("унаследует", workshop.Hint);
        Assert.Contains("Срыв", workshop.Hint);
    }

    [Fact]
    public void SignalsDoNotRestartTheRevealOrConsumeTheFirstEnemyTurn()
    {
        var lobby = new RoomView(Guid.NewGuid(), 1, 9, 14, 0, [], []);
        var view = Enter(lobby);
        var motion = new PartyMotion();
        var heard = new List<Cue>();
        var track = new FeedbackTrack(heard.Add);
        motion.Update(lobby, 0, false, track);
        motion.Update(view, 0, false, track);
        var shot = Assert.IsType<BossEntrance>(motion.Entrance);
        var film = Assert.IsType<PartyFilm>(motion.Film);
        Assert.Equal(Atlas.Describe(District.Observatory).Name.ToUpperInvariant(), shot.Location);
        Assert.Equal([Cue.Gate], heard);
        var mark = view with
        {
            Sequence = view.Sequence + 1,
            Battle = view.Battle! with { Signals = [new RoomSignal(1, 0, true)] }
        };
        motion.Update(mark, 1.5f, false, track);
        Assert.Same(shot, motion.Entrance);
        Assert.Equal(1.5f, shot.Time);
        Assert.Equal(0f, film.Time);
        motion.Update(mark, 1.5f, false, track);
        Assert.Null(motion.Entrance);
        Assert.Equal(RoomPainter.Height, shot.BackdropHeight);
        Assert.Equal(PartyFilm.EnemySpot(0, 1), shot.Guardian(0).Position);
        Assert.Equal(PartyFilm.HeroSpot(1, 2), shot.Hero(1).Position);
        Assert.Same(film, motion.Film);
        Assert.Equal(Move.Eclipse, film.Current.Move);
        Assert.Equal(0f, film.Time);
        motion.Update(mark, .1f, false, track);
        Assert.True(film.Time > 0);
        Assert.Equal([Cue.Gate], heard);
    }

    [Fact]
    public void TheFirstStrikeHasNotLandedDuringTheReveal()
    {
        var lobby = new RoomView(Guid.NewGuid(), 1, 9, 14, 0, [], []);
        var view = Enter(lobby);
        var battle = view.Battle!;
        // Only the first hero was struck on entry. The second fell in an
        // earlier room and must stay off stage.
        var fallen = battle with
        {
            ActiveSeat = 2,
            Heroes = [battle.Heroes[0] with { Life = 0 }, battle.Heroes[1] with { Life = 0 },
                battle.Heroes[0] with { Seat = 2, Name = "Луна" }]
        };
        var film = new PartyFilm(null, fallen);
        var shot = Assert.IsType<BossEntrance>(BossEntrance.From(fallen, film));
        Assert.Equal(2, shot.Heroes);
        shot.Advance(BossEntrance.Duration);
        Assert.Equal(PartyFilm.HeroSpot(0, 3), shot.Hero(0).Position);
        Assert.Equal(PartyFilm.HeroSpot(2, 3), shot.Hero(1).Position);
        Assert.Equal(0f, film.Time);
    }

    [Fact]
    public void ARevealIsDisposableAndNeverRestartsOnRestoreOrHandoff()
    {
        var lobby = new RoomView(Guid.NewGuid(), 1, 9, 14, 0, [], []);
        var view = Enter(lobby);
        var motion = new PartyMotion();
        motion.Update(view, 0, false);
        Assert.Null(motion.Entrance);

        foreach (var next in new[] { view with { Revision = 14 }, view with { Generation = 2 },
                     view with { Attempt = Guid.NewGuid() } })
        {
            motion.Update(null, 0, false);
            motion.Update(lobby, 0, false);
            motion.Update(next, 0, false);
            Assert.Null(motion.Entrance);
        }
        motion.Update(null, 0, false);
        motion.Update(lobby, 0, false);
        motion.Update(view, 0, true);
        motion.Update(view, .1f, false);
        Assert.Null(motion.Entrance);
        Assert.Null(motion.Film);

        motion.Update(null, 0, false);
        motion.Update(lobby, 0, false);
        motion.Update(view, 0, false);
        Assert.NotNull(motion.Entrance);
        motion.Skip();
        motion.Update(view, .1f, false);
        Assert.Null(motion.Entrance);
        Assert.Null(motion.Film);

        motion.Update(null, 0, false);
        motion.Update(lobby, 0, false);
        motion.Update(view, 0, false);
        Assert.NotNull(motion.Entrance);
        motion.Update(view with { Revision = view.Revision + 1 }, .1f, false);
        Assert.Null(motion.Entrance);
    }
}
