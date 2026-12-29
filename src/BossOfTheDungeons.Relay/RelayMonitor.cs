using System.Buffers.Binary;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BossOfTheDungeons.Relay;

// Query the live broker over local IPC. No HTTP endpoint, status file,
// application log or extra TCP listener is exposed to Internet guests.
internal sealed class RelayMonitor : IAsyncDisposable
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(2);
    private const int MaxReply = 4096;
    private readonly CancellationTokenSource _stop = new();
    private readonly FileStream _lease;
    private readonly NamedPipeServerStream _pipe;
    private readonly Task _loop;

    private static (string Name, PipeOptions Options) Endpoint(string directory)
    {
        var local = Path.Combine(directory, "ops", "status.sock");
        // A Linux sockaddr_un has room for 107 bytes and the trailing NUL.
        // For deeper paths use a short owner-only name in the runtime temp directory.
        if (OperatingSystem.IsLinux() && Encoding.UTF8.GetByteCount(local) <= 107)
            return (local, PipeOptions.Asynchronous);
        var path = Path.TrimEndingDirectorySeparator(directory);
        if (OperatingSystem.IsWindows()) path = path.ToUpperInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)));
        return ("botd-relay-" + hash[..32], PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
    }

    internal RelayMonitor(string directory, RelayServer server)
    {
        // RelayIdentity has already verified the private configuration folder.
        // On Linux place IPC under it, outside systemd's private /tmp.
        directory = Path.GetFullPath(directory);
        var ops = Directory.CreateDirectory(Path.Combine(directory, "ops"));
        if (ops.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new UnauthorizedAccessException("Недопустимый каталог диагностики.");
        // Serialize owners even across processes. On Unix .NET reclaims a
        // stale status socket left behind by a crash when opening the pipe.
        _lease = new FileStream(Path.Combine(ops.FullName, "owner"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        try
        {
            var (name, options) = Endpoint(directory);
            _pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, options);
            _loop = ServeAsync(server, _stop.Token);
        }
        catch
        {
            _lease.Dispose();
            throw;
        }
    }

    private async Task ServeAsync(RelayServer server, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            await _pipe.WaitForConnectionAsync(token);
            try
            {
                using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
                stop.CancelAfter(Deadline);
                byte[] payload = JsonSerializer.SerializeToUtf8Bytes(server.Status);
                byte[] prefix = new byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(prefix, payload.Length);
                await _pipe.WriteAsync(prefix, stop.Token);
                await _pipe.WriteAsync(payload, stop.Token);
                // Windows discards unread bytes on Disconnect. Let the client
                // finish its read without waiting on a stalled monitor forever.
                await _pipe.ReadExactlyAsync(prefix.AsMemory(0, 1), stop.Token);
            }
            catch (Exception error) when (error is IOException or OperationCanceledException) { }
            finally
            {
                _pipe.Disconnect();
            }
        }
    }

    internal static async Task<RelayStatus> ReadAsync(string directory, CancellationToken token)
    {
        directory = Path.GetFullPath(directory);
        if (!Directory.Exists(Path.Combine(directory, "ops"))) throw new DirectoryNotFoundException();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        stop.CancelAfter(Deadline);
        var (name, options) = Endpoint(directory);
        await using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, options);
        await pipe.ConnectAsync(stop.Token);
        byte[] prefix = new byte[4];
        await pipe.ReadExactlyAsync(prefix, stop.Token);
        int size = BinaryPrimitives.ReadInt32LittleEndian(prefix);
        if (size is < 1 or > MaxReply) throw new InvalidDataException();
        byte[] bytes = new byte[size];
        await pipe.ReadExactlyAsync(bytes, stop.Token);
        await pipe.WriteAsync(prefix.AsMemory(0, 1), stop.Token);
        var status = JsonSerializer.Deserialize<RelayStatus>(bytes);
        return status is { Traffic: not null } ? status : throw new InvalidDataException();
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        try { await _loop; }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        finally
        {
            _pipe.Dispose();
            _lease.Dispose();
            _stop.Dispose();
        }
    }
}
