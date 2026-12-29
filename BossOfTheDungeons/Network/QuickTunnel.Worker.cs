using System.ComponentModel;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace BossOfTheDungeons.Network;

internal sealed partial class QuickTunnel
{
    // Pinned upstream binaries from cloudflare/cloudflared 2026.12.2.
    private const string LinuxHash = "758796d8fdea3c095a6899865e50a7a80b99d12d63a6e0e881ac14dcb1da51c2";
    private const string WindowsHash = "6957105acaf646bd45a85f651057bde93738a7124dc41d6324f8abfe530a7264";

    // The parent owns the only write end of the pipe. A crash or forced
    // termination closes that handle too, so this supervisor can reap the
    // agent and remove its working directory independently of the game.
    public static async Task<int> RunWorkerAsync()
    {
        if (!Available || !Console.IsInputRedirected || !Console.IsOutputRedirected) return 2;
        using var stop = new CancellationTokenSource();
        void Cancel(object? sender, ConsoleCancelEventArgs args)
        {
            args.Cancel = true;
            stop.Cancel();
        }

        Console.CancelKeyPress += Cancel;
        DirectoryInfo? folder = null;
        try
        {
            var origin = await Task.Run(Console.ReadLine).WaitAsync(Startup, stop.Token);
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var local) || !IsLocalOrigin(local)) return 2;
            var closed = Task.Run(Console.ReadLine);
            folder = Directory.CreateTempSubdirectory("botd-tunnel-");
            if (OperatingSystem.IsWindows())
            {
                using var owner = WindowsIdentity.GetCurrent();
                var acl = new DirectorySecurity();
                acl.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
                acl.AddAccessRule(new FileSystemAccessRule(owner.User!, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                folder.SetAccessControl(acl);
            }
            using var binary = Assembly.GetManifestResourceStream("QuickTunnel.Agent")!;
            string path = Extract(folder, binary, OperatingSystem.IsWindows() ? WindowsHash : LinuxHash);
            if (closed.IsCompleted) return 0;
            using var agent = Process.Start(Agent(path, local)) ?? throw new IOException();
            await Supervise(agent, closed, Console.Out, Startup, stop.Token);
            return 0;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or Win32Exception or UnauthorizedAccessException
            or TimeoutException or OperationCanceledException or InvalidOperationException or CryptographicException)
        {
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= Cancel;
            if (folder != null) folder.Delete(recursive: true);
        }
    }

    internal static string Extract(DirectoryInfo folder, Stream binary, string hash)
    {
        string path = Path.Combine(folder.FullName, OperatingSystem.IsWindows() ? "cloudflared.exe" : "cloudflared");
        using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
        {
            binary.CopyTo(file);
            file.Position = 0;
            if (!SHA256.HashData(file).AsSpan().SequenceEqual(Convert.FromHexString(hash)))
                throw new InvalidDataException("Проверка вложенного агента не пройдена.");
        }
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        return path;
    }

    internal static ProcessStartInfo Agent(string path, Uri local)
    {
        if (!IsLocalOrigin(local)) throw new ArgumentException("Неверный адрес игрового порта.", nameof(local));
        string directory = Path.GetDirectoryName(path)!;
        string config = Path.Combine(directory, "config.yml");
        using (var file = new FileStream(config, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            file.Write("{}\n"u8);
        var start = new ProcessStartInfo(path)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            ArgumentList =
            {
                "tunnel", "--no-autoupdate", "--config", config, "--metrics", "127.0.0.1:0",
                "--management-diagnostics=false", "--output", "json", "--url", $"http://127.0.0.1:{local.Port}"
            }
        };
        // Do not import a named tunnel, account token, custom endpoints or
        // logging settings from the user's existing cloudflared installation.
        start.Environment.Clear();
        foreach (var key in new[] { "SystemRoot", "WINDIR", "SSL_CERT_FILE", "SSL_CERT_DIR",
            "HTTP_PROXY", "HTTPS_PROXY", "NO_PROXY", "http_proxy", "https_proxy", "no_proxy" })
            if (Environment.GetEnvironmentVariable(key) is { } value) start.Environment[key] = value;
        foreach (var key in new[] { "HOME", "USERPROFILE", "APPDATA", "TMP", "TEMP", "TMPDIR" })
            start.Environment[key] = directory;
        return start;
    }

    internal static async Task Supervise(Process agent, Task parentClosed, TextWriter address,
        TimeSpan timeout, CancellationToken token)
    {
        var ready = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task Drain(StreamReader stream)
        {
            while (await stream.ReadLineAsync() is { } line)
                if (!ready.Task.IsCompleted && ParseRow(line) is { } uri) ready.TrySetResult(uri);
        }

        var stdout = Drain(agent.StandardOutput);
        var stderr = Drain(agent.StandardError);
        var exited = agent.WaitForExitAsync();
        try
        {
            agent.StandardInput.Close();
            var first = await Task.WhenAny(ready.Task, parentClosed, exited).WaitAsync(timeout, token);
            if (first != ready.Task || exited.IsCompleted || parentClosed.IsCompleted) return;
            await address.WriteLineAsync((await ready.Task).AbsoluteUri);
            await address.FlushAsync(token);
            await Task.WhenAny(parentClosed, exited).WaitAsync(token);
        }
        finally
        {
            Kill(agent);
            await Task.WhenAll(exited, stdout, stderr);
        }
    }
}
