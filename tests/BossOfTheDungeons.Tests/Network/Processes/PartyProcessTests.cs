using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace BossOfTheDungeons.Tests.Network;

public sealed partial class PartyProcessTests
{
    // Use the built application, not an in-memory server or a fake transport.
    private sealed class Player : IDisposable
    {
        private readonly Process _process;
        private readonly Task<string> _errors;
        private readonly CancellationTokenSource _stop =
            CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        public Player(params string[] args) : this(false, args) { }

        public Player(bool standalone, params string[] args)
        {
            _stop.CancelAfter(TimeSpan.FromSeconds(40));
            string name = standalone ? "BossOfTheDungeons.RelayHost" : "BossOfTheDungeons";
            var app = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? name + ".exe" : name);
            var start = new ProcessStartInfo(app)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = Encoding.UTF8,
                UseShellExecute = false
            };
            // A developer's operator preset must never redirect a loopback test.
            start.Environment.Remove("BOTD_RELAY_ADDRESS");
            start.Environment.Remove("BOTD_RELAY_KEY_FILE");
            foreach (var arg in args) start.ArgumentList.Add(arg);
            if (args is not ["--relay", ..]) start.ArgumentList.Add("--plain");
            _process = Process.Start(start)!;
            _errors = _process.StandardError.ReadToEndAsync(_stop.Token);
        }

        public async Task Write(string value) =>
            await _process.StandardInput.WriteLineAsync(value.AsMemory(), _stop.Token);

        public async Task<string> Until(string expected)
        {
            try
            {
                while (await _process.StandardOutput.ReadLineAsync(_stop.Token) is { } line)
                    if (line.Contains(expected, StringComparison.Ordinal)) return line;
            }
            catch (OperationCanceledException) { Assert.Fail($"Не появился текст «{expected}»."); }
            throw new InvalidOperationException($"Ожидалось «{expected}». {await _errors}");
        }

        public async Task Pick(string label)
        {
            while (true)
            {
                string line = await Until(label);
                var number = Regex.Match(line, @"^\d+\.\d+  ");
                if (!number.Success) continue;
                await Write(number.Value.Trim());
                return;
            }
        }

        public async Task Exit(int expected = 0)
        {
            if (expected == 0) await Write("q");
            await _process.WaitForExitAsync(_stop.Token);
            Assert.Equal(expected, _process.ExitCode);
        }

        public async Task Crash()
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync(_stop.Token);
        }

        public void Dispose()
        {
            if (!_process.HasExited) _process.Kill(entireProcessTree: true);
            _process.Dispose();
            _stop.Dispose();
        }
    }

    [Fact]
    public async Task TwoTerminalsWinTheFirstBattleAndRestartFromTheHostJournal()
    {
        var folder = Directory.CreateTempSubdirectory("botd-process-");
        try
        {
            var store = new SaveStore(Path.Combine(folder.FullName, "party.json"));
            using var host = new Player("--host", "127.0.0.1:0", "--save", store.FilePath, "--seed", "37");
            await host.Write("Ива");
            await host.Write("1");
            var address = (await host.Until("--adr ")).Split(' ')[^1];
            var fingerprint = (await host.Until("SHA-256 ")).Split(' ')[^1];
            using var guest = new Player("--adr", address);
            await guest.Write(fingerprint);
            await guest.Write("Лис");
            await guest.Write("3");
            var code = Regex.Match(await guest.Until("Сверьте с хостом код"), @"\b\d{6}\b");
            Assert.True(code.Success);
            var offer = await host.Until("Заявка ");
            Assert.Contains(code.Value, offer);
            await host.Pick("Допустить");
            await guest.Until("Подтвердить состав");
            await host.Pick("Подтвердить состав");
            await guest.Pick("Подтвердить состав");
            await host.Pick("Тихий ход");
            await guest.Until("Подтвердить предложение");
            await host.Pick("Подтвердить предложение");
            await guest.Pick("Подтвердить предложение");
            await host.Until("Ход · герой");
            await guest.Until("Ход · герой");
            var snapshot = store.ReadNetwork()!;
            var entrance = Assert.Single(snapshot.Commits);
            Assert.Equal(3, entrance.Decisions.Length);
            Assert.Equal(1, snapshot.Revision);
            Assert.NotNull(snapshot.Restore().Battle);
            while (snapshot.Restore().Battle is { ActiveSeat: int actor })
            {
                var player = actor == 0 ? host : guest;
                await player.Pick("Удар → враг");
                string next = $"ревизия {snapshot.Revision + 1} · экран";
                await host.Until(next);
                await guest.Until(next);
                snapshot = store.ReadNetwork()!;
            }
            await host.Until("Победа отряда");
            await guest.Until("Победа отряда");
            Assert.Equal(1, snapshot.Restore().Cleared);
            Assert.DoesNotContain(fingerprint, await File.ReadAllTextAsync(store.FilePath, TestContext.Current.CancellationToken));
            await guest.Exit();
            await host.Until("Пауза.");
            await host.Exit();

            using var restart = new Player("--host", "127.0.0.1:0", "--save", store.FilePath);
            await restart.Until($"ревизия {snapshot.Revision} · экран");
            await restart.Until("Пауза.");
            await restart.Exit();
            Assert.Equal(snapshot.AttemptId, store.ReadForReview()!.Party!.AttemptId);
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public async Task HostCannotOverwriteAnExistingSoloSaveOrStartWithoutAFile()
    {
        var folder = Directory.CreateTempSubdirectory("botd-solo-");
        try
        {
            var store = new SaveStore(Path.Combine(folder.FullName, "mine.json"));
            var run = Campaign.Start("Лис", CharacterClassEnum.Shadow, 37);
            store.Write(run);
            using var solo = new Player("--host", "127.0.0.1:0", "--save", store.FilePath);
            await solo.Exit(2);
            Assert.Equal(run.AttemptId, store.Read()!.AttemptId);
            using var none = new Player("--host", "127.0.0.1:0", "--no-save");
            await none.Exit(2);
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public void InputFromAnEarlierFrameCannotSelectANewActionInTheSamePosition()
    {
        var view = new RoomView(Guid.NewGuid(), 1, 0, 7, 1, [], [new("guard", "Защита")]);
        Assert.Null(PartyTerminal.Parse(view, "6.1"));
        Assert.Null(PartyTerminal.Parse(view, "7.0"));
        Assert.Null(PartyTerminal.Parse(view, "7.2"));
        Assert.Equal("guard", PartyTerminal.Parse(view, "7.1")!.Action);
        Assert.True(PartyTerminal.Parse(view, "?7.1")!.Preview);
    }
}
