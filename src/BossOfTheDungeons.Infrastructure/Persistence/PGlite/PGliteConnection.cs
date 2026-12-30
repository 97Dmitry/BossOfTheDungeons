using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Infrastructure.Persistence.PGlite;

/// <summary>One embedded PostgreSQL backend. Callers serialize access for the entire transaction.</summary>
internal sealed class PGliteConnection : IDisposable
{
    private sealed record Request(long Id, string Sql, string?[] Parameters, bool Script);
    private sealed record Response(long Id, string? Value, string? Error, long WalFlushes);

    // One length-prefixed UTF-8 frame per command and reply. Leave room for
    // escaping and SQL whitespace around a compact 4 MiB game document.
    private const int MaxFrame = 16 * 1024 * 1024;
    private static readonly JsonSerializerOptions Protocol = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        MaxDepth = 4
    };

    public long WalFlushes { get; private set; }

    private readonly WorkerRuntime _runtime = new();
    private readonly Process _worker;
    private static readonly UTF8Encoding Utf8 = new(false);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(45);
    private long _sequence;
    private bool _disposed, _closed, _failed;

    public PGliteConnection(string directory)
    {
        try
        {
            var start = new ProcessStartInfo(_runtime.Executable)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(_runtime.Script)!,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = Utf8,
                StandardOutputEncoding = Utf8,
                ArgumentList = { _runtime.Script, Path.GetFullPath(directory) }
            };
            start.Environment.Remove("NODE_OPTIONS");
            start.Environment.Remove("NODE_PATH");
            _worker = Process.Start(start) ?? throw new IOException("Не удалось запустить PGlite.");
            _ = DrainErrors(_worker.StandardError.BaseStream);
        }
        catch (Exception error)
        {
            _runtime.Dispose();
            string detail = _runtime.Executable == "node"
                ? "Для сборки из исходников нужен Node.js 24."
                : "Проверьте права на запуск программ из временного каталога.";
            throw new IOException("Не удалось запустить PGlite. " + detail, error);
        }
    }

    private static async Task DrainErrors(Stream source)
    {
        // Never accumulate an unbounded line or expose a worker stack trace.
        try { await source.CopyToAsync(Stream.Null).ConfigureAwait(false); }
        catch (Exception error) when (error is IOException or ObjectDisposedException) { }
    }

    /// <summary>Execute trusted, static DDL, never interpolated data.</summary>
    public void ExecuteScript(string sql) => Send(sql, [], true);

    /// <summary>Return the first column as text, or null if absent. Parameters use PostgreSQL $1, $2, …</summary>
    public string? Scalar(string sql, params string?[] parameters) => Send(sql, parameters, false);

    private string? Send(string sql, string?[] parameters, bool script)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_failed) throw new IOException("Сеанс PGlite завершён после ошибки связи.");
        if (sql.Length + parameters.Sum(value => (long)(value?.Length ?? 0)) > MaxFrame)
            throw new InvalidDataException("Слишком большой запрос к PGlite.");
        long id = _sequence + 1;
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new Request(id, sql, parameters, script), Protocol);
        if (payload.Length > MaxFrame) throw new InvalidDataException("Слишком большой запрос к PGlite.");
        _sequence = id;
        Response reply;
        try
        {
            reply = Exchange(payload).WaitAsync(Timeout).GetAwaiter().GetResult();
            if (reply.Id != id || reply.WalFlushes < WalFlushes ||
                reply.Error is { } state && (reply.Value != null || state.Length != 5 ||
                    !state.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c))))
                throw new InvalidDataException("Неверное подтверждение PGlite.");
        }
        catch (Exception error) when (error is IOException or TimeoutException or JsonException or InvalidOperationException or InvalidDataException)
        {
            _failed = true;
            Abort();
            throw new IOException("Нет подтверждения от PGlite. Проверьте сохранение.", error);
        }
        WalFlushes = reply.WalFlushes;
        if (reply.Error != null) throw new PGliteException(reply.Error);
        return reply.Value;
    }

    private async Task<Response> Exchange(byte[] payload)
    {
        var input = _worker.StandardInput.BaseStream;
        var output = _worker.StandardOutput.BaseStream;
        byte[] prefix = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(prefix, payload.Length);
        await input.WriteAsync(prefix).ConfigureAwait(false);
        await input.WriteAsync(payload).ConfigureAwait(false);
        await input.FlushAsync().ConfigureAwait(false);
        await output.ReadExactlyAsync(prefix).ConfigureAwait(false);
        int size = BinaryPrimitives.ReadInt32LittleEndian(prefix);
        if (size is < 1 or > MaxFrame) throw new InvalidDataException("Неверный размер ответа PGlite.");
        var response = new byte[size];
        await output.ReadExactlyAsync(response).ConfigureAwait(false);
        return JsonSerializer.Deserialize<Response>(response, Protocol) ?? throw new InvalidDataException();
    }

    private void Abort()
    {
        try
        {
            if (!_worker.HasExited) _worker.Kill();
            _worker.WaitForExit(5000);
        }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
    }

    public void Close()
    {
        if (!Stop()) throw new IOException("Не удалось подтвердить закрытие PGlite.");
    }

    public void Dispose() => Stop();

    private bool Stop()
    {
        if (_disposed) return _closed;
        _disposed = true;
        try
        {
            _worker.StandardInput.Close();
            if (_worker.WaitForExit(10000)) return _closed = !_failed && _worker.ExitCode == 0;
            Abort();
            return false;
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or Win32Exception)
        {
            Abort();
            return false;
        }
        finally
        {
            _worker.Dispose();
            _runtime.Dispose();
        }
    }
}

internal sealed class PGliteException(string sqlState) : IOException($"Ошибка PostgreSQL ({sqlState}).")
{
    public string SqlState { get; } = sqlState;
}
