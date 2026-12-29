using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace BossOfTheDungeons.Tests.Network;

// Exercise the real transport deadlines without competing with other
// collections initializing PostgreSQL and compiling WebAssembly in parallel.
[CollectionDefinition(DisableParallelization = true)]
public sealed class GameProcessCollection;

[Collection<GameProcessCollection>]
public sealed partial class PartyProcessTests
{
    // Use the built application, not an in-memory server or a fake transport.
    private sealed class Player : IDisposable
    {
        private readonly Process _process;
        private readonly Task<string> _errors;
        // A host can span multiple joins, handoffs and cold database opens.
        // Bound each awaited interaction independently of the session length.
        private static CancellationTokenSource Deadline()
        {
            var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            stop.CancelAfter(TimeSpan.FromSeconds(40));
            return stop;
        }

        public Player(params string[] args) : this(false, args) { }

        public Player(bool standalone, params string[] args)
        {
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
            // A simulated crash also kills PGlite before it can clean its
            // runtime. Keep those files within the fixture's lifetime.
            if (args is ["--host", _, "--save", var slot, ..])
                start.Environment[OperatingSystem.IsWindows() ? "TMP" : "TMPDIR"] = Path.GetDirectoryName(slot);
            foreach (var arg in args) start.ArgumentList.Add(arg);
            if (args is not ["--relay", ..]) start.ArgumentList.Add("--plain");
            _process = Process.Start(start)!;
            _errors = _process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        }

        public async Task Write(string value)
        {
            using var stop = Deadline();
            await _process.StandardInput.WriteLineAsync(value.AsMemory(), stop.Token);
        }

