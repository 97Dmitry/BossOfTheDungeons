using System.Security.Cryptography;
using System.Text;

namespace BossOfTheDungeons.Persistence;

internal sealed class SaveStore(string path)
{
    private const int MaxBytes = 4 * 1024 * 1024;
    public string FilePath { get; } = Path.GetFullPath(path);
    public static string DefaultPath
    {
        get
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrEmpty(root))
                throw new IOException("Нет папки данных пользователя. Укажите --save ПУТЬ или --no-save.");
            return Path.Combine(root, "BossOfTheDungeons", "run.v13.json");
        }
    }

    // Hold the name for the entire read/play/write cycle, even before the first save exists.
    public IDisposable OpenSession()
    {
        string path = OperatingSystem.IsWindows() ? FilePath.ToUpperInvariant() : FilePath;
        string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)));
        var options = new NamedWaitHandleOptions { CurrentUserOnly = true, CurrentSessionOnly = false };
        var handle = new Mutex(false, "BossOfTheDungeons." + id, options, out bool created);
        if (created) return handle;
        handle.Dispose();
        throw new IOException("Этот поход уже открыт. Укажите другой --save ПУТЬ или запустите с --no-save.");
    }

    public Campaign? Read()
    {
        try
        {
            using var stream = File.OpenRead(FilePath);
            if (stream.Length > MaxBytes) throw new InvalidDataException("Журнал слишком велик.");
            return Replay.Read(stream);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public void Write(Campaign run)
    {
        string directory = Path.GetDirectoryName(FilePath) ?? throw new IOException("Неверный путь.");
        Directory.CreateDirectory(directory);
        string temporary = Path.Combine(directory, Path.GetRandomFileName());
        bool created = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                Replay.Write(stream, run);
                if (stream.Length > MaxBytes) throw new InvalidDataException("Журнал слишком велик.");
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, FilePath, overwrite: true);
            created = false;
        }
        finally
        {
            if (created) File.Delete(temporary);
        }
    }
}
