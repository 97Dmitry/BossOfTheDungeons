namespace BossOfTheDungeons.Infrastructure.Persistence;

// Prepare on the destination volume. Even the first checkpoint is committed
// and closed before the file becomes visible under the requested name.
internal sealed class PreparedDatabase : IDisposable
{
    private readonly string _staging;
    private readonly string _destination;
    private bool _published;

    internal PreparedDatabase(string path)
    {
        _destination = path;
        string parent = Path.GetDirectoryName(path) ?? throw new IOException("Не удалось определить папку сохранения. Укажите полный путь к файлу.");
        Directory.CreateDirectory(parent);
        _staging = Path.Combine(parent, $".botd-{Guid.NewGuid():N}.sqlite");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (new FileStream(_staging, options)) { }
        try
        {
            using var db = new SaveDatabase(_staging, initialize: true);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal JournalCursor? Publish(Action<SaveDatabase> write)
    {
        JournalCursor? cursor;
        using (var db = new SaveDatabase(_staging))
        {
            db.Write(write);
            cursor = db.Journal.Cursor;
        }
        File.Move(_staging, _destination, overwrite: false);
        _published = true;
        return cursor;
    }

    public void Dispose()
    {
        if (!_published) File.Delete(_staging);
    }
}