        public async Task<string> Until(string expected)
        {
            using var stop = Deadline();
            try
            {
                while (await _process.StandardOutput.ReadLineAsync(stop.Token) is { } line)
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

        public async Task OfferHandoff()
        {
            await Pick("Передать хост");
            await Until("Получатель увидит");
            await Write("да");
        }

        public async Task Exit(int expected = 0)
        {
            if (expected == 0) await Write("q");
            await WaitForExit(expected);
        }

        public async Task WaitForExit(int expected = 0)
        {
            using var stop = Deadline();
            await _process.WaitForExitAsync(stop.Token);
            if (_process.ExitCode != expected)
                Assert.Fail($"Ожидался код {expected}, получен {_process.ExitCode}. {await _errors}");
        }

        public async Task Crash()
        {
            _process.Kill(entireProcessTree: true);
            using var stop = Deadline();
            await _process.WaitForExitAsync(stop.Token);
        }

        public void Dispose()
        {
            if (!_process.HasExited) _process.Kill(entireProcessTree: true);
            _process.Dispose();
        }
    }

    private static async Task Admit(Player host, Player guest, string pin, string name, string heroClass)
    {
        await guest.Write(pin);
        await guest.Write(name);
        await guest.Write(heroClass);
        var code = Regex.Match(await guest.Until("Сверьте с хостом код"), @"\b\d{6}\b");
        Assert.True(code.Success);
        string offer = await host.Until("Заявка ");
        Assert.True(offer.Contains(code.Value, StringComparison.Ordinal));
        await host.Pick("Допустить");
    }

    // Only the host may open PGlite while it is playing. Run the same battle
    // locally to select each actor, then compare every committed decision on disk.
    private static async Task<PartyCampaign> StartFight(Player first, Player second, string pin)
    {
        await Admit(first, second, pin, "Лис", "3");
        await second.Until("Подтвердить состав");
        await first.Pick("Подтвердить состав");
        await second.Pick("Подтвердить состав");
        await first.Pick("Тихий ход");
        await second.Until("Подтвердить предложение");
        await first.Pick("Подтвердить предложение");
        await second.Pick("Подтвердить предложение");
        await first.Until("ревизия 1 · экран");
        await second.Until("ревизия 1 · экран");

        var local = PartyCampaign.Start([new("Ива", CharacterClassEnum.Warrior), new("Лис", CharacterClassEnum.Mage)], 37);
        Assert.True(local.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
        Assert.True(local.Play(0, new PartyDecision.Confirm(0, 1)));
        Assert.True(local.Play(1, new PartyDecision.Confirm(1, 1)));
        await Attack(first, second, local);
        Assert.NotNull(local.Battle);
        return local;
    }

    // The entrance and both votes form one revision. Each attack adds another.
    private static int Revision(PartyCampaign local) => local.History.Count - 2;

    private static async Task Attack(Player first, Player second, PartyCampaign local)
    {
        int actor = local.Battle!.ActiveSeat!.Value;
        string turn = $"Ход · герой {actor + 1} ";
        await first.Until(turn);
        await second.Until(turn);
        const string attack = "Удар → враг";
        var move = new PartyBoard().Choices(local, actor).First(c => c.Label.StartsWith(attack, StringComparison.Ordinal));
        Assert.True(local.Play(actor, move.ToDecision()));
        await (actor == 0 ? first : second).Pick(attack);
        string next = $"ревизия {Revision(local)} · экран";
        await first.Until(next);
        await second.Until(next);
    }

    private static NetworkJournal VerifyFight(SaveStore store, PartyCampaign local)
    {
        var journal = store.ReadNetwork()!;
        Assert.Equal(Revision(local), journal.Revision);
        Assert.Equal(3, journal.Commits[0].Decisions.Length);
        Assert.All(journal.Commits.Skip(1), commit =>
        {
            var action = Assert.IsType<PartyDecision.Act>(Assert.Single(commit.Decisions));
            Assert.Equal(action.Seat, commit.Seat);
        });
        var restored = journal.Restore();
        Assert.Equal(local.Roster, restored.Roster);
        Assert.Equal(local.History, restored.History);
        Assert.Equal(local.Cleared, restored.Cleared);
        Assert.Equal(local.Battle?.ActiveSeat, restored.Battle?.ActiveSeat);
        return journal;
    }

    private static async Task FinishFight(Player first, Player second, PartyCampaign local)
    {
        while (local.Battle != null) await Attack(first, second, local);
        await first.Until("Победа отряда");
        await second.Until("Победа отряда");
        Assert.Equal(1, local.Cleared);
    }

    [Fact]
    public async Task TwoTerminalsWinTheFirstBattleAndRestartFromTheHostJournal()
    {
        var folder = Directory.CreateTempSubdirectory("botd-process-");
        try
        {
            var store = new SaveStore(Path.Combine(folder.FullName, "party.pglite"));
            using var host = new Player("--host", "127.0.0.1:0", "--save", store.Location, "--seed", "37");
            await host.Write("Ива");
            await host.Write("1");
            var (address, fingerprint) = await Invitation(host);
            Assert.False(Path.Exists(store.Location));
            using var guest = new Player("--adr", address);
            var local = await StartFight(host, guest, fingerprint);
            Assert.Throws<IOException>(() => store.ReadNetwork());
            await FinishFight(host, guest, local);
            await guest.Exit();
            await host.Until("Пауза.");
            await host.Exit();

            var snapshot = VerifyFight(store, local);
            byte[] fingerprintBytes = Encoding.UTF8.GetBytes(fingerprint);
            foreach (string file in Directory.EnumerateFiles(store.Location, "*", SearchOption.AllDirectories))
                Assert.Equal(-1, File.ReadAllBytes(file).AsSpan().IndexOf(fingerprintBytes));
            // The menu must recognize an existing directory, skip the roster
            // prompt and resume its seed without creating a solo database.
            string solo = Path.Combine(folder.FullName, "solo.pglite");
            using var restart = new Player("--save", solo, "--seed", "42");
            await restart.Until("Создать игру");
            await restart.Write("6");
            await restart.Write("1");
            await restart.Write("127.0.0.1:0");
            await restart.Until("party.pglite");
            await restart.Write(store.Location);
            await restart.Until($"ревизия {snapshot.Revision} · экран");
            await restart.Until("Пауза.");
            await restart.Exit();
            Assert.False(Path.Exists(solo));
            using var review = new Player("--review", store.Location);
            await review.Until("Разбор отряда");
            await review.Until("Побед 1");
            await review.Exit();
            var reviewed = store.ReadForReview()!;
            Assert.Equal(snapshot.AttemptId, reviewed.Party!.AttemptId);
            Assert.Equal(snapshot.Digest, reviewed.Network!.Digest);
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public async Task HostCannotOverwriteAnExistingSoloSaveOrStartWithoutADatabase()
    {
        var folder = Directory.CreateTempSubdirectory("botd-solo-");
        try
        {
            var store = new SaveStore(Path.Combine(folder.FullName, "mine.pglite"));
            var run = Campaign.Start("Лис", CharacterClassEnum.Shadow, 37);
            store.Write(run);
            using var solo = new Player("--host", "127.0.0.1:0", "--save", store.Location);
            await solo.Exit(2);
            Assert.Equal(run.AttemptId, store.Read()!.AttemptId);
            using var none = new Player("--host", "127.0.0.1:0", "--no-save");
            await none.Exit(2);
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public async Task HostRejectsAFileAndAnUnrelatedDirectoryWithoutAlteringEither()
    {
        var folder = Directory.CreateTempSubdirectory("botd-occupied-");
        try
        {
            var path = Path.Combine(folder.FullName, "party.json");
            File.WriteAllText(path, "{}");
            using var occupied = new Player("--host", "127.0.0.1:0", "--save", path);
            await occupied.Exit(2);
            using var directory = new Player("--host", "127.0.0.1:0", "--save", folder.FullName);
            await directory.Exit(2);
            Assert.Equal(path, Assert.Single(folder.EnumerateFileSystemInfos()).FullName);
            Assert.Equal("{}", File.ReadAllText(path));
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
