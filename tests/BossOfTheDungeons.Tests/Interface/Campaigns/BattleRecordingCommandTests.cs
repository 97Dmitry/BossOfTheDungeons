using System.Diagnostics;
using System.Text;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class BattleRecordingCommandTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("botd-recording-");

    [Fact]
    public async Task HelpNamesTheDecisionsSharedAlongWithTheFight()
    {
        var help = await Run("", "--help");
        Assert.Equal(0, help.Code);
        Assert.Contains("--export-battle", help.Output);
        Assert.Contains("--watch-battle", help.Output);
        Assert.Contains("--practice", help.Output);
        Assert.Contains("--turn", help.Output);
        Assert.Contains("сид и решения с начала похода", help.Output);
        Assert.Contains("Имена игроков и Хроника в файл не попадают.", help.Output);
    }

    [Fact]
    public async Task WatchOpensTheExportedFightBeforeTheFirstMoveWithoutTheSave()
    {
        var run = Campaign.Start("Егор", CharacterClassEnum.Mage, 37);
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        var store = new SaveStore(Path.Combine(_folder.FullName, "поход.sqlite"));
        store.Write(run);

        var export = await Run("", "--export-battle", "поход.sqlite", "первый бой.botd", "1");
        Assert.True(export.Code == 0, export.Output);
        Assert.Contains("сид и решения", export.Output);
        File.Delete(store.Location);

        var watch = await Run("q\n", "--watch-battle", "первый бой.botd", "--plain", "--ascii", "--still");
        Assert.True(watch.Code == 0, watch.Output);
        Assert.Contains("Последний бой . #1 . не завершён", watch.Output);
        Assert.Contains("Сокровищница", watch.Output);
        Assert.Contains("Герой ещё не сделал ход.", watch.Output);
        Assert.DoesNotContain("Егор", watch.Output);
        Assert.DoesNotContain("◆", watch.Output);
        Assert.False(File.Exists(store.Location));
    }

    [Fact]
    public async Task WatchStartsAtTheEntranceAndShowsTheFirstTargetAndTheFinalVictory()
    {
        var journal = ExampleSave.Open("party.json").ReadForReview()!.Network!;
        var store = new SaveStore(Path.Combine(_folder.FullName, "отряд.sqlite"));
        store.CreateNetwork(journal);
        var saved = File.ReadAllBytes(store.Location);
        var export = await Run("", "--export-battle", "отряд.sqlite", "бой.botd");
        Assert.True(export.Code == 0, export.Output);
        Assert.Equal(saved, File.ReadAllBytes(store.Location));
        string path = Path.Combine(_folder.FullName, "бой.botd");
        var recorded = File.ReadAllBytes(path);

        var watch = await Run("s\nf\n0\nw\nw\nenter\n0\n0\n", "--watch-battle", "бой.botd", "--plain");
        Assert.True(watch.Code == 0, watch.Output);
        Assert.Contains("До первого хода", watch.Output);
        Assert.Contains("Прогноз · Герой 1", watch.Output);
        Assert.Contains("Цель · Герой 2", watch.Output);
        Assert.Contains("Победа отряда", watch.Output);
        Assert.DoesNotContain("Состав отряда", watch.Output);
        Assert.DoesNotContain("Предложение", watch.Output);
        Assert.DoesNotContain("Герой 2 Герой 2", watch.Output);
        Assert.DoesNotContain("Лис", watch.Output);
        Assert.Equal(recorded, File.ReadAllBytes(path));
        Assert.Equal(saved, File.ReadAllBytes(store.Location));
    }

    [Theory]
    [InlineData("--export-battle", "поход.sqlite", "бой.botd", "0")]
    [InlineData("--export-battle", "поход.sqlite", "бой.botd", "-1")]
    [InlineData("--export-battle", "поход.sqlite", "--plain")]
    [InlineData("--watch-battle", "--still")]
    [InlineData("--watch-battle", "бой.botd", "--save", "поход.sqlite")]
    [InlineData("--watch-battle", "бой.botd", "--still", "--still")]
    public async Task InvalidArgumentsStopBeforeOpeningAnyFile(params string[] args)
    {
        var result = await Run("", args);
        Assert.Equal(2, result.Code);
        Assert.Contains("--help", result.Output);
        Assert.Empty(_folder.EnumerateFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task NeitherCommandOverwritesAnUnreadableRecording()
    {
        var path = Path.Combine(_folder.FullName, "бой.botd");
        File.WriteAllText(path, "Повреждённая запись");
        var watch = await Run("", "--watch-battle", "бой.botd", "--plain");
        Assert.Equal(1, watch.Code);
        Assert.Contains("Запись боя.", watch.Output);
        var export = await Run("", "--export-battle", "поход.sqlite", "бой.botd");
        Assert.Equal(1, export.Code);
        Assert.Contains("уже существует", export.Output);
        Assert.Equal("Повреждённая запись", File.ReadAllText(path));
        Assert.False(File.Exists(Path.Combine(_folder.FullName, "поход.sqlite")));
    }

    [Theory]
    [InlineData("--practice", "бой.botd")]
    [InlineData("--host", "127.0.0.1:0", "--practice", "бой.botd", "--save", "отряд.sqlite")]
    [InlineData("--host", "127.0.0.1:0", "--practice", "бой.botd", "--turn", "0")]
    [InlineData("--host", "127.0.0.1:0", "--practice", "бой.botd", "--players", "3")]
    [InlineData("--host", "127.0.0.1:0", "--practice", "бой.botd", "--seed", "1")]
    [InlineData("--host", "127.0.0.1:0", "--save", "отряд.sqlite", "--turn", "1")]
    public async Task BothClientsRejectPracticeWithoutAHostOrWithCampaignSettings(params string[] args)
    {
        Assert.Null(BossOfTheDungeons.Desktop.Launch.Parse(args));
        var result = await Run("", args);
        Assert.Equal(2, result.Code);
        Assert.Empty(_folder.EnumerateFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task ABadPracticeAddressDoesNotAskForACampaignSave()
    {
        var result = await Run("", "--host", "invalid", "--practice", BattleExamples.PathTo("brace"));
        Assert.Equal(2, result.Code);
        Assert.Contains("адрес хоста", result.Output);
        Assert.DoesNotContain("SQLite", result.Output);
        Assert.Empty(_folder.EnumerateFiles("*", SearchOption.AllDirectories));
    }

    private async Task<(int Code, string Output)> Run(string input, params string[] args)
    {
        string name = OperatingSystem.IsWindows() ? "BossOfTheDungeons.exe" : "BossOfTheDungeons";
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, name))
        {
            WorkingDirectory = _folder.FullName,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false
        };
        start.Environment["XDG_DATA_HOME"] = _folder.FullName;
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        stop.CancelAfter(TimeSpan.FromSeconds(40));
        using var process = Process.Start(start)!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(stop.Token);
            var errors = process.StandardError.ReadToEndAsync(stop.Token);
            await process.StandardInput.WriteAsync(input.AsMemory(), stop.Token);
            process.StandardInput.Close();
            await process.WaitForExitAsync(stop.Token);
            return (process.ExitCode, await output + await errors);
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }

    public void Dispose() => _folder.Delete(recursive: true);
}
