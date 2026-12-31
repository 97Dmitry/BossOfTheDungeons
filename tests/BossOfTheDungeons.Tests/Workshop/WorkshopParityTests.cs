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
    public void SameInputsInBothClientsProduceTheSameRecording(int choice, string expectedExit)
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

        var left = session.Recording!;
        var right = browser.Recording!;
        Assert.Equal(expectedExit, right.Steps[^1].ExitId);
        Assert.Equal(WorkshopRecording.Encode(left), WorkshopRecording.Encode(right));
        var replay = right.Restore(session.Pack);
        Assert.Equal(session.Run!.Hero.Health, replay.Hero.Health);
        Assert.Equal(browser.Run.Hero.Gold, replay.Hero.Gold);
        Assert.Equal(session.Run.Hero.Shards, replay.Hero.Shards);
        Assert.Equal(browser.Run.LastAction!.Result.Events, replay.LastAction!.Result.Events);
    }
}
