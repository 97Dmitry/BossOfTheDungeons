using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class CourtyardTests
{
    private static Campaign BeforeWell()
    {
        var run = Campaign.Start("Свеча", CharacterClassEnum.Warrior, 37);
        while (run.Cleared < 2) Clear(run);
        Assert.Equal(new CampCache(6, 2), run.Cache);
        return run;
    }

    private static void Clear(Campaign run)
    {
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        while (run.Battle is { } battle)
            Assert.True(run.Play(new Decision.Act(Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical))));
        Assert.Equal(CampaignState.Camp, run.State);
    }

    [Theory]
    [InlineData((int)CampSite.Forge, (int)Screen.Forge)]
    [InlineData((int)CampSite.Market, (int)Screen.Shop)]
    [InlineData((int)CampSite.Archive, (int)Screen.Review)]
    [InlineData((int)CampSite.Well, (int)Screen.Cache)]
    public void ClickingAResidentWalksToTheServiceWithoutWritingToTheJournal(int site, int screen)
    {
        var run = BeforeWell();
        var history = run.History.ToArray();
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        var input = new Controls();
        var target = CampWalk.Stops.Single(stop => (int)stop.Site == site);
        var p = target.Label.Center;
        var bounds = Stage.Fit(720, 405);
        input.Read(game, bounds, default, new MouseState(p.X / 2, p.Y / 2, 0,
            ButtonState.Pressed, 0, 0, 0, 0), true);
        Assert.Equal(Screen.Camp, game.Screen);
        for (int i = 0; i < 160 && game.Screen == Screen.Camp; i++)
            game.AdvanceCamp(Vector2.Zero, .02f, false);
        Assert.Equal((Screen)screen, game.Screen);
        Assert.Equal(target.Door, game.Courtyard.Position);
        game.Back();
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.Equal(history, run.History);
        Assert.NotNull(run.Cache);
    }

    [Fact]
    public void TheMapPreviewsEachHallAndOpensServicesWithoutEnteringTheHall()
    {
        var run = BeforeWell();
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        var input = new Controls();
        var history = run.History.ToArray();
        var bounds = Stage.Fit(720, 405);
        void Click(int x, int y)
        {
            input.Read(game, bounds, default, new MouseState(x / 2, y / 2, 0,
                ButtonState.Pressed, 0, 0, 0, 0), true);
            input.Read(game, bounds, default, default, true);
        }

        Click(150, 750);
        Assert.True(game.Courtyard.MapOpen);
        foreach (var route in Dungeon.Routes(3))
        {
            var box = CampLayout.Hall((int)route, 3);
            Click(box.Center.X, box.Center.Y);
            var hall = game.Choices[game.Selected].Hall!;
            Assert.Equal(route, hall.Route);
            Assert.Equal(Rewards.Guaranteed(run.Scout(route)), Rewards.Guaranteed(hall));
        }
        Assert.Equal("Ключник в цепях", game.Gate);
        foreach (var (x, expected) in new[] { (800, Screen.Forge), (1040, Screen.Shop), (1280, Screen.Review) })
        {
            Click(x, 570);
            Assert.Equal(expected, game.Screen);
            game.Back();
            Assert.True(game.Courtyard.MapOpen);
        }
        Assert.Equal(history, run.History);
    }

    [Fact]
    public void LeftStickIsContinuousAndDoesNotTriggerMapNavigationOrPayment()
    {
        var run = BeforeWell();
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, run.Seed);
        var input = new Controls();
        var bounds = Stage.Fit(1440, 810);
        void Read(Buttons buttons = 0, float y = 0)
        {
            var pad = new GamePadState(new Vector2(0, y), Vector2.Zero, 0, 0, buttons);
            input.Read(game, bounds, default, default, true, pad);
            game.AdvanceCamp(Controls.Direction(default, pad), .05f, false);
        }
        Read();
        Read(y: -.95f);
        Read(y: -.95f);
        Assert.False(game.Courtyard.MapOpen);
        Assert.Equal(CampSite.Well, game.Courtyard.Nearby(true)?.Site);
        Read(Buttons.A);
        Assert.Equal(Screen.Cache, game.Screen);
        Read(Buttons.B);
        Read(Buttons.Y);
        Assert.True(game.Courtyard.MapOpen);
        Assert.Equal("Y   Карта", input.Hints("M   Карта"));
        Assert.Equal("A   Тайник", input.Hints("E   Тайник"));
        Read(Buttons.X);
        Assert.Equal(Screen.Cache, game.Screen);
        Assert.NotNull(run.Cache);
    }

    [Fact]
    public void MotionCanBeCancelledAndMapNavigationDoesNotSpendGoldOrTime()
    {
        var run = BeforeWell();
        var before = (run.History.Count, run.Hero.Gold, run.ElapsedTicks);
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, run.Seed);
        var input = new Controls();
        var size = Stage.Fit(1440, 810);
        var start = game.Courtyard.Position;
        game.AdvanceCamp(Vector2.UnitX, .04f, false);
        Assert.True(game.Courtyard.Position.X > start.X);
        input.Read(game, size, new KeyboardState(Keys.M), default, true);
        Assert.True(game.Courtyard.MapOpen);
        input.Read(game, size, new KeyboardState(Keys.Escape), default, true);
        Assert.False(game.Courtyard.MapOpen);
        Assert.False(game.Exiting);
        input.Read(game, size, new KeyboardState(Keys.X), default, true);
        Assert.Equal(Screen.Cache, game.Screen);
        game.Confirm();
        Assert.Equal(Screen.Confirmation, game.Screen);
        game.Back();
        game.Back();
        Assert.Equal(before, (run.History.Count, run.Hero.Gold, run.ElapsedTicks));
        Assert.NotNull(run.Cache);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoClientsCanRestartOnEitherSideOfTheChoiceWithoutChangingTheRoute(bool open)
    {
        var original = BeforeWell();
        var directory = Directory.CreateTempSubdirectory("botd-well-");
        try
        {
            var store = new SaveStore(Path.Combine(directory.FullName, "well.sqlite"));
            store.Write(original);
            using (var desktop = CampaignSession.Open(store))
            {
                var game = new Journey(desktop, 37);
                Assert.Contains(game.Choices, choice => choice.Name == CampCache.Name);
                game.Visit(CampSite.Well);
                game.Back();
                Assert.Empty(game.Run!.History.OfType<Decision.Cache>());
            }
            using (var terminal = CampaignSession.Open(store))
            {
                var keys = new ScriptedTerminal("x", open ? "1" : "2", "2", "q");
                new CampScreen(new Session(terminal, new Menu(keys), () => { })).Open();
                Assert.Null(terminal.SaveError);
                Assert.Equal(new Decision.Cache(open), terminal.Current!.History.Last());
            }
            using (var desktop = CampaignSession.Open(store))
            {
                var game = new Journey(desktop, 37);
                var run = game.Run!;
                Assert.DoesNotContain(game.Choices, choice => choice.Name == CampCache.Name);
                Assert.Equal(open, run.CacheResult!.Opened);
                Assert.Equal(original.Hero.Gold - (open ? 6 : 0), run.Hero.Gold);
                Assert.Equal(original.Hero.Shards + (open ? 2 : 0), run.Hero.Shards);
                Assert.Equal(original.ElapsedTicks, run.ElapsedTicks);
                Assert.Equal(DecisionStatus.Unavailable, desktop.Play(new Decision.Cache(!open)).Status);
                Assert.Single(run.History.OfType<Decision.Cache>());
                foreach (var route in Dungeon.Routes(3))
                {
                    Assert.Equivalent(original.Scout(route).Enemies, run.Scout(route).Enemies, strict: true);
                    Assert.Equal(original.Scout(route).Hazards, run.Scout(route).Hazards);
                }
            }
            using var restored = CampaignSession.Open(store);
            var final = restored.Current!;
            var camp = new CampScreen(new Session(restored, new Menu(new ScriptedTerminal("q")), () => { }));
            camp.Open();
            Assert.Equal(original.History.Count + 1, final.History.Count);
            Clear(final);
            Assert.Equal([Route.Boss], Dungeon.Routes(final.DisplayDepth));
            Assert.Equal(EnemyKind.Keeper, Assert.Single(final.Scout(Route.Boss).Enemies).Kind);
        }
        finally { directory.Delete(recursive: true); }
    }
}
