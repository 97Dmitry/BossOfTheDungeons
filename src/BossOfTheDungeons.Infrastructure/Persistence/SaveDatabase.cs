using BossOfTheDungeons.Infrastructure.Persistence.PGlite;

namespace BossOfTheDungeons.Infrastructure.Persistence;

// Never let PostgreSQL initialize a directory supplied by somebody else.
internal sealed class SaveDatabase : IDisposable
{
    internal const string Marker = "BOTD_STORAGE";
    internal const string Edition = "1";
    private readonly FileStream _lock;
    internal PGliteConnection Connection { get; }
    internal JournalRepository Journal { get; }
    internal ChronicleRepository Chronicle { get; }

    internal static string Script(string name)
    {
        using var stream = typeof(SaveDatabase).Assembly.GetManifestResourceStream($"Save.{name}.sql")
            ?? throw new IOException("Не найдена схема сохранений.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static void ValidateDirectory(string path)
    {
        string marker = Path.Combine(path, Marker);
        if (!File.Exists(marker) || !File.Exists(Path.Combine(path, "PG_VERSION")) ||
            !File.Exists(Path.Combine(path, "global", "pg_control")))
            throw new IOException("Выберите новую папку или существующую базу игры PGlite.");
    }

    internal SaveDatabase(string path)
    {
        ValidateDirectory(path);
        _lock = new FileStream(Path.Combine(path, Marker), FileMode.Open, FileAccess.Read, FileShare.None);
        try
        {
            if (_lock.Length != 1 || _lock.ReadByte() != Edition[0])
                throw new InvalidDataException("Несовместимый формат базы PGlite.");
            Connection = new PGliteConnection(path);
            if (Connection.Scalar("SELECT edition FROM storage_format") != Edition)
                throw new InvalidDataException("Несовместимая схема базы PGlite.");
            Journal = new JournalRepository(Connection);
            Chronicle = new ChronicleRepository(Connection);
        }
        catch
        {
            try { Connection?.Dispose(); }
            finally { _lock.Dispose(); }
            throw;
        }
    }

    public void Dispose()
    {
        try { Connection.Dispose(); }
        finally { _lock.Dispose(); }
    }
}
