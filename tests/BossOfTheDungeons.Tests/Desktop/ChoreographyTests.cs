using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Rendering;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Desktop;

public class ChoreographyTests
{
    [Fact]
    public void TheWarriorPassesTheOtherFoesPlantsAtSlotThreeThenWithdrawsBeforeTheCounter()
    {
        var before = Fight(Hero(), Foe(EnemyKind.Guard), Foe(EnemyKind.Bear), Foe(EnemyKind.Hound));
        BattleEvent[] events = [
            new(EventKind.Strike, 2, 34),
            new(EventKind.EnemyMove, 2, -1, ExecutedMove: Move.Bleed),
            new(EventKind.EnemyStrike, 2, 12)];
        var film = new TurnFilm(new(before, Command.Attack(SkillId.SteelStrike, 2), new(before, events)), CharacterClassEnum.Warrior);
        var sword = film.Actions[0];
        var dog = film.Actions[1];
        Assert.Equal(AttackStyle.Overhead, sword.Style);
        Assert.Equal(AttackStyle.Bite, dog.Style);
        Assert.Equal(TurnFilm.Hero, dog.Target);
        Assert.True(dog.Start >= sword.End);
        Assert.Equal(2, sword.Target);
        Assert.True(sword.Steps >= 3);
        var home = film.Actor(-1).Home;
        var target = film.Actor(2).Home;
        Assert.Equal(home, sword.Position(0));
        Assert.Equal(home, sword.Position(sword.End));
        Assert.InRange(target.X - sword.Position(sword.Hit).X, 155, 227);
        Assert.True(sword.Position(sword.Hit).X > film.Actor(1).Home.X);
        Assert.Equal(sword.Position(sword.Arrival), sword.Position(sword.Departure));
        Assert.True(sword.Sample(sword.Hit - sword.Flight).Swing < 0);
        Assert.True(sword.Sample(sword.Hit).Swing > 0);
        Assert.True(dog.Position(dog.Hit).X < film.Actor(0).Home.X);
        Assert.Equal(target, dog.Position(dog.End));
        var cues = new List<Cue>();
        var track = new FeedbackTrack(cues.Add);
        track.Play(film, false);
        float previous = 0;
        for (int step = 1; step <= sword.Steps; step++)
        {
            float at = sword.Plant(step, false);
            Assert.InRange(sword.Approach(at), (float)step / sword.Steps - .001f, (float)step / sword.Steps + .001f);
            track.Advance(at - previous);
            previous = at;
            Assert.Null(track.Caption);
        }
        Assert.Equal(sword.Steps, cues.Count);
        Assert.All(cues, cue => Assert.Equal(Cue.Step, cue));
        film.Advance(sword.Hit + .05f);
        track.Advance(film.Time - previous);
        Assert.Equal(Cue.Hit, cues[^1]);
        Assert.True(film.Sample(2).Recoil > 0);
        Assert.Equal(0, film.Sample(1).Recoil);
        Assert.InRange(film.Position(0).Floor, home.Floor - 8, home.Floor);
        Assert.Equal(film.Position(2), target);
        film.Advance(dog.Hit - film.Time + .05f);
        Assert.True(film.Sample(-1).Recoil > 0);
        Assert.Equal(home, film.Position(-1));
    }

    [Fact]
    public void ReflectedDamageStopsTheAttackerAndCancelsTheReturnSteps()
    {
        var before = Fight(Hero(), Foe(EnemyKind.Hound), Foe(EnemyKind.Bear));
        BattleEvent[] events = [
            new(EventKind.Guard),
            new(EventKind.EnemyMove, 0, -1, ExecutedMove: Move.Bleed),
            new(EventKind.EnemyStrike, 0, 3), new(EventKind.Reflection, 0, 9), new(EventKind.Death, 0),
            new(EventKind.EnemyMove, 1, -1, ExecutedMove: Move.Slam)];
        var film = new TurnFilm(new(before, Command.Guard, new(before, events)), CharacterClassEnum.Warrior);
        var dog = film.Actions[1];
        var impact = dog.Position(dog.Hit);
        Assert.NotEqual(film.Actor(0).Home, impact);
        film.Advance(dog.Departure + .07f);
        Assert.True(film.Sample(0).Death > 0);
        Assert.Equal(impact, film.Position(0));
        film.Advance(dog.End - film.Time + .05f);
        Assert.Equal(impact, film.Position(0));

        var heard = new List<Cue>();
        var track = new FeedbackTrack(heard.Add);
        track.Play(film, false);
        for (float t = 0; t < dog.End; t += 1f / 60) track.Advance(1f / 60);
        Assert.Equal(dog.Steps, heard.Count(c => c == Cue.Step));
    }

    [Theory]
    [InlineData(CharacterClassEnum.Mage, SkillId.Needles)]
    [InlineData(CharacterClassEnum.Ranger, SkillId.Pin)]
    public void EachProjectileLeavesOnItsOwnReleasePose(CharacterClassEnum hero, SkillId skill)
    {
        var home = BattlePainter.HeroSpot;
        var target = new Spot(1285, 544, 267);
        var clip = ActionClip.Player(-1, 2, hero, skill, ActionKind.Attack, .37f, home, target, 3);
        for (int i = 0; i < 3; i++)
        {
            float release = clip.Contact(i, target) - clip.Flight;
            Assert.True(clip.Sample(release - .09f).Reach < .5f);
            Assert.InRange(clip.Sample(release).Reach, .99f, 1.01f);
            Assert.Equal(home, clip.Position(release));
        }
    }

