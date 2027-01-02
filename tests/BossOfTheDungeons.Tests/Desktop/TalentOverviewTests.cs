using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class TalentOverviewTests
{
    private static Journey InCamp(CampaignSession session, params Talent[] learned)
    {
        var game = new Journey(session, 37);
        game.Confirm();
        if (learned.Length > 1) game.Run!.Hero.GainExperience(1000);
        foreach (var id in learned) Assert.True(game.Run!.Play(new Decision.Learn(id)));
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == "Таланты"));
        game.Confirm();
        return game;
    }

    private static MouseState Mouse(Point point, bool down = false, int wheel = 0) =>
        new(point.X, point.Y, wheel, down ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);

    [Fact]
    public void TheFilterShowsReachableNodesForTheNextLevelWithoutSpendingAnyPoints()
    {
        using var session = CampaignSession.Open();
        var game = InCamp(session, Talent.Might);
        var input = new Controls();
        var size = Stage.Fit(1280, 720);
        input.Read(game, size, new KeyboardState(Keys.V), default, true);
        var results = Assert.IsType<TalentFilter>(game.Filter);
        Assert.Equal(0, game.Run!.Hero.Points);
        var ids = results.Matches.Select(i => Assert.IsType<Decision.Learn>(game.Choices[i].Order).Talent);
        Assert.Contains(Talent.Edge, ids);
        Assert.DoesNotContain(Talent.Might, ids);
        Assert.DoesNotContain(Talent.Crusher, ids);
        input.Read(game, size, new KeyboardState(Keys.Escape), default, true);
        Assert.Equal(new Decision.Learn(Talent.Might), game.Choices[game.Selected].Order);
        Assert.Single(game.Run.History);
    }

    [Fact]
    public void TheFullChartContainsADistinctHitTargetForEveryTalentAndEveryClass()
    {
        var map = new TalentOverview(0, Character.Create("Рада", CharacterClassEnum.Mage));
        var hits = new HashSet<Point>();
        foreach (var area in Talents.Areas)
        {
            var title = map.Heading(area).Center;
            Assert.Equal(Talents.Start(area.Class).Root, map.Hit(title));
            foreach (var branch in area.Branches)
            {
                Assert.Equal(branch.Root, map.Hit(map.Caption(branch).Center));
                foreach (var id in branch.Nodes)
                {
                    var screen = map.Position(id).ToPoint();
                    Assert.True(hits.Add(screen));
                    Assert.Equal(id, map.Hit(screen));
                }
            }
        }
        Assert.Equal(432, hits.Count);
    }

    [Fact]
    public void EveryNumberedMarkerSelectsTheJunctionWithoutCoveringAnotherTalent()
    {
        var map = new TalentOverview(0, Character.Create("Рада", CharacterClassEnum.Mage));
        foreach (var current in Talents.Branches)
            foreach (var link in Talents.Neighbours(current))
            {
                Assert.Equal(link.Junction, map.Hit(map.Marker(link), current));
                foreach (var id in link.Nodes)
                    Assert.Equal(id, map.Hit(map.Position(id).ToPoint(), current));
            }
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void TheWheelHoldsThePointUnderTheCursorAndADragCannotSelectAnotherBranch(int width, int height)
    {
        using var session = CampaignSession.Open();
        var game = InCamp(session);
        var old = game.Selected;
        var input = new Controls();
        var screen = Stage.Fit(width, height);
        void Read(MouseState mouse, bool active = true) => input.Read(game, screen, default, mouse, active);
        input.Read(game, screen, new KeyboardState(Keys.Tab), default, true);
        var map = Assert.IsType<TalentOverview>(game.TalentChart);
        var start = new Point(width / 3, height / 2);
        var anchor = Stage.Map(screen, start)!.Value;
        var before = map.WorldAt(anchor);
        Read(Mouse(start, wheel: 120));
        Assert.True(map.Scale > 1);
        Assert.InRange(Vector2.Distance(before, map.WorldAt(anchor)), 0, .001f);
        Read(Mouse(start, true, 120));
        var end = new Point(start.X + 73, start.Y - 36);
        Read(Mouse(end, true, 120));
        Read(Mouse(end, wheel: 120));
        Assert.InRange(Vector2.Distance(before, map.WorldAt(Stage.Map(screen, end)!.Value)), 0, .001f);
        Assert.Equal(old, game.Selected);
        var after = map.WorldAt(anchor);
        Read(Mouse(start, true, 120));
        Read(Mouse(end, true, 120), active: false);
        Read(Mouse(end, true, 120));
        Read(Mouse(end, wheel: 120));
        Assert.Equal(after, map.WorldAt(anchor));
        Assert.Empty(game.Run!.History);
    }

    [Fact]
    public void PickingANodeOnTheOverviewOpensItsDetailBeforeAnyPurchase()
    {
        using var session = CampaignSession.Open();
        var game = InCamp(session);
        var input = new Controls();
        var screen = Stage.Fit(1440, 810);
        input.Read(game, screen, new KeyboardState(Keys.O), default, true);
        var point = game.TalentChart!.Position(Talent.Spark).ToPoint();
        input.Read(game, screen, default, Mouse(point, true), true);
        input.Read(game, screen, default, Mouse(point), true);
        Assert.Equal(new Decision.Learn(Talent.Spark), game.Choices[game.Selected].Order);
        input.Read(game, screen, new KeyboardState(Keys.Enter), default, true);
        Assert.Null(game.TalentChart);
        Assert.Equal(Screen.Talents, game.Screen);
        Assert.Empty(game.Run!.History);
        input.Read(game, screen, default, default, true);
        input.Read(game, screen, new KeyboardState(Keys.Enter), default, true);
        Assert.True(game.Run.Hero.Has(Talent.Spark));
    }

    [Fact]
    public void TheControllerCanVisitEveryAreaAndFollowACrossingWithoutLearningAnything()
    {
        using var session = CampaignSession.Open();
        var game = InCamp(session);
        var input = new Controls();
        void Press(Buttons buttons)
        {
            void Read(Buttons key) => input.Read(game, Stage.Fit(1440, 810), default, default, true,
                new GamePadState(Vector2.Zero, Vector2.Zero, 0, 0, key));
            Read(0);
            Read(buttons);
        }
        var original = game.Selected;
        Press(Buttons.LeftShoulder);
        var visited = new HashSet<TalentArea>();
        for (int i = 0; i < 8; i++)
        {
            var area = Talents.AreaOf(Talents.Branches[game.BranchIndex]);
            Assert.True(visited.Add(area));
            Assert.Equal(Talents.Start(area.Class).Root, Talents.Branches[game.BranchIndex].Root);
            Press(Buttons.Y);
        }
        var links = Talents.Neighbours(Talents.Branches[game.BranchIndex]);
        for (int i = 0; i < links.Length - 2; i++) Press(Buttons.DPadUp);
        Press(Buttons.A);
        Assert.Equal(links[2], Talents.Branches[game.BranchIndex]);
        Assert.NotNull(game.TalentChart);
        Press(Buttons.B);
        Assert.Equal(original, game.Selected);
        Assert.Null(game.TalentChart);
        Assert.Empty(game.Run!.History);
    }

    [Fact]
    public void TheThirdLinkFromBleedingReachesPoisonAndKeepsTheSkippedRootUnpaid()
    {
        using var session = CampaignSession.Open();
        var game = InCamp(session, Talent.Barb, Talent.SaltWound, Talent.RedFangs, Talent.PowderKeg);
        int before = game.Run!.Hero.Points;
        var input = new Controls();
        var screen = Stage.Fit(1440, 810);
        game.Select(game.Choices.ToList().FindIndex(c => c.Order == new Decision.Learn(Talent.PowderKeg)));
        input.Read(game, screen, default, Mouse(TalentMap.Crossings.Center, true), true);
        Assert.Equal(2, game.TalentChart!.Link);
        input.Read(game, screen, default, default, true);
        input.Read(game, screen, default, Mouse(TalentChartPainter.Link(2).Center, true), true);
        Assert.Equal(new Decision.Learn(Talent.Spores), game.Choices[game.Selected].Order);
        Assert.Null(game.Choices[game.Selected].Blocked);
        game.Confirm();
        Assert.Equal(before, game.Run.Hero.Points);
        game.Confirm();
        Assert.True(game.Run.Hero.Has(Talent.Spores));
        Assert.False(game.Run.Hero.Has(Talent.VenomSac));
        Assert.Equal(before - 1, game.Run.Hero.Points);
    }

    [Fact]
    public void TheFilterRevealsDistantResultsAtTheSelectedZoomAndCancelKeepsThePreviousRegion()
    {
        using var session = CampaignSession.Open();
        var game = InCamp(session);
        game.OpenTalentChart();
        var chart = game.TalentChart!;
        var start = chart.Position(Talent.Might).ToPoint();
        chart.Zoom(1, start);
        chart.Zoom(1, start);
        chart.Zoom(1, start);
        Assert.False(TalentOverview.Bounds.Contains(chart.Position(Talent.Decree).ToPoint()));
        var zoom = chart.Scale;
        game.BeginTalentSearch();
        var query = Talents.Describe(Talent.Decree).Name;
        game.Filter!.Update(game, query, query + "│", 0, toggle: true);
        game.Confirm();
        Assert.Null(game.Filter);
        Assert.Equal(new Decision.Learn(Talent.Decree), game.Choices[game.Selected].Order);
        Assert.True(TalentOverview.Bounds.Contains(chart.Position(Talent.Decree).ToPoint()));
        var position = chart.Position(Talent.Decree);
        game.BeginTalentSearch();
        game.Filter!.Update(game, "Метеор", "Метеор│", 0);
        game.Back();
        Assert.Equal(position, chart.Position(Talent.Decree));
        Assert.Equal(zoom, chart.Scale);
        Assert.Equal(new Decision.Learn(Talent.Decree), game.Choices[game.Selected].Order);
        Assert.Empty(game.Run!.History);
    }
}
