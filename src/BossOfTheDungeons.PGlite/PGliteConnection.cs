using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace BossOfTheDungeons.PGlite;

/// <summary>One embedded PostgreSQL backend. Callers serialize access for the entire transaction.</summary>
public sealed class PGliteConnection : IDisposable
{
    private sealed record Request(string Sql, string?[] Parameters, bool Script);
    private sealed record Response(string? Value, string? Error, long WalFlushes);

    public long WalFlushes { get; private set; }

    private readonly WorkerRuntime _runtime = new();
    private readonly Process _worker;
    private static readonly UTF8Encoding Utf8 = new(false);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(45);
    private bool _disposed;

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
            _worker.BeginErrorReadLine();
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

    /// <summary>Execute trusted, static DDL, never interpolated data.</summary>
    public void ExecuteScript(string sql) => Send(new(sql, [], true));

    /// <summary>Return the first column as text, or null if absent. Parameters use PostgreSQL $1, $2, …</summary>
    public string? Scalar(string sql, params string?[] parameters) => Send(new(sql, parameters, false));

    private string? Send(Request request)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Response? reply;
        try
        {
            reply = Exchange(request).WaitAsync(Timeout).GetAwaiter().GetResult();
        }
        catch (Exception error) when (error is IOException or TimeoutException or JsonException or InvalidOperationException)
        {
            Abort();
            throw new IOException("Нет подтверждения от PGlite. Проверьте сохранение.", error);
        }
        if (reply != null) WalFlushes = reply.WalFlushes;
        return reply switch
        {
            null => throw new IOException("PGlite не вернул результат запроса."),
            { Error: { } state } => throw new PGliteException(state),
            _ => reply.Value
        };
    }

    private async Task<Response?> Exchange(Request request)
    {
        await _worker.StandardInput.WriteLineAsync(JsonSerializer.Serialize(request)).ConfigureAwait(false);
        var line = await _worker.StandardOutput.ReadLineAsync().ConfigureAwait(false);
        if (line == null) throw new EndOfStreamException();
        return JsonSerializer.Deserialize<Response>(line);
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
        if (_disposed) return true;
        _disposed = true;
        try
        {
            _worker.StandardInput.Close();
            if (_worker.WaitForExit(10000)) return _worker.ExitCode == 0;
            Abort();
            return false;
        }
        catch (IOException)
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

public sealed class PGliteException(string sqlState) : IOException($"Ошибка PostgreSQL ({sqlState}).")
{
    public string SqlState { get; } = sqlState;
}
