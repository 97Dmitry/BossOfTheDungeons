using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace BossOfTheDungeons.Network;

// Quick Tunnels are for explicitly requested tests. An ordinary build, LAN
// game or guest never downloads, unpacks or starts an executable.
internal sealed partial class QuickTunnel : IAsyncDisposable
{
    private static Assembly Assembly => typeof(QuickTunnel).Assembly;
    private static readonly TimeSpan Startup = TimeSpan.FromSeconds(45);
    private readonly Process _worker;

    public static bool Available => Assembly.GetManifestResourceInfo("QuickTunnel.Agent") != null;
    public Uri Address { get; }
    public Task Completion { get; }

    private QuickTunnel(Process worker, Uri address)
    {
        _worker = worker;
        Address = address;
        Completion = worker.WaitForExitAsync();
    }

    public static void PrintNotices(TextWriter writer)
    {
        if (!Available) writer.WriteLine("В этой сборке нет cloudflared.");
        foreach (var name in new[] { "QuickTunnel.Notices", "QuickTunnel.RuntimeLicense", "QuickTunnel.RuntimeNotices" })
        {
            using var stream = Assembly.GetManifestResourceStream(name);
            if (stream == null) continue;
            using var reader = new StreamReader(stream);
            writer.WriteLine(reader.ReadToEnd());
        }
    }

    public static bool IsPublicAddress(Uri address)
    {
        const string suffix = ".trycloudflare.com";
        if (!address.IsAbsoluteUri || address.Scheme != Uri.UriSchemeHttps ||
            address.HostNameType != UriHostNameType.Dns || !address.Host.EndsWith(suffix, StringComparison.Ordinal))
            return false;
        string host = address.Host;
        string label = host[..^suffix.Length];
        // Inspect the original as well as the parsed URI. Never accept extra
        // arguments, credentials, another port, or a normalized-away path.
        return label.Length is > 0 and <= 63 && label[0] != '-' && label[^1] != '-' &&
            label.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') &&
            (address.OriginalString == "https://" + host || address.OriginalString == "https://" + host + "/");
    }

    internal static bool IsLocalOrigin(Uri address)
    {
        if (!address.IsAbsoluteUri || address.Port < 1) return false;
        string root = $"http://127.0.0.1:{address.Port}";
        return address.OriginalString == root || address.OriginalString == root + "/";
    }

    public static async Task<QuickTunnel> StartAsync(Uri local, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!IsLocalOrigin(local)) throw new InvalidOperationException("Для туннеля нужен локальный игровой порт.");
        if (!Available) throw new InvalidOperationException("В этой сборке нет cloudflared.");
        string program = Environment.ProcessPath ?? throw new IOException("Не удалось определить путь игры.");
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false)
        };
        if (Path.GetFileName(program) is "dotnet" or "dotnet.exe")
            start.ArgumentList.Add(Path.GetFullPath(Environment.GetCommandLineArgs()[0]));
        start.ArgumentList.Add("--quick-tunnel-worker");
        Process? worker = null;
        try
        {
            worker = Process.Start(start) ?? throw new IOException();
            // The worker writes only its validated address. Its stdin remains
            // open as a lifetime lease, even after the initial exchange.
            _ = worker.StandardError.BaseStream.CopyToAsync(Stream.Null);
            await worker.StandardInput.WriteLineAsync($"http://127.0.0.1:{local.Port}".AsMemory(), token);
            await worker.StandardInput.FlushAsync(token);
            string? line = await worker.StandardOutput.ReadLineAsync(token).AsTask().WaitAsync(Startup, token);
            if (!Uri.TryCreate(line, UriKind.Absolute, out var address) || !IsPublicAddress(address) || worker.HasExited)
                throw new IOException();
            var tunnel = new QuickTunnel(worker, address);
            worker = null;
            return tunnel;
        }
        catch (Exception error) when (error is IOException or Win32Exception or InvalidOperationException or TimeoutException)
        {
            throw new IOException("Не удалось запустить временный туннель. Проверьте сеть и разрешение на запуск агента.");
        }
        finally
        {
            if (worker != null) await Stop(worker);
        }
    }

    private static async Task Stop(Process worker)
    {
        using (worker)
        {
            try { worker.StandardInput.Close(); }
            catch (IOException) { }
            try { await worker.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5)); }
            catch (TimeoutException)
            {
                Kill(worker);
                await worker.WaitForExitAsync();
            }
        }
    }

    private static void Kill(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) when (process.HasExited) { }
    }

    public ValueTask DisposeAsync() => new(Stop(_worker));

    // The pinned cloudflared release emits each startup table row as one
    // JSON log record. Ignore all other records, including error messages.
    internal static Uri? ParseRow(string line)
    {
        if (line.Length > 4096) return null;
        try
        {
            using var doc = JsonDocument.Parse(line, new JsonDocumentOptions { MaxDepth = 4, AllowDuplicateProperties = false });
            var row = doc.RootElement;
            if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("level", out var level) ||
                level.ValueKind != JsonValueKind.String || !level.ValueEquals("info") ||
                !row.TryGetProperty("message", out var value) || value.ValueKind != JsonValueKind.String) return null;
            string message = value.GetString()!;
            if (message is not ['|', .., '|']) return null;
            return Uri.TryCreate(message[1..^1].Trim(' '), UriKind.Absolute, out var result) && IsPublicAddress(result)
                ? result : null;
        }
        catch (JsonException) { return null; }
    }
}
