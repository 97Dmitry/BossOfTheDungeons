using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Infrastructure.Workshop;
using BossOfTheDungeons.Tests.Interface;

namespace BossOfTheDungeons.Tests.Workshop;

public sealed class WorkshopParityTests
{
    [Theory]
    [InlineData(0, "mint")]
    [InlineData(1, "quarry")]
    public void TerminalAndDesktopRecordIdenticalDecisionsForEachDoor(int choice, string expectedExit)
    {
        var path = ModFileTests.Example;
        using var window = new GameClient(Launch.Parse(["--mod", path, "--seed", "37"])!);
        var browser = window.Browser!;
        browser.Confirm();
        for (int i = 0; i < 4; i++) browser.Confirm();
        Assert.True(browser.Run!.Battle.Won);
        browser.Select(choice);
        browser.Confirm();

        var terminal = new ScriptedTerminal("1", "1", "1", "1", "1", (choice + 1).ToString(), "q");
        var session = new WorkshopSession(() => ModFile.Read(path), 37);
        WorkshopScreen.Open(session, new Menu(terminal));

        Assert.Equal(0, terminal.Remaining);
        var terminalJournal = session.Recording!;
        var desktopJournal = browser.Recording!;
        Assert.Equal(expectedExit, desktopJournal.Steps[^1].ExitId);
        Assert.Equal(expectedExit, terminalJournal.Steps[^1].ExitId);
        Assert.Equal(WorkshopRecording.Encode(terminalJournal), WorkshopRecording.Encode(desktopJournal));
        var replay = desktopJournal.Restore(session.Pack);
        Assert.Equal(session.Run!.Hero.Health, replay.Hero.Health);
        Assert.Equal(browser.Run.Hero.Gold, replay.Hero.Gold);
        Assert.Equal(session.Run.Hero.Shards, replay.Hero.Shards);
        Assert.Equal(browser.Run.LastAction!.Result.Events, replay.LastAction!.Result.Events);
    }

    [Fact]
    public void NeitherClientRecordsATalentTheTrialCannotAfford()
    {
        string path = WorkshopTalentTests.Example;
        using var window = new GameClient(Launch.Parse(["--mod", path, "--seed", "37"])!);
        var browser = window.Browser!;
        for (int i = 0; i < 4; i++) browser.Confirm();
        browser.Select(1);
        browser.Confirm();
        Assert.Equal(1, browser.Run!.Hero.Points);
        browser.Select(0);
        browser.Confirm();
        var terminal = new ScriptedTerminal("1", "1", "1", "1", "2", "1", "q");
        var session = new WorkshopSession(() => ModFile.Read(path), 37);
        WorkshopScreen.Open(session, new Menu(terminal));

        Assert.Equal(0, terminal.Remaining);
        Assert.Equal(0, session.Run!.Hero.Points);
        Assert.Equal(session.Run.Hero.Learned, browser.Run!.Hero.Learned);
        Assert.Equal("teeth", browser.Run.Journal.Steps[^1].ExitId);
        Assert.Equal(WorkshopRecording.Encode(session.Run.Journal), WorkshopRecording.Encode(browser.Run.Journal));
    }
}
