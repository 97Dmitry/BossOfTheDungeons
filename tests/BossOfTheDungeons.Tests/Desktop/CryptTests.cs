using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class CryptTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheTravellerCanBeDeferredOrAnsweredWithoutDoublePayment(bool accept)
    {
        var run = CryptCheckpoint.Before(5, open: false);
        var offer = run.Trade!;
        var hero = run.Hero;
        var old = (hero.Gold, hero.Shards, run.History.Count);
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, run.Seed);
        var input = new Controls();
        input.Read(game, Stage.Fit(1440, 810), new KeyboardState(Keys.X), default, true);
        Assert.Equal(offer.Name, game.Title);
        game.Back();
        Assert.Equal(old, (hero.Gold, hero.Shards, run.History.Count));
        game.Visit(CampSite.Well);
        game.Select(accept ? 0 : 1);
        game.Confirm();
        Assert.Equal(Screen.Confirmation, game.Screen);
        Assert.Contains("склеп", game.Choices[1].Detail.ToLowerInvariant());
        game.Select(1);
        game.Confirm();
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.Equal(accept, run.SecretUnlocked);
        Assert.Equal(old.Count + 1, run.History.Count);
        Assert.Equal(old.Gold + (accept ? offer.Gold : 0), hero.Gold);
        Assert.Equal(old.Shards + (accept ? offer.Shards : 0), hero.Shards);
        game.Visit(CampSite.Well);
        Assert.Equal(Screen.Camp, game.Screen);
    }

    [Fact]
    public void ClickingTheFourthHallRequiresConfirmationBeforeEnteringTheCrypt()
    {
        var run = CryptCheckpoint.Before(6, bargain: false);
        Assert.True(run.SecretUnlocked);
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, run.Seed);
        game.Visit(CampSite.Gate);
        Assert.Equal(4, CampLayout.HallCount(game));
        var input = new Controls();
        for (int i = 0; i < 4; i++)
        {
            var box = CampLayout.Hall(i, 4);
            Assert.InRange(box.Right, 699, 1406);
            if (i > 0) Assert.True(box.Left > CampLayout.Hall(i - 1, 4).Right);
            var bounds = Stage.Fit(720, 405);
            input.Read(game, bounds, default, new MouseState(box.Center.X / 2, box.Center.Y / 2,
                0, ButtonState.Pressed, 0, 0, 0, 0), true);
            input.Read(game, bounds, default, default, true);
            Assert.Equal(i, game.Selected);
        }
        Assert.Equal(Route.Secret, game.Choices[3].Hall!.Route);
        Assert.Contains("Сборщик долгов", game.Choices[3].Detail);
        game.Confirm();
        Assert.Equal(Screen.Confirmation, game.Screen);
        game.Back();
        Assert.Null(run.Battle);
        game.Confirm();
        game.Select(1);
        game.Confirm();
        Assert.Equal(Screen.Battle, game.Screen);
        Assert.Equal("Затопленный склеп", game.Title);
        Assert.Equal(EnemyKind.Tollkeeper, run.Battle!.Enemies.Single().Kind);
    }

    [Fact]
    public void TerminalDealOpensTheCryptAndRestoresMidFightInBothClients()
    {
        var dir = Directory.CreateTempSubdirectory("botd-crypt-");
        try
        {
            var store = new SaveStore(Path.Combine(dir.FullName, "flooded.sqlite"));
            store.Write(CryptCheckpoint.Before(5, open: false));
            using (var terminal = CampaignSession.Open(store))
            {
                var menu = new Menu(new ScriptedTerminal("x", "1", "2", "q"));
                new CampScreen(new Session(terminal, menu, () => { })).Open();
                Assert.True(terminal.Current!.TradeResult?.Accepted);
                var run = terminal.Current;
                CryptCheckpoint.Prepare(run);
                CryptCheckpoint.Fight(run, Route.Treasury);
                store.Write(run);
            }
            using (var desktop = CampaignSession.Open(store))
            {
                var game = new Journey(desktop, 37);
                game.Visit(CampSite.Gate);
                Assert.Equal(4, CampLayout.HallCount(game));
                game.Select(3);
                game.Confirm();
                game.Select(1);
                game.Confirm();
                Assert.Equal(Screen.Battle, game.Screen);
            }
            using var restored = CampaignSession.Open(store);
            Assert.True(restored.Current!.SecretUnlocked);
            Assert.Equal(Route.Secret, restored.Current.Battle!.Room.Route);
            Assert.Single(restored.Current.History.OfType<Decision.Bargain>());
            Assert.Equal("Затопленный склеп", new Journey(restored, 37).Title);
        }
        finally { dir.Delete(recursive: true); }
    }
}
