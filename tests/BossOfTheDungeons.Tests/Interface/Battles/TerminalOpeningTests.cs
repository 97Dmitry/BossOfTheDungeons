using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class TerminalOpeningTests
{
    [Fact]
    public void TheFirstEnemyStrikePlaysOnceEvenInAnOrdinaryHall()
    {
        var run = Enumerable.Range(1, 64).Select(seed => Campaign.Start("Свеча", CharacterClassEnum.Warrior, seed))
            .First(c => c.Scout(Route.Shelter).Enemies[0].Kind == EnemyKind.Hound);
        var terminal = new OpeningTerminal();
        var session = new Session(run, new Menu(terminal), () => { });
        Assert.True(session.Play(new Decision.Enter(Route.Shelter)));
        var battle = Assert.IsType<Battle>(run.Battle);
        var hit = Assert.Single(battle.OpeningEvents, e => e.Kind == EventKind.EnemyStrike);
        Assert.False(new BattleScreen(session).Open());
        var first = terminal.Pages[0];
        Assert.True(first.PlayImpact);
        Assert.NotNull(first.Reel);
        Assert.Equal(BattleReel.Action.Counter, first.Reel[0].Kind);
        Assert.Equal(hit.Amount, first.Reel[0].Amount);
        Assert.False(terminal.Pages[1].PlayImpact);

        Assert.False(new BattleScreen(session).Open());
        Assert.False(new BattleScreen(new Session(run, new Menu(terminal), () => { })).Open());
        Assert.All(terminal.Pages.Skip(1), page => Assert.False(page.PlayImpact));
        Assert.Same(battle, run.Battle);
        Assert.Single(run.History);
    }

    [Fact]
    public void AHeroFelledOnEntryAppearsUntilTheBlowLandsButAnEarlierCasualtyStaysHidden()
    {
        var camp = new RoomView(Guid.NewGuid(), 1, 1, 1, 0, [], []);
        var hero = new RoomHero(0, "Ива", CharacterClassEnum.Mage, 0, 60, 6, 0, 8, 0, false, true, []);
        var kind = EnemyKind.Astronomer;
        var boss = new RoomEnemy(0, Bestiary.Get(kind).Name, kind, 100, 100, 1, 10, 0, false, []);
        var hit = new RoomEvent(1, 0, EventKind.EnemyStrike, 0, 8, null, SkillId.Basic, false, null, Move.Eclipse);
        var field = new RoomBattle(27, 1, 100, 2, [hero, hero with { Seat = 1, Name = "Лис" },
            hero with { Seat = 2, Name = "Свет", Life = 40 }], [boss], [hit], true, true, District.Observatory);
        var reel = BattleReel.Room(camp, camp with { Revision = 2, Sequence = 2, Battle = field });
        Assert.NotNull(reel);
        Assert.Equal(3, reel.Count);
        Assert.Equal(BattleReel.Action.Arrival, reel[0].Kind);
        Assert.Equal(BattleReel.Action.Counter, reel[1].Kind);
        Assert.Equal((BattleReel.Action.Fall, 0), (reel[2].Kind, reel[2].Seat));
        for (int i = 0; i <= reel.Count; i++)
        {
            Assert.Equal(i < reel.Count, reel.HeroVisible(0, i));
            Assert.False(reel.HeroVisible(1, i));
            Assert.True(reel.HeroVisible(2, i));
        }
    }

    [Fact]
    public void TheSurvivorKeepsItsLabelAndSelectionUntilTheOtherOpponentFalls()
    {
        var hero = Hero();
        var before = Fight(hero, Foe(EnemyKind.Hound, 1), Foe(EnemyKind.Guard));
        var command = Command.Attack(SkillId.Basic, 0);
        var result = Play(hero, before, command);
        var turn = new PlayedTurn(before, command, result);
        var page = new BattleView(hero, result.Next, 17, 0, turn).Build();
        Assert.NotNull(page.Reel);
        int fall = Enumerable.Range(0, page.Reel.Count).First(i => page.Reel[i].Kind == BattleReel.Action.Fall);
        var showing = page with { PlayImpact = true, Segment = fall };
        string[] Draw(int phase) => Layout.Render(showing, 0, 0, 80, 24, false, phase: phase).Text.Split('\n');
        var moving = Draw(4);
        const string target = "▸ Ржавый страж";
        string labels = Assert.Single(moving, row => row.Contains(target));
        Assert.Contains("Костяной пёс", labels[26..52]);
        Assert.Contains(target, labels[52..]);
        Assert.Contains(moving, row => row[26..52].Contains("пал"));
        string settled = Assert.Single(Draw(0), row => row.Contains(target));
        Assert.DoesNotContain("Костяной пёс", settled);
        Assert.True(settled.IndexOf(target, StringComparison.Ordinal) < labels.IndexOf(target, StringComparison.Ordinal));
    }

    private sealed class OpeningTerminal : ITerminal
    {
        public List<Page> Pages { get; } = [];

        public Input Read(Page page, int selected, int scroll, bool editing = false)
        {
            Pages.Add(page);
            return new Input(Pages.Count == 1 ? Key.Down : Key.Back);
        }
    }
}
