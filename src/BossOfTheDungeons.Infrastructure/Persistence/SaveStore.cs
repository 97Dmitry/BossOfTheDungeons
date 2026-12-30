using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Parties;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BossOfTheDungeons.Infrastructure.Persistence;

public sealed class SaveStore(string path) : ICampaignStore, IPartyStore, IHandoffStore
{
    private readonly Lock _gate = new();
    private Lease? _lease;
    private SaveDatabase? _database;

    public string Location { get; } = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    public static string WatchPath(Uri origin, string player, DateOnly day)
    {
        string id = $"{origin.GetLeftPart(UriPartial.Authority)}\n{player}";
        string profile = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)))[..32];
        return Path.Combine(Path.GetDirectoryName(DefaultPath)!, "Watch", profile,
            FormattableString.Invariant($"{day:yyyy-MM-dd}.sqlite"));
    }

    public static string DefaultPath
    {
        get
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrEmpty(root))
                throw new IOException("Не найдена папка данных пользователя. Укажите файл через --save или запустите игру с --no-save.");
            return Path.Combine(root, "BossOfTheDungeons", "run.sqlite");
        }
    }

    // Reserve the name even before the first save. Opening the main menu or
    // reviewing a missing slot must not create a database.
    public IDisposable OpenSession()
    {
        lock (_gate)
        {
            string path = OperatingSystem.IsWindows() ? Location.ToUpperInvariant() : Location;
            string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)));
            var options = new NamedWaitHandleOptions { CurrentUserOnly = true, CurrentSessionOnly = false };
            var handle = new Mutex(false, "BossOfTheDungeons." + id, options, out bool created);
            if (created) return _lease = new Lease(this, handle);
            handle.Dispose();
            throw new IOException("Этот поход уже открыт. Закройте другую игру, выберите другой файл через --save или запустите с --no-save.");
        }
    }

    private sealed class Lease(SaveStore owner, Mutex handle) : IDisposable
    {
        internal bool? Exists { get; set; }
        internal PreparedDatabase? Pending { get; set; }

        public void Dispose()
        {
            lock (owner._gate)
            {
                if (owner._lease != this) return;
                owner._lease = null;
                try
                {
                    owner.Disconnect();
                    Pending?.Dispose();
                }
                finally { handle.Dispose(); }
            }
        }
    }

    public void PrepareNetwork()
    {
        lock (_gate)
        {
            var session = _lease ?? throw new InvalidOperationException("Сначала откройте сеанс хоста.");
            session.Exists ??= Exists();
            if (!session.Exists.Value)
                session.Pending ??= StorageDiagnostics.Measure(nameof(PrepareNetwork), () =>
                    WithDatabaseErrors(() => new PreparedDatabase(Location)));
        }
    }

    private void Disconnect()
    {
        var database = _database;
        _database = null;
        database?.Dispose();
    }

    private static T WithDatabaseErrors<T>(Func<T> operation)
    {
        try { return operation(); }
        catch (SqliteException error) when (error.SqliteErrorCode is 1 or 11 or 18 or 26)
        {
            throw new InvalidDataException("Не удалось прочитать файл SQLite. Проверьте, что это сохранение игры, или откройте резервную копию.", error);
        }
        catch (Exception error) when (error is SqliteException or DbUpdateException)
        {
            throw new IOException("Не удалось открыть файл SQLite или завершить запись. Проверьте доступ к файлу и свободное место.", error);
        }
        catch (Exception error) when (error is FormatException or InvalidCastException or OverflowException)
        {
            throw new InvalidDataException("В сохранении обнаружены неверные данные. Проверьте файл через --check-save.", error);
        }
    }

    private bool Exists()
    {
        try
        {
            if (File.GetAttributes(Location).HasFlag(FileAttributes.Directory))
                throw new IOException("Путь ведёт к папке. Укажите имя файла SQLite.");
            return true;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }

    private T Access<T>(Func<Lease, T> operation)
    {
        lock (_gate)
        {
            using var lease = _lease == null ? OpenSession() : null;
            var session = _lease!;
            session.Exists ??= Exists();
            try { return WithDatabaseErrors(() => operation(session)); }
            catch
            {
                // A failed commit may require a read-back. Drop both the
                // physical transaction and the cached append position.
                Disconnect();
                throw;
            }
        }
    }

    private SaveDatabase Database => _database ??= new SaveDatabase(Location);

    private T Load<T>(Func<SaveDatabase, T> read, T missing, [CallerMemberName] string operation = "") =>
        StorageDiagnostics.Measure(operation, () => Access(session => session.Exists == true ? read(Database) : missing));

    private void Save(Action<SaveDatabase> write, [CallerMemberName] string operation = "") =>
        StorageDiagnostics.Measure(operation, () => Access(session =>
        {
            if (session.Exists == true) Database.Write(write);
            else
            {
                if (Path.Exists(Location))
                    throw new IOException("По этому пути уже появился файл. Откройте поход заново или выберите другое имя.");
                using var prepared = session.Pending ?? new PreparedDatabase(Location);
                session.Pending = null;
                var cursor = prepared.Publish(write);
                session.Exists = true;
                Database.Journal.Cursor = cursor;
            }
            return true;
        }));

    public Campaign? Read() => Load(db => db.Journal.ReadSolo(), null);
    public PartyCampaign? ReadParty() => Load(db => db.Journal.ReadParty(), null);
    public NetworkJournal? ReadNetwork() => Load(db => db.Journal.ReadNetwork(), null);
    public SavedRun? ReadForReview() => Load(db => db.Journal.ReadForReview(), null);
    public RunBook ReadChronicle() => Load(db => db.Chronicle.Read(), RunBook.Empty);

    public SaveInspection CheckIntegrity()
    {
        using var session = OpenSession();
        if (!Load(db => { db.Inspect(); return true; }, false))
            throw new InvalidDataException("Нет сохранённого похода.");
        return SaveInspection.InspectOpenSession(this);
    }

    public void Write(Campaign run) => Save(db => db.Journal.Write(run));
    public void WriteParty(PartyCampaign run) => Save(db => db.Journal.Write(run));
    public void CreateNetwork(NetworkJournal journal) => Save(db => db.Journal.WriteNetwork(journal, createOnly: true));
    public void WriteNetwork(NetworkJournal journal) => Save(db => db.Journal.WriteNetwork(journal, createOnly: false));
    public void WriteChronicle(RunBook book) => Save(db => db.Chronicle.Write(book));
}
