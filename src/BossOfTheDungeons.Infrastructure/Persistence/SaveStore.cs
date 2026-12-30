using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Parties;
using BossOfTheDungeons.Infrastructure.Persistence.Serialization;

namespace BossOfTheDungeons.Infrastructure.Persistence;

public sealed class SaveStore(string path) : ICampaignStore, IPartyStore, IHandoffStore
{
    private readonly Lock _gate = new();
    private Lease? _lease;
    private SaveDatabase? _database;

    public string Location { get; } = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    public static string DefaultPath
    {
        get
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrEmpty(root))
                throw new IOException("Нет папки данных пользователя. Укажите --save ПУТЬ или --no-save.");
            return Path.Combine(root, "BossOfTheDungeons", "run.pglite");
        }
    }

    // Reserve the name even before the first save. Opening the main menu or
    // reviewing a missing slot must not create either a worker or a database.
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
            throw new IOException("Этот поход уже открыт. Укажите другой --save ПУТЬ или запустите с --no-save.");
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
                session.Pending ??= StorageDiagnostics.Measure(nameof(PrepareNetwork), () => new PreparedDatabase(Location));
        }
    }

    private void Disconnect()
    {
        var database = _database;
        _database = null;
        database?.Dispose();
    }

    private T Access<T>(bool create, Func<SaveDatabase, T> use, T missing)
    {
        lock (_gate)
        {
            using var lease = _lease == null ? OpenSession() : null;
            var session = _lease!;
            session.Exists ??= Exists();
            if (!create && !session.Exists.Value) return missing;
            try
            {
                if (!session.Exists.Value)
                {
                    if (Path.Exists(Location))
                        throw new IOException("Путь к новой базе уже занят. Откройте поход заново.");
                    using var prepared = session.Pending ?? new PreparedDatabase(Location);
                    session.Pending = null;
                    prepared.Publish();
                    session.Exists = true;
                }
                return use(_database ??= new SaveDatabase(Location));
            }
            catch (IOException)
            {
                // A failed worker may have committed the last operation.
                // Reopen for verification instead of retrying against stale state.
                Disconnect();
                throw;
            }
        }
    }

    private bool Exists()
    {
        try
        {
            if (!File.GetAttributes(Location).HasFlag(FileAttributes.Directory))
                throw new InvalidDataException("Нужен каталог PGlite. Файлы сохранений не поддерживаются.");
            SaveDatabase.ValidateDirectory(Location);
            return true;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }

    private T Load<T>(Func<SaveDatabase, T> read, T missing, [CallerMemberName] string operation = "") =>
        StorageDiagnostics.Measure(operation, () => Access(false, read, missing));

    private void Save(Action<SaveDatabase> write, [CallerMemberName] string operation = "") =>
        StorageDiagnostics.Measure(operation, () => Access(true, db =>
        {
            write(db);
            return true;
        }, false));

    public Campaign? Read() => Load(db => db.Journal.Read(Replay.Read), null);
    public PartyCampaign? ReadParty() => Load(db => db.Journal.Read(PartyReplay.Read), null);
    public NetworkJournal? ReadNetwork() => Load(db => db.Journal.Read(NetworkJournalJson.Read), null);
    public SavedRun? ReadForReview() => Load(db => db.Journal.Read(Replay.ReadForReview), null);
    public RunBook ReadChronicle() => Load(db => db.Chronicle.Read(), RunBook.Empty);

    /// <summary>Inspect the SQL store and both replays under a single exclusive lease.</summary>
    public SaveInspection CheckIntegrity()
    {
        using var session = OpenSession();
        string? failure = Load(db =>
        {
            // This lease owns a dedicated worker. Keep the aggregate views and
            // codec reads read-only too, until the worker exits with the lease.
            db.Connection.ExecuteScript("SET SESSION CHARACTERISTICS AS TRANSACTION READ ONLY");
            return db.Connection.Scalar(SaveDatabase.Script("inspect"));
        }, "campaign");
        if (failure != "ok")
            throw new InvalidDataException(failure switch
            {
                "durability" => "Нарушены настройки надёжной записи PostgreSQL и WAL.",
                "campaign" => "Нет сохранённого похода.",
                "roster" => "Повреждён состав отряда.",
                "journal" => "Тип похода, владелец или длина журнала не совпадают.",
                "decisions" => "Нарушен порядок или тип решений похода.",
                "commits" => "Нарушены ревизии или связи сетевых решений.",
                _ => "Не удалось проверить целостность базы PGlite."
            });
        return SaveInspection.InspectOpenSession(this);
    }

    public void Write(Campaign run) => Save(db => db.Journal.Write(run));
    public void WriteParty(PartyCampaign run) => Save(db => db.Journal.Write(run));
    public void CreateNetwork(NetworkJournal journal) => Save(db => db.Journal.WriteNetwork(journal, createOnly: true));
    public void WriteNetwork(NetworkJournal journal) => Save(db => db.Journal.WriteNetwork(journal, createOnly: false));
    public void WriteChronicle(RunBook book) => Save(db => db.Chronicle.Write(book));
}
