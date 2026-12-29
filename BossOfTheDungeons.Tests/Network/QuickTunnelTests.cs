using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using BossOfTheDungeons.Network;

namespace BossOfTheDungeons.Tests.Network;

public sealed class QuickTunnelTests
{
    private const string Public = "https://four-words-lan-trial.trycloudflare.com";
    private const string Local = "http://127.0.0.1:51312";

    private static string Row(string text, string level = "info") =>
        JsonSerializer.Serialize(new { level, message = $"|  {text}   |" });

    [Fact]
    public void ReadOnlyTheAddressRowInTheProvidersJsonTable()
    {
        Assert.Equal(Public + "/", QuickTunnel.ParseRow(Row(Public))?.AbsoluteUri);
        Assert.True(QuickTunnel.IsPublicAddress(new(Public + "/")));
        Assert.Null(QuickTunnel.ParseRow(Row(Public, "error")));
        Assert.Null(QuickTunnel.ParseRow(Row("Visit " + Public)));
        Assert.Null(QuickTunnel.ParseRow(Row(Public + " --other")));
        Assert.Null(QuickTunnel.ParseRow(Row(Public + "\n")));
        Assert.Null(QuickTunnel.ParseRow(Public));
        Assert.Null(QuickTunnel.ParseRow("{"));
        Assert.Null(QuickTunnel.ParseRow("[1]"));
        Assert.Null(QuickTunnel.ParseRow(new string(' ', 4096) + Row(Public)));
    }

    [Theory]
    [InlineData("http://x.trycloudflare.com")]
    [InlineData("https://x.trycloudflare.com:444/")]
    [InlineData("https://trycloudflare.com/")]
    [InlineData("https://one.two.trycloudflare.com/")]
    [InlineData("https://x.trycloudflare.com.example.org/")]
    [InlineData("https://evil@x.trycloudflare.com/")]
    [InlineData("https://x.trycloudflare.com/../")]
    [InlineData("https://x.trycloudflare.com/#")]
    [InlineData("https://x.trycloudflare.com/?url=test")]
    [InlineData("https://x.trycloudflare.com/\r\n")]
    [InlineData("https://-invalid.trycloudflare.com")]
    [InlineData("https://a_b.trycloudflare.com")]
    public void InvitationsAreRestrictedToCanonicalQuickTunnelOrigins(string value)
    {
        Assert.False(QuickTunnel.IsPublicAddress(new Uri(value)));
        Assert.Null(QuickTunnel.ParseRow(Row(value)));
    }

    [Theory]
    [InlineData("http://0.0.0.0:5123/")]
    [InlineData("http://192.168.10.1:5123/")]
    [InlineData("http://127.0.0.1:0/")]
    [InlineData("http://127.0.0.1:5123/service")]
    [InlineData("http://127.0.0.1:5123/?cmd=abc")]
    [InlineData("http://localhost:5123/")]
    [InlineData("https://127.0.0.1:5123/")]
    public async Task OnlyTheHostsPrivateHttpListenerCanBeForwarded(string value)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            QuickTunnel.StartAsync(new Uri(value), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ExtractionVerifiesTheFileAndDoesNotReuseAnotherExecutable()
    {
        var folder = Directory.CreateTempSubdirectory("botd-test-agent-");
        try
        {
            byte[] binary = "verified binary fixture"u8.ToArray();
            string digest = Convert.ToHexString(SHA256.HashData(binary));
            using var source = new MemoryStream(binary);
            string file = QuickTunnel.Extract(folder, source, digest);
            Assert.Equal(binary, File.ReadAllBytes(file));
            if (!OperatingSystem.IsWindows())
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserExecute, File.GetUnixFileMode(file));
            Assert.Throws<IOException>(() => QuickTunnel.Extract(folder, source, digest));
            using var changed = new MemoryStream("modified"u8.ToArray());
            Assert.Throws<InvalidDataException>(() => QuickTunnel.Extract(folder.CreateSubdirectory("bad"), changed, digest));

            var command = QuickTunnel.Agent(file, new Uri(Local));
            Assert.False(command.UseShellExecute);
            Assert.Equal(file, command.FileName);
            Assert.Equal(folder.FullName, command.WorkingDirectory);
            Assert.DoesNotContain("TUNNEL_TOKEN", command.Environment.Keys);
            Assert.Contains("--no-autoupdate", command.ArgumentList);
            Assert.Contains("127.0.0.1:0", command.ArgumentList);
            Assert.Equal(Local, command.ArgumentList[^1]);
            Assert.Equal("{}", File.ReadAllText(Path.Combine(folder.FullName, "config.yml")).Trim());
        }
        finally { folder.Delete(true); }
    }

    // Exercise the real child process, pipes, timeout and cleanup. The local
    // file follower emits the same table as the agent without opening a socket.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SupervisorStopsTheChildOnParentExitOrTimeout(bool ready)
    {
        if (!OperatingSystem.IsLinux()) return;
        var folder = Directory.CreateTempSubdirectory("botd-test-agent-");
        try
        {
            string file = Path.Combine(folder.FullName, "fixture.json");
            File.WriteAllLines(file, ["private diagnostic", Row(ready ? Public : "https://example.com")]);
            using var process = Process.Start(new ProcessStartInfo("/usr/bin/tail")
            {
                UseShellExecute = false,
                ArgumentList = { "-f", file },
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            })!;
            using var writer = new AddressWriter();
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var task = QuickTunnel.Supervise(process, closed.Task, writer,
                ready ? TimeSpan.FromSeconds(10) : TimeSpan.FromMilliseconds(150), TestContext.Current.CancellationToken);
            if (ready)
            {
                var address = await writer.Sent.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                Assert.Equal(Public + "/", address);
                Assert.False(process.HasExited);
                closed.SetResult();
                await task;
            }
            else
            {
                await Assert.ThrowsAsync<TimeoutException>(() => task);
                Assert.False(writer.Sent.Task.IsCompleted);
            }
            Assert.True(process.HasExited);
        }
        finally { folder.Delete(true); }
    }

    private sealed class AddressWriter : StringWriter
    {
        public TaskCompletionSource<string?> Sent { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override Task WriteLineAsync(string? value)
        {
            Sent.SetResult(value);
            return Task.CompletedTask;
        }
    }
}
