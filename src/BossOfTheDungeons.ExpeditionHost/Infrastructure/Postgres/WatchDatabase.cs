using System.Security.Cryptography;
using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Domain.Watch;
using Dapper;
using Npgsql;

namespace BossOfTheDungeons.ExpeditionHost.Infrastructure.Postgres;

internal sealed partial class WatchDatabase(NpgsqlDataSource pool) : IWatchStore
{
    public static async Task InitializeAsync(NpgsqlDataSource source, CancellationToken token)
    {
        await using var db = await source.OpenConnectionAsync(token);
        await using var transaction = await db.BeginTransactionAsync(token);
        using var resource = typeof(WatchDatabase).Assembly.GetManifestResourceStream("Watch.schema.sql")!;
        using var reader = new StreamReader(resource);
        await db.ExecuteAsync(new CommandDefinition(await reader.ReadToEndAsync(token),
            transaction: transaction, cancellationToken: token));
        await transaction.CommitAsync(token);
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
        await using var db = await pool.OpenConnectionAsync(token);
        return (await db.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(Lookup,
            new { player, attempt }, cancellationToken: token)))?.Receipt();
    }

    public async Task<AdmissionResult> AdmitAsync(Submission entry, DateOnly today, CancellationToken token)
    {
        var fingerprint = SHA256.HashData(entry.Payload);
        var args = new { entry.Player, entry.Attempt, Day = entry.Day.DayNumber, entry.Payload, fingerprint };
        await using var db = await pool.OpenConnectionAsync(token);
        await using var tx = await db.BeginTransactionAsync(token);
        CommandDefinition Query(string sql) => new(sql, args, tx, cancellationToken: token);

        // A retry across midnight must still receive its original receipt.
        // Lock only the submitting account, including its admission budget.
        if (await db.QuerySingleOrDefaultAsync<string>(Query(
            "SELECT alias FROM watch.players WHERE alias = @Player AND enabled FOR UPDATE")) == null)
            return new(Admission.Disabled);
        var previous = await db.QuerySingleOrDefaultAsync<Row>(Query(Lookup));
        PriorSubmission? prior = previous == null ? null
            : new(previous.Receipt(), previous.Fingerprint.AsSpan().SequenceEqual(fingerprint));
        var counts = default(SubmissionCounts);
        if (prior == null)
        {
            var (total, pending) = await db.QuerySingleAsync<(long, long)>(Query("""
                SELECT count(*), count(*) FILTER (WHERE state = 'Pending')
                FROM watch.entries WHERE player = @Player AND day = @Day
                """));
            counts = new(total, pending);
        }
        var result = AdmissionPolicy.Decide(entry, today, prior, counts);
        if (result.Outcome != Admission.Created) return result;

        await db.ExecuteAsync(Query("""
            INSERT INTO watch.entries (player, attempt, day, payload, fingerprint)
            VALUES (@Player, @Attempt, @Day, @Payload, @fingerprint)
            """));
        await tx.CommitAsync(token);
        return result;
    }
}
