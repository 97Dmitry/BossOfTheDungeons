using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BossOfTheDungeons.Infrastructure.Persistence;

// The session owns the physical connection. Pooling would keep a lock (and
// possibly the rollback journal) alive after a handoff or a file rename.
internal sealed class SaveDatabase : IDisposable
{
    private const long ApplicationId = 0x424F5444; // BOTD
    private const long Edition = 3;
    private readonly SqliteConnection _connection;
    private readonly SaveDbContext _context;
    internal JournalRepository Journal { get; }
    internal ChronicleRepository Chronicle { get; }

    internal SaveDatabase(string path, bool initialize = false)
    {
        _connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWrite,
            Cache = SqliteCacheMode.Private,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        }.ToString());
        _context = new SaveDbContext(_connection);
        try
        {
            _connection.Open();
            Execute("PRAGMA trusted_schema = OFF; PRAGMA synchronous = FULL; PRAGMA locking_mode = EXCLUSIVE;");
            // Acquire the file lock now, including for a session opened through
            // another name. Never initialize or change an existing file.
            Execute("BEGIN EXCLUSIVE; COMMIT;");
            if (initialize)
            {
                _context.Database.EnsureCreated();
                Execute($"PRAGMA journal_mode = DELETE; PRAGMA application_id = {ApplicationId}; PRAGMA user_version = {Edition};");
            }
            if (Scalar("PRAGMA application_id") is not ApplicationId ||
                Scalar("PRAGMA user_version") is not Edition)
                throw new InvalidDataException("Этот файл не подходит. Выберите сохранение SQLite текущей версии игры. Для нового похода укажите свободный путь через --save.");
            if (Scalar("PRAGMA journal_mode") is not "delete" || Scalar("PRAGMA synchronous") is not 2L ||
                Scalar("PRAGMA foreign_keys") is not 1L)
                throw new InvalidDataException("Настройки SQLite не позволяют безопасно сохранить поход. Откройте резервную копию или выберите новый файл.");
            Journal = new JournalRepository(_context);
            Chronicle = new ChronicleRepository(_context);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private object? Scalar(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private void Execute(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    internal void Inspect()
    {
        Execute("PRAGMA query_only = ON;");
        if (Scalar("PRAGMA integrity_check") is not "ok" || Scalar("PRAGMA foreign_key_check") != null)
            throw new InvalidDataException("В файле SQLite повреждены данные или связи между записями. Воспользуйтесь резервной копией.");
    }

    internal void Write(Action<SaveDatabase> write)
    {
        using var transaction = _context.Database.BeginTransaction();
        try
        {
            write(this);
            _context.SaveChanges();
            transaction.Commit();
        }
        finally { _context.ChangeTracker.Clear(); }
    }

    public void Dispose()
    {
        try { _context.Dispose(); }
        finally { _connection.Dispose(); }
    }
}
