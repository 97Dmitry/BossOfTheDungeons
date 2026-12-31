using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class BraceAnimationTests
{
    private static RoomBattle Formation()
    {
        var hero = new RoomHero(0, "Ива", CharacterClassEnum.Paladin, 80, 80, 5, 0, 10, 0, false, true, []);
        var foe = new RoomEnemy(0, "Ржавый страж", EnemyKind.Guard, 28, 28, 1, 8, 0, false, []);
        return new(1, 1, 1, 2, [hero, hero with { Seat = 1, Name = "Лист" }, hero with { Seat = 2, Name = "Сова" }],
            [foe, foe with { Index = 1 }], [], false, false, null);
    }

    private static RoomBattle Resolve(RoomBattle battle) => battle with
    {
        ActiveSeat = 0,
        Brace = null,
        Events = [
            new(1, 2, EventKind.Braced, 0, 1, null, SkillId.Basic, false, null),
            new(1, 2, EventKind.Barrier, -1, 9, null, SkillId.Basic, false, 2),
            new(1, 2, EventKind.Barrier, -1, 12, null, SkillId.Basic, false, 2),
            new(1, 0, EventKind.Barrier, -1, 8, null, SkillId.Basic, false, 2),
            new(2, 0, EventKind.EnemyMove, 1, -1, null, SkillId.Basic, false, null, Move.Slam),
            new(2, 0, EventKind.EnemyStrike, 1, 3, null, SkillId.Basic, false, null, Move.Slam)
        ]
    };

    [Fact]
    public void ThePartnerIsASecondDefenderEvenWhenTheSeatMatchesAnEnemySlot()
    {
        var before = Formation();
        var film = new PartyFilm(before, Resolve(before));
        var pair = film.Current;
        Assert.Equal((~2, ~0, Gesture.Brace), (pair.Actor, pair.Target, pair.Gesture));
        Assert.Equal(pair.Target, Assert.Single(film.Marks, m => m.Event.Kind == EventKind.Braced).Target);
        Assert.Equal([(~2, 9), (~2, 12), (~0, 8)], film.Marks.Where(m => m.Event.Kind == EventKind.Barrier)
            .Select(m => (m.Target, m.Event.Amount)).ToArray());
        film.Advance(pair.Hit / film.Rate);
        Assert.True(film.Sample(~2).Crouch > 0);
        Assert.Equal(film.Sample(~2), film.Sample(~0));
        Assert.False(film.InFocus(~1));
        Assert.False(film.InFocus(0));
        Assert.Equal(0, pair.Travel);
        Assert.True(pair.End <= film.Actions[1].Start);
        Assert.Equal((1, ~0), (film.Actions[1].Actor, film.Actions[1].Target));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneCommitMakesOneAudibleBraceEvenWhenSignalsChangeOrMotionIsDisabled(bool still)
    {
        var motion = new PartyMotion();
        var heard = new List<Cue>();
        var feedback = new FeedbackTrack(heard.Add);
        var before = Formation() with { Brace = new(2, 0, 1, 12, 8) };
        var room = new RoomView(Guid.NewGuid(), 1, 1, 1, 0, [], [], Battle: before);
        motion.Update(room, 0, still, feedback);
        Assert.Null(motion.Film);
        Assert.Empty(heard);
        var after = Resolve(before);
        room = room with { Revision = 2, Sequence = 2, Battle = after };
        motion.Update(room, 0, still, feedback);
        var original = motion.Film;
        if (still) Assert.Null(original);
        else Assert.Equal(Gesture.Brace, Assert.IsType<PartyFilm>(original).Current.Gesture);
        room = room with { Sequence = 3, Battle = after with { Signals = [new(0, 1, true)] } };
        motion.Update(room, .42f, still, feedback);
        feedback.Advance(.42f);
        Assert.Same(original, motion.Film);
        Assert.Equal("Щит к щиту · Сова и Ива", feedback.Caption?.Text);
        motion.Skip();
        feedback.Skip();
        motion.Update(room with { Sequence = 4 }, 0, false, feedback);
        feedback.Advance(3);
        Assert.Null(motion.Film);
        Assert.Single(heard, cue => cue == Cue.Block);
    }

    [Fact]
    public void CardClicksOnlySelectOfferedActionsAndCannotAnswerAnOffer()
    {
        var battle = Formation();
        var room = new RoomView(Guid.NewGuid(), 1, 1, 1, 2, [],
            [new("signal:1", "Цель"), new("brace:0", "Щит к щиту"), new("signal:ready", "Готов")], Battle: battle);
        var self = RoomPainter.Card(~2, 3).Center;
        var partner = RoomPainter.Card(~0, 3).Center;
        var foe = RoomPainter.Card(1, 2).Center;
        Assert.Equal(0, RoomPainter.CardChoice(room, foe));
        Assert.Equal(1, RoomPainter.CardChoice(room, partner));
        Assert.Equal(2, RoomPainter.CardChoice(room, self));
        Assert.Equal(-1, RoomPainter.CardChoice(room, RoomPainter.Card(~1, 3).Center));
        room = room with
        {
            Choices = [new("signal:wait", "Снять готовность"), new("signal:clear", "Снять метку")],
            Battle = battle with { Signals = [new(2, 1, true)] }
        };
        Assert.Equal("Готов · В2", RoomPainter.SignalBadge(room.Battle.Signals[0]));
        Assert.Equal(0, RoomPainter.CardChoice(room, self));
        Assert.Equal(1, RoomPainter.CardChoice(room, foe));
        room = room with { Battle = battle with { Brace = new(2, 0, 1, 12, 8) }, Choices = [new("yes-vote", "Да")] };
        Assert.Equal(-1, RoomPainter.CardChoice(room, partner));
    }

    [Fact]
    public void SkippingConsumesEnterAndF8DisablesOngoingMotion()
    {
        using var client = new GameClient(Launch.Parse(["--no-save"])!);
        var controls = new Controls();
        var bounds = new Rectangle(0, 0, Stage.Width, Stage.Height);
        var before = client.Page;
        Assert.Equal(Playback.Skip, controls.Read(client, bounds, new KeyboardState(Keys.Enter), default, true, default, true));
        controls.Read(client, bounds, new KeyboardState(Keys.Enter), default, true, default);
        Assert.Same(before, client.Page);
        Assert.Equal(Playback.Skip, controls.Read(client, bounds, new KeyboardState(Keys.F8), default, true, default, true));
        Assert.True(client.Still);
    }
}