    [Fact]
    public void AnEarlyKillOnTheSecondTargetDoesNotBuryTheLastBlowOfTheFirstCombo()
    {
        var before = Fight(Hero(), Foe(EnemyKind.Guard), Foe(EnemyKind.Bear));
        BattleEvent[] events = [
            new(EventKind.Strike, 0, 8), new(EventKind.Strike, 0, 9), new(EventKind.Strike, 1, 3),
            new(EventKind.Death, 0), new(EventKind.Explosion, 1, 6), new(EventKind.Death, 1)];
        var film = new TurnFilm(new(before, Command.Attack(SkillId.DoubleStrike), new(before, events)), CharacterClassEnum.Shadow);
        var clip = Assert.Single(film.Actions);
        Assert.Equal(2, clip.Hits);
        var blows = film.Marks.Where(m => m.Event.Kind == EventKind.Strike).ToArray();
        Assert.Equal([0, 1, 0], blows.Select(m => m.Target));
        Assert.Equal([0, 0, 1], blows.Select(m => m.Hit));
        Assert.All(blows, hit => Assert.Equal(clip.Position(clip.Hit), clip.Position(hit.At)));
        Assert.True(clip.Sample(blows[0].At).Swing * clip.Sample(blows[2].At).Swing < 0);
        Assert.All(film.Marks.Where(m => m.Event.Kind is EventKind.Death or EventKind.Explosion),
            m => Assert.True(m.At >= blows[2].At));
        var heard = new List<Cue>();
        new FeedbackTrack(heard.Add).Play(film, true);
        Assert.DoesNotContain(Cue.Step, heard);
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior, SkillId.SteelStrike, nameof(AttackStyle.Overhead))]
    [InlineData(CharacterClassEnum.Shadow, SkillId.Harvest, nameof(AttackStyle.Overhead))]
    [InlineData(CharacterClassEnum.Mage, SkillId.Basic, nameof(AttackStyle.Spell))]
    [InlineData(CharacterClassEnum.ShadowMage, SkillId.Hex, nameof(AttackStyle.Spell))]
    [InlineData(CharacterClassEnum.Rogue, SkillId.Hook, nameof(AttackStyle.Hook))]
    [InlineData(CharacterClassEnum.Thief, SkillId.Filch, nameof(AttackStyle.Thrust))]
    [InlineData(CharacterClassEnum.Paladin, SkillId.Smite, nameof(AttackStyle.Rush))]
    [InlineData(CharacterClassEnum.Ranger, SkillId.Volley, nameof(AttackStyle.Shot))]
    [InlineData(CharacterClassEnum.Warrior, SkillId.Drain, nameof(AttackStyle.Spell))]
    public void TheAbilityDeterminesWhetherTheActorClosesTheGap(CharacterClassEnum hero, SkillId skill, string style)
    {
        var home = BattlePainter.HeroSpot;
        var clip = ActionClip.Player(-1, 1, hero, skill, ActionKind.Attack, 0, home, new(1243, 544, 285));
        Assert.Equal(style, clip.Style.ToString());
        if (style is nameof(AttackStyle.Shot) or nameof(AttackStyle.Spell))
        {
            Assert.Equal(home, clip.Position(clip.Hit));
            Assert.True(clip.Flight > .3f);
            Assert.Equal(0, clip.Steps);
        }
        else Assert.True(clip.Position(clip.Hit).X > 900);
        Assert.Equal(default, clip.Sample(clip.End));
    }

    [Fact]
    public void EverySkillAndEnemyMoveRecoversWithoutTeleporting()
    {
        var left = BattlePainter.HeroSpot;
        var right = new Spot(1285, 544, 267);
        void Check(ActionClip clip)
        {
            var origin = clip.Actor < 0 ? left : right;
            var previous = origin;
            for (float time = 0; time <= clip.End; time += 1f / 60)
            {
                var spot = clip.Position(time);
                Assert.InRange(Math.Abs(spot.X - previous.X), 0, 44);
                Assert.InRange(spot.Floor, 544, 559);
                Assert.True(float.IsFinite(clip.Sample(time).Lean));
                previous = spot;
            }
            Assert.Equal(origin, clip.Position(clip.End));
            Assert.InRange(clip.Hit, clip.Arrival, clip.Departure);
        }
        foreach (var hero in Enum.GetValues<CharacterClassEnum>())
            foreach (var skill in Enum.GetValues<SkillId>())
                Check(ActionClip.Player(-1, 2, hero, skill, ActionKind.Attack, 0, left, right));
        foreach (var foe in Enum.GetValues<EnemyKind>())
            foreach (var move in Enum.GetValues<Move>())
                Check(ActionClip.Enemy(2, -1, foe, move, 0, right, left));
    }
}
