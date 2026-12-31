using System.Globalization;
using BossOfTheDungeons.Tests.Interface;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class ReleaseReplayTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("botd-campaign-");
    private SaveStore Store => new(Path.Combine(_directory.FullName, Path.GetFileName(SaveStore.DefaultPath)));
    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public void DefaultGameCampaignAndReplayUseTheSameTacticalRules()
    {
        Assert.Equal("run.sqlite", Path.GetFileName(SaveStore.DefaultPath));
        var old = Path.Combine(_directory.FullName, "unrelated.sqlite");
        File.WriteAllText(old, "старый поход");
        var terminal = new ScriptedTerminal("1", "1", "Тур", "1", "1", "4", "q");
        Assert.Equal(0, new Game(new Menu(terminal), Store, 37).Run());
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Такт", terminal.Frames[^1]);
        Assert.Equal(Replay.CurrentVersion.ToString(CultureInfo.InvariantCulture), Store.Sql("SELECT version FROM campaign"));
        Assert.Equal(Replay.CurrentRevision.ToString(CultureInfo.InvariantCulture), Store.Sql("SELECT revision FROM campaign"));
        var expected = Campaign.Start("Тур", CharacterClassEnum.Warrior, 37);
        Assert.True(expected.Play(new Decision.Enter(Route.Shelter)));
        Assert.True(expected.Play(new Decision.Act(Command.Guard)));
        var loaded = Store.Read()!;
        Assert.Equal(expected.History, loaded.History);
        Assert.Equal(expected.Battle!.Time, loaded.Battle!.Time);
        Assert.Equal(expected.LastTurn!.Events, loaded.LastTurn!.Events);
        var resumed = new ScriptedTerminal("1", "q");
        Assert.Equal(0, new Game(new Menu(resumed), Store, null).Run());
        Assert.Contains("Такт", resumed.Frames[^1]);
        Assert.Equal("старый поход", File.ReadAllText(old));
    }

    [Fact]
    public void PlayingWithoutASaveUsesTheSameClock()
    {
        var terminal = new ScriptedTerminal("1", "1", "Тур", "1", "1", "4", "q");
        Assert.Equal(0, new Game(new Menu(terminal), null, 37).Run());
        Assert.Contains("БЕЗ СОХРАНЕНИЯ", terminal.Frames[0]);
        Assert.Contains("Такт", terminal.Frames[^1]);
        Assert.Contains("Только ваше действие", terminal.Frames[^1]);
    }

    [Fact]
    public void HandbookMageCanReviewWithoutReplayingAnEnemyResponseAndContinueTheSameFile()
    {
        var start = new ScriptedTerminal("1", "3", "Искра", "3", "1", "1", "0", "4", "e", "1", "2",
            "2", "2", "1", "1", "", "s", "", "q")
        { Width = 120, Height = 36 };
        Assert.Equal(0, new Game(new Menu(start), Store, 37).Run());
        Assert.Equal(0, start.Remaining);
        Assert.Contains("Только ваше действие", start.Frames[^2]);
        var file = Store.Checkpoint();
        var review = new ScriptedTerminal("2", "1", "4", "q");
        Chronicle.ReadOnly(Store.Read()!, new Menu(review));
        Assert.Contains("Только свои действия", review.Frames[^1]);
        Assert.Contains("Вариант: Защита", review.Frames[^1]);
        Assert.Equal(file, Store.Checkpoint());

        var next = new ScriptedTerminal("1", "2", "f", "2", "1", "q");
        Assert.Equal(0, new Game(new Menu(next), Store, null).Run());
        var continued = Store.Read()!;
        Assert.Equal(2, continued.Cleared);
        Assert.Equal(37, continued.Seed);
        Assert.Equal(ActionKind.Empower, Assert.IsType<Decision.Act>(continued.History[^1]).Command.Kind);
    }

    [Theory]
    [InlineData(Replay.CurrentRevision - 1)]
    [InlineData(Replay.CurrentRevision + 1)]
    public void WrongEditionIsRejectedBeforeInvalidActionsAndOnlyReplacedAfterConsent(int revision)
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Warrior, 9);
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        Store.Write(run);
        Store.Sql("UPDATE campaign SET revision=$1", revision.ToString());
        Store.Sql("UPDATE decision SET payload=$1", """{"action":"unknown"}""");
        string before = Store.Checkpoint();
        var error = Assert.Throws<InvalidDataException>(() => Store.Read());
        Assert.Contains("редакц", error.Message, StringComparison.OrdinalIgnoreCase);
        var decline = new ScriptedTerminal("1", "1", "1", "q");
        Assert.Equal(0, new Game(new Menu(decline), Store, 37).Run());
        Assert.Contains("Заменить поход", decline.Frames[2]);
        Assert.Equal(before, Store.Checkpoint());
        var accept = new ScriptedTerminal("1", "1", "2", "1", "Тур", "q");
        Assert.Equal(0, new Game(new Menu(accept), Store, 37).Run());
        Assert.Equal("Тур", Store.Read()!.Hero.Name);
    }
}
