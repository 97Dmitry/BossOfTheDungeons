using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class TerminalMotionTests
{
    [Fact]
    public void EveryFighterHasASeparateContactPoseThatFitsOneLane()
    {
        static string Outline(Sprite pose)
        {
            Assert.InRange(pose.Width, 1, 15);
            Assert.InRange(pose.Height, 1, 7);
            var screen = new Canvas(15, 7, false);
            pose.Paint(screen, 7, 6, Tone.Teal, Tone.Gold);
            return screen.Encode(false, false, false);
        }

        var poses = new HashSet<string>();
        foreach (var hero in Enum.GetValues<CharacterClassEnum>())
        {
            string windup = Outline(BattlePoses.Attack(hero, 1));
            string contact = Outline(BattlePoses.Attack(hero, 4));
            Assert.True(poses.Add(windup), hero.ToString());
            Assert.True(poses.Add(contact), hero.ToString());
            Assert.NotEqual(Outline(Sprites.Hero(hero)), contact);
            Assert.Same(Sprites.Hero(hero), BattlePoses.Attack(hero, BattleImpact.Frames));
        }
        foreach (var enemy in Enum.GetValues<EnemyKind>())
        {
            string contact = Outline(BattlePoses.Counter(enemy, 4));
            Assert.True(poses.Add(contact), enemy.ToString());
            Assert.NotEqual(Outline(Sprites.Monster(enemy)), contact);
            Assert.Same(Sprites.Monster(enemy), BattlePoses.Counter(enemy, BattleImpact.Frames));
        }
    }

    [Fact]
    public void ThreeClawMarksFollowTheCommittedBearCounterAndLeaveTheControlsAlone()
    {
        var hero = Hero();
        var before = Fight(hero, Foe(EnemyKind.Bear));
        before.Enemies[0].Readiness = Initiative.Threshold / 3;
        var command = Command.Attack(SkillId.Basic);
        var result = Play(hero, before, command);
        var turn = new PlayedTurn(before, command, result);
        var page = new BattleView(hero, result.Next, 17, 0, turn).Build();
        Assert.NotNull(page.Reel);
        Assert.Equal(BattleReel.Action.Strike, page.Reel[0].Kind);
        Assert.Equal(BattleReel.Action.Counter, page.Reel[1].Kind);
        var active = page with { PlayImpact = true, Segment = 1 };
        string[] Draw(Page p, int phase) => Layout.Render(p, 0, 0, 80, 24, false, phase: phase).Text.Split('\n');
        var still = Draw(page, 0);
        var swipe = Draw(active, 4);
        Assert.Contains($"−{page.Reel[1].Amount}", string.Join('\n', swipe));
        Assert.True(swipe[6..13].Count(row => row[..39].Count(c => c == '╱') == 3) >= 3);
        Assert.Equal(still[..6], swipe[..6]);
        Assert.Equal(still[13..], swipe[13..]);
        Assert.Equal(still, Draw(active, BattleImpact.Frame(BattleImpact.Duration)));
        Assert.Equal(still, Draw(active with { Segment = page.Reel.Count }, 4));
        Assert.Null(new BattleView(hero, result.Next, 17, 0, turn, review: true).Build().Reel);
    }

    [Fact]
    public void GuardianEntranceOpensTheGatesWithoutMovingTheCommandList()
    {
        var hero = Hero(CharacterClassEnum.Paladin);
        var battle = Fight(hero, Foe(EnemyKind.Keeper));
        var page = new BattleView(hero, battle, 17, 0).Build() with { PlayImpact = true };
        Assert.NotNull(page.Reel);
        Assert.Equal(BattleReel.Action.Arrival, page.Reel[0].Kind);
        string[] Draw(int phase) => Layout.Render(page, 0, 0, 80, 24, false, phase: phase).Text.Split('\n');
        Assert.Contains('║', Draw(1)[7]);
        Assert.NotEqual(Draw(1)[7], Draw(4)[7]);
        Assert.Equal(Draw(1)[13..], Draw(7)[13..]);
        Assert.DoesNotContain('║', Draw(7)[7]);
        Assert.Equal(Layout.Render(page, 0, 0, 42, 16, false), Layout.Render(page, 0, 0, 42, 16, false, phase: 2));
    }

    [Fact]
    public void FinishingBlowShowsTheFallenEnemyBeforeTheRewardMenu()
    {
        var hero = Hero(CharacterClassEnum.Mage);
        var before = Fight(hero, Foe(EnemyKind.Guard, 8));
        var command = Command.Attack(SkillId.FireBall);
        var result = Play(hero, before, command);
        var reel = BattleReel.Solo(hero.Class, result.Next, new PlayedTurn(before, command, result));
        Assert.NotNull(reel);
        Assert.True(reel.Ending);
        Assert.Equal(BattleReel.Action.Fall, reel[reel.Count - 1].Kind);
        var page = new Page("Трофеи", [new("Забрать")], _ => []) { Reel = reel, Segment = reel.Count - 1, PlayImpact = true };
        string Draw(int w, int h, int phase) => Layout.Render(page, 0, 0, w, h, false, phase: phase).Text;
        Assert.Contains($"Побеждён · {before.Enemies[0].Name}", Draw(120, 36, 4));
        Assert.DoesNotContain("Забрать", Draw(120, 36, 4));
        Assert.Contains("Забрать", Draw(120, 36, 0));
        Assert.Equal(Draw(42, 16, 0), Draw(42, 16, 4));
    }

    [Fact]
    public void RoomUsesOnlyConsecutivePublicEventsAndTheReportedSeat()
    {
        RoomHero Member(int seat) => new(seat, $"Свеча {seat + 1}", CharacterClassEnum.Ranger,
            80, 100, 4, 0, 8, 0, false, true, []);
        RoomEnemy enemy = new(0, Bestiary.Get(EnemyKind.Chimera).Name, EnemyKind.Chimera, 80, 110, 1, 8, 0, false, []);
        var field = new RoomBattle(1, 1, 1, 0, [Member(0), Member(1)], [enemy], [], false, false, null);
        var start = new RoomView(Guid.NewGuid(), 1, 1, 5, 0, [], [new("wait", "Ожидание")], Battle: field);
        RoomEvent hit = new(2, 1, EventKind.EnemyStrike, 0, 9, null, SkillId.Basic, false, null, Move.Burn);
        var next = start with
        {
            Sequence = 6,
            Revision = 2,
            Battle = field with { Events = [hit], Heroes = [Member(0), Member(1) with { Life = 71 }] }
        };
        var reel = BattleReel.Room(start, next);
        Assert.NotNull(reel);
        Assert.Equal(1, reel[0].Seat);
        Assert.Equal(Move.Burn, reel[0].Move);
        var page = PartyTerminal.PageFor(next, null, null) with { PlayImpact = true, Reel = reel };
        string frame = Layout.Render(page, 0, 0, 120, 36, false, phase: 4).Text;
        string damage = Assert.Single(frame.Split('\n'), row => row.Contains("−9"));
        Assert.InRange(damage.IndexOf("−9", StringComparison.Ordinal), 39, 78);
        Assert.Contains("Ожидание", frame);
        Assert.Null(BattleReel.Room(null, next));
        Assert.Null(BattleReel.Room(next, next));
        Assert.Null(BattleReel.Room(start, next with { Generation = 2 }));
        Assert.Null(BattleReel.Room(start, next with { Seat = 1 }));
        Assert.Null(BattleReel.Room(start, next with { Revision = 3 }));
        Assert.Null(BattleReel.Room(start, next with { Battle = field with { Events = [hit with { Seat = 99 }] } }));
        Assert.Null(BattleReel.Room(start, next with { Battle = field with { Events = [hit with { Subject = -1 }] } }));
        Assert.NotNull(BattleReel.Room(start, next with { Battle = null, FinalBattle = next.Battle }));
    }

    [Fact]
    public void SelectedPortraitAnimatesOnlyWhenTheTerminalCanShowIt()
    {
        var page = TitleScreen.Classes(37);
        Assert.True(page.Animated);
        Frame Draw(bool color, int phase, bool ascii = false) =>
            Layout.Render(page, 0, 0, 120, 36, color, ascii: ascii, phase: phase);
        Assert.NotEqual(Draw(true, 0), Draw(true, 3));
        Assert.Equal(Draw(false, 0), Draw(false, 3));
        Assert.Equal(Draw(true, 0, true), Draw(true, 3, true));
    }
}
