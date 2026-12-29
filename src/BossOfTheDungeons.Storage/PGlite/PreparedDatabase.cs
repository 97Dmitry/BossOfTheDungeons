using BossOfTheDungeons.PGlite;

namespace BossOfTheDungeons.Storage.PGlite;

// Initialize on the same volume before the lobby starts accepting requests.
// No player data or ownership marker exists until the first write.
internal sealed class PreparedDatabase : IDisposable
{
    private readonly string _staging;
    private readonly string _destination;
    private bool _published;

    internal PreparedDatabase(string path)
    {
        _destination = path;
        string parent = Path.GetDirectoryName(path) ?? throw new IOException("Неверный путь к базе.");
        Directory.CreateDirectory(parent);
        _staging = Path.Combine(parent, $".botd-{Guid.NewGuid():N}.pglite");
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(_staging);
        else Directory.CreateDirectory(_staging, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        try
        {
            using var db = new PGliteConnection(_staging);
            db.ExecuteScript($"BEGIN;\n{Script("schema")}\n{Script("journal")}\n{Script("chronicle")}\nCOMMIT;");
            if (db.Scalar("SELECT edition FROM storage_format") != SaveDatabase.Edition)
                throw new InvalidDataException("Не удалось создать схему базы PGlite.");
            db.Close();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal void Publish()
    {
        File.WriteAllText(Path.Combine(_staging, SaveDatabase.Marker), SaveDatabase.Edition);
        Directory.Move(_staging, _destination);
        _published = true;
    }

    public void Dispose()
    {
        if (!_published && Directory.Exists(_staging)) Directory.Delete(_staging, recursive: true);
    }

    private static string Script(string name)
    {
        using var stream = typeof(SaveDatabase).Assembly.GetManifestResourceStream($"Save.{name}.sql")
            ?? throw new IOException("Не найдена схема сохранений.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
