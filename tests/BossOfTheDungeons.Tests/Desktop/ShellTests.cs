using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Domain.Watch;
using BossOfTheDungeons.Application.Watch;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class ShellTests
{
    [Fact]
    public void SceneryFollowsTheEncounterInsteadOfTheNumberOfClearedRooms()
    {
        Region[] regions = [Region.Gates, Region.Bridges, Region.Mines, Region.Cathedral, Region.Crypt, Region.Eclipse];
        foreach (int depth in Enumerable.Range(1, Dungeon.FinalDepth))
            Assert.Equal(regions[(depth - 1) / 4], Scenery.At(depth, false, false));
        Assert.Equal(Region.Atlas, Scenery.At(24, true, false));
        Assert.Equal(Region.Trial, Scenery.At(24, true, true));
    }

    private static void Pick(GameClient client, string label)
    {
        int i = client.Page.Rows.ToList().FindIndex(c => c.Name == label);
        Assert.True(i >= 0, label);
        client.Page.Select(i);
        client.Page.Confirm();
    }

    [Fact]
    public void AuthorCanCreateAndReopenAFileFromTheTitleScreen()
    {
        var folder = Directory.CreateTempSubdirectory("botd-title-");
        try
        {
            string path = Path.Combine(folder.FullName, "Первые залы.json");
            using var client = new GameClient(Launch.Parse(["--no-save", "--seed", "-101"])!);
            Pick(client, "Мастерская залов");
            Pick(client, "Создать или изменить");
            client.Page.Submit(path);
            var browser = Assert.IsType<HallBrowser>(client.Browser);
            Assert.NotNull(browser.Designer);
            Assert.Equal(-101, browser.Seed);
            Assert.True(File.Exists(path));
            browser.Back();
            browser.Back();
            client.Poll();
            Assert.False(client.Exiting);
            Assert.Null(client.Browser);
            Pick(client, "Испытать маршрут");
            Assert.Equal(path, client.Page.Initial);
            client.Page.Submit(path);
            Assert.Null(client.Browser!.Designer);
            Assert.Equal(browser.Pack.Checksum, client.Browser.Pack.Checksum);
            Assert.Single(folder.GetFiles());
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public void NoSaveRetainsANamedHeroAcrossMenus()
    {
        using var client = new GameClient(Launch.Parse(["--no-save", "--seed", "37"])!);
        Pick(client, "Новый поход");
        Pick(client, "Одна жизнь");
        client.Page.Submit("Тень");
        var game = client.Solo!;
        game.Confirm();
        var run = game.Run!;
        Assert.Equal("Тень", run.Hero.Name);
        Assert.True(run.Rules.OneLife);
        game.Back();
        client.Poll();
        Pick(client, "Продолжить");
        Assert.Same(run, client.Solo!.Run);
    }

    [Fact]
    public void ReturningToModeSelectionClearsInvalidNameFeedback()
    {
        using var client = new GameClient(Launch.Parse(["--no-save"])!);
        Pick(client, "Новый поход");
        Pick(client, "Одна жизнь");
        client.Page.Submit("???");
        Assert.NotNull(client.Notice);
        client.Page.Back();
        Assert.Null(client.Notice);
    }

    [Fact]
    public void PracticeModeCannotCreatePersistentCampaignsFromTheMenu()
    {
        using var client = new GameClient(Launch.Parse(["--no-save"])!);
        Pick(client, "Сетевой поход");
        Assert.Null(client.Network);
        Assert.NotNull(client.Page.Rows[client.Page.Selected].Blocked);
        Pick(client, "Дозор");
        Pick(client, "Ежедневный поход");
        Assert.NotNull(client.Page.Rows[client.Page.Selected].Blocked);
        Pick(client, "Рейтинг");
        Assert.Equal("Адрес сервера", client.Page.Prompt);
    }

    [Fact]
    public void TextInputIsScopedToTheCurrentPrompt()
    {
        using var client = new GameClient(Launch.Parse(["--no-save"])!);
        var controls = new Controls();
        controls.BeginInput(client);
        controls.Type('X');
        Pick(client, "Новый поход");
        Pick(client, "Одна жизнь");
        controls.BeginInput(client);
        foreach (char ch in "Серая рысь\r") controls.Type(ch);
        controls.BeginInput(client);
        Assert.Equal("Серая рысь", controls.Text);
        Assert.DoesNotContain("рысь", controls.DisplayText(true));
        client.Page.Back();
        controls.BeginInput(client);
        Assert.Empty(controls.Text);
    }

    [Fact]
    public void ClosingInspectionRestoresTheSelectedMoveWithoutCommittingIt()
    {
        using var session = CampaignSession.Open();
        var game = Launch.Parse(["--demo"])!.Begin(session);
        game.Aim(1);
        var order = game.Action;
        int n = game.Run!.History.Count;
        game.Inspect();
        Assert.Equal(Screen.Inspect, game.Screen);
        Assert.Contains("Костяной пёс", game.Title);
        Assert.NotEmpty(game.Choices);
        game.Confirm();
        Assert.Equal(order, game.Action);
        Assert.Equal(n, game.Run.History.Count);
    }

    [Fact]
    public void ADailyAttemptNeverReplacesAnUnrelatedSave()
    {
        var day = new DailyWatch(new DateOnly(2026, 6, 7));
        var assignment = new WatchAssignment("Сова", day.Day, day.Seed, day.HeroClass.ToString(),
            day.Order.Select(r => r.ToString()).ToArray(), DailyWatch.Limit, DailyWatch.BossLife);
        var wrong = Campaign.Start("Лис", day.HeroClass, day.Seed);
        Assert.Throws<InvalidDataException>(() => assignment.ValidateSlot(wrong));
        assignment.ValidateSlot(Campaign.Start("Сова", day.HeroClass, day.Seed));
        assignment.ValidateSlot(null);
    }

    [Fact]
    public void DemoAndReviewLeaveARealSlotAlone()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(dir.FullName, "game.sqlite");
            using (var slot = CampaignSession.Open(new SaveStore(path)))
                Assert.True(slot.Start("Сова", CharacterClassEnum.Rogue, 6));
            var original = File.ReadAllBytes(path);
            using (var demo = new GameClient(Launch.Parse(["--save", path])!))
            {
                Pick(demo, "Учебный бой");
                demo.Solo!.Confirm();
                demo.Solo.Back();
                demo.Poll();
                Pick(demo, "Продолжить");
                Assert.Equal("Сова", demo.Solo!.Run!.Hero.Name);
            }
            using (var review = new GameClient(Launch.Parse(["--review", path])!))
            {
                Assert.NotNull(review.Solo);
                review.Solo.Back();
                review.Poll();
            }
            Assert.Equal(original, File.ReadAllBytes(path));
        }
        finally { dir.Delete(true); }
    }
}
