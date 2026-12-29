using System.Security.Cryptography;
using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Watch;
using Dapper;
using Npgsql;

namespace BossOfTheDungeons.Postgres;

public sealed partial class WatchDatabase(string connectionString) : IWatchStore, IAsyncDisposable
{
    private readonly NpgsqlDataSource _pool = NpgsqlDataSource.Create(connectionString);
    public ValueTask DisposeAsync() => _pool.DisposeAsync();

    public async Task InitializeAsync(CancellationToken token)
    {
        await using var db = await _pool.OpenConnectionAsync(token);
        await using var transaction = await db.BeginTransactionAsync(token);
        using var resource = typeof(WatchDatabase).Assembly.GetManifestResourceStream("Watch.schema.sql")!;
        using var reader = new StreamReader(resource);
        await db.ExecuteAsync(new CommandDefinition(await reader.ReadToEndAsync(token),
            transaction: transaction, cancellationToken: token));
        await transaction.CommitAsync(token);
    }

    public async Task<bool> ReadyAsync(CancellationToken token)
    {
        await using var db = await _pool.OpenConnectionAsync(token);
        return await db.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT to_regclass('watch.best') IS NOT NULL", cancellationToken: token));
    }

    public async Task<bool> RegisterAsync(string alias, byte[] keyHash, CancellationToken token)
    {
        if (!Character.ValidName(alias) || alias.Trim() != alias) throw new ArgumentException("Недопустимый псевдоним.");
        await using var db = await _pool.OpenConnectionAsync(token);
        return await db.ExecuteAsync(new CommandDefinition("""
            INSERT INTO watch.players(alias, key_hash) VALUES (@alias, @keyHash)
            ON CONFLICT DO NOTHING
            """, new { alias, keyHash }, cancellationToken: token)) == 1;
    }

    public async Task<bool> RevokeAsync(string alias, CancellationToken token)
    {
        await using var db = await _pool.OpenConnectionAsync(token);
        return await db.ExecuteAsync(new CommandDefinition(
            "UPDATE watch.players SET enabled = false WHERE alias = @alias AND enabled",
            new { alias }, cancellationToken: token)) == 1;
    }

    public async Task<string?> AuthenticateAsync(byte[] keyHash, CancellationToken token)
    {
        await using var db = await _pool.OpenConnectionAsync(token);
        return await db.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT alias FROM watch.players WHERE key_hash = @keyHash AND enabled",
            new { keyHash }, cancellationToken: token));
    }

    private sealed class Row
    {
        public Guid Attempt { get; set; }
        public int Day { get; set; }
        public string State { get; set; } = "";
        public byte[] Fingerprint { get; set; } = [];
        public int Floors { get; set; }
        public int Seals { get; set; }
        public int Ticks { get; set; }
        public int Points { get; set; }
        public int Damage { get; set; }

        public WatchReceipt Receipt()
        {
            var state = Enum.Parse<ReceiptState>(State);
            return new(Attempt, DateOnly.FromDayNumber(Day), state,
                state == ReceiptState.Verified ? new WatchScore(Floors, Seals, Ticks, Points, Damage) : null);
        }
    }

    private const string Lookup = """
        SELECT attempt, day, state, fingerprint, floors, seals, ticks, points, damage
        FROM watch.entries WHERE player = @player AND attempt = @attempt
        """;

    public async Task<WatchReceipt?> LookupAsync(string player, Guid attempt, CancellationToken token)
    {
        await using var db = await _pool.OpenConnectionAsync(token);
        return (await db.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(Lookup,
            new { player, attempt }, cancellationToken: token)))?.Receipt();
    }

    public async Task<AdmissionResult> AdmitAsync(Submission entry, DateOnly today, CancellationToken token)
    {
        var fingerprint = SHA256.HashData(entry.Payload);
        var args = new { entry.Player, entry.Attempt, Day = entry.Day.DayNumber, entry.Payload, fingerprint };
        await using var db = await _pool.OpenConnectionAsync(token);
        await using var tx = await db.BeginTransactionAsync(token);
        CommandDefinition Query(string sql) => new(sql, args, tx, cancellationToken: token);

        // A retry across midnight must still receive its original receipt.
        // Lock only the submitting account, including its admission budget.
        if (await db.QuerySingleOrDefaultAsync<string>(Query(
            "SELECT alias FROM watch.players WHERE alias = @Player AND enabled FOR UPDATE")) == null)
            return new(Admission.Disabled);
        var prior = await db.QuerySingleOrDefaultAsync<Row>(Query(Lookup));
        if (prior != null)
            return prior.Day == args.Day && prior.Fingerprint.AsSpan().SequenceEqual(fingerprint)
                ? new(Admission.Duplicate, prior.Receipt()) : new(Admission.Conflict);
        if (entry.Day != today) return new(Admission.Expired);
        if (await db.ExecuteScalarAsync<bool>(Query("""
            SELECT count(*) >= 64 OR count(*) FILTER (WHERE state = 'Pending') >= 3
            FROM watch.entries WHERE player = @Player AND day = @Day
            """))) return new(Admission.Full);

        await db.ExecuteAsync(Query("""
            INSERT INTO watch.entries (player, attempt, day, payload, fingerprint)
            VALUES (@Player, @Attempt, @Day, @Payload, @fingerprint)
            """));
        await tx.CommitAsync(token);
        return new(Admission.Created, new(entry.Attempt, today, ReceiptState.Pending, null));
    }
}
