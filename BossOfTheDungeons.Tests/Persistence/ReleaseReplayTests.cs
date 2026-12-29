using System.Text;
using System.Text.Json;
using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Persistence;
using BossOfTheDungeons.Tests.Interface;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class ReleaseReplayTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("botd-v15-");
    private SaveStore Store => new(Path.Combine(_directory.FullName, Path.GetFileName(SaveStore.DefaultPath)));
    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public void DefaultGameCampaignAndReplayUseTheSameTacticalRules()
    {
        Assert.Equal("run.v15.json", Path.GetFileName(SaveStore.DefaultPath));
        var old = Path.Combine(_directory.FullName, "run.v14.json");
        File.WriteAllText(old, "старый поход");
        var terminal = new ScriptedTerminal("1", "1", "Тур", "1", "1", "4", "q");
        Assert.Equal(0, new Game(new Menu(terminal), Store, 37).Run());
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Такт", terminal.Frames[^1]);
        using var json = JsonDocument.Parse(File.ReadAllBytes(Store.FilePath));
        Assert.Equal(15, json.RootElement.GetProperty("Version").GetInt32());
        Assert.Equal(1, json.RootElement.GetProperty("Revision").GetInt32());
        var expected = Campaign.Start("Тур", CharacterClassEnum.Warrior, 37);
        Assert.True(expected.Tactical);
        Assert.True(expected.Play(new Decision.Enter(Route.Shelter)));
        Assert.True(expected.Play(new Decision.Act(Command.Guard)));
        var loaded = Store.Read()!;
        Assert.True(loaded.Tactical);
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
    public void HistoricalRunCannotReplaceACurrentSave()
    {
        Store.Write(Campaign.Start("Тур", CharacterClassEnum.Warrior, 37));
        var file = File.ReadAllBytes(Store.FilePath);
        var historical = Campaign.Start("Лис", CharacterClassEnum.Warrior, 9, tactical: false);
        Assert.Throws<InvalidDataException>(() => Store.Write(historical));
        Assert.Equal(file, File.ReadAllBytes(Store.FilePath));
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
        var file = File.ReadAllBytes(Store.FilePath);
        var review = new ScriptedTerminal("2", "1", "4", "q");
        Chronicle.ReadOnly(Store.Read()!, new Menu(review));
        Assert.Contains("Только свои действия", review.Frames[^1]);
        Assert.Contains("Вариант: Защита", review.Frames[^1]);
        Assert.Equal(file, File.ReadAllBytes(Store.FilePath));

        var next = new ScriptedTerminal("1", "2", "f", "2", "1", "q");
        Assert.Equal(0, new Game(new Menu(next), Store, null).Run());
        var continued = Store.Read()!;
        Assert.Equal(2, continued.Cleared);
        Assert.Equal(37, continued.Seed);
        Assert.Equal(ActionKind.Empower, Assert.IsType<Decision.Act>(continued.History[^1]).Command.Kind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\"Revision\":0,")]
    [InlineData("\"Revision\":2,")]
    public void WrongEditionIsRejectedBeforeObsoleteActionsAndOnlyReplacedAfterConsent(string revision)
    {
        string json = $$"""{"Version":15,{{revision}}"Name":"Лис","Class":"Warrior","Seed":9,"Actions":[{"action":"obsolete"}]}""";
        File.WriteAllText(Store.FilePath, json);
        var error = Assert.Throws<InvalidDataException>(() => Store.Read());
        Assert.Contains("редакц", error.Message, StringComparison.OrdinalIgnoreCase);
        var decline = new ScriptedTerminal("1", "1", "1", "q");
        Assert.Equal(0, new Game(new Menu(decline), Store, 37).Run());
        Assert.Contains("Заменить поход", decline.Frames[2]);
        Assert.Equal(json, File.ReadAllText(Store.FilePath));
        var accept = new ScriptedTerminal("1", "1", "2", "1", "Тур", "q");
        Assert.Equal(0, new Game(new Menu(accept), Store, 37).Run());
        Assert.Equal("Тур", Store.Read()!.Hero.Name);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    public void PreviousCampaignsAreRejectedBeforeReadingActions(int version)
    {
        string old = $$"""{"Version":{{version}},"Revision":1,"Actions":[{"action":"obsolete"}]}""";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(old));
        var error = Assert.Throws<InvalidDataException>(() => Replay.Read(stream));
        Assert.Contains($"Версия журнала {version}", error.Message);
    }
}
