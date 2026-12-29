using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Domain.Watch;
using Dapper;

namespace BossOfTheDungeons.ExpeditionHost.Infrastructure.Postgres;

internal sealed partial class WatchDatabase
{
    private sealed record Job(string Player, Guid Attempt, int Day, byte[] Payload);
    private sealed record Rank(string Player, int Points, int Floors, int Seals, int Ticks, int Damage,
        int Participants, int Total);

    public async Task<VerificationStep> ProcessOneAsync(Func<Submission, WatchScore?> verify, CancellationToken token)
    {
        await using var db = await pool.OpenConnectionAsync(token);
        await using var tx = await db.BeginTransactionAsync(token);
        var job = await db.QuerySingleOrDefaultAsync<Job>(new CommandDefinition("""
            SELECT player, attempt, day, payload FROM watch.entries
            WHERE state = 'Pending' AND available <= statement_timestamp()
            ORDER BY available, attempt
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """, transaction: tx, cancellationToken: token));
        if (job == null) return VerificationStep.Empty;

        WatchScore? score;
        try
        {
            score = verify(new(job.Player, job.Attempt, DateOnly.FromDayNumber(job.Day), job.Payload));
        }
        catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException))
        {
            // Only exceptions from the in-memory verifier consume this budget.
            // Cancellation and database errors always roll the transaction back.
            var failed = await db.ExecuteScalarAsync<bool>(new CommandDefinition("""
                UPDATE watch.entries SET failures = failures + 1,
                    available = clock_timestamp() + (failures + 1) * interval '1 second',
                    state = CASE WHEN failures = 2 THEN 'Failed' ELSE 'Pending' END,
                    payload = CASE WHEN failures = 2 THEN NULL ELSE payload END
                WHERE player = @Player AND attempt = @Attempt RETURNING state = 'Failed'
                """, new { job.Player, job.Attempt }, tx, cancellationToken: token));
            await tx.CommitAsync(token);
            return failed ? VerificationStep.Failed : VerificationStep.Deferred;
        }
        var args = new
        {
            job.Player,
            job.Attempt,
            job.Day,
            State = score == null ? "Rejected" : "Verified",
            score?.Floors,
            score?.Seals,
            score?.Ticks,
            score?.Points,
            score?.Damage
        };
        await db.ExecuteAsync(new CommandDefinition("""
            UPDATE watch.entries SET state = @State, payload = NULL,
                floors = @Floors, seals = @Seals, ticks = @Ticks, points = @Points, damage = @Damage
            WHERE player = @Player AND attempt = @Attempt
            """, args, tx, cancellationToken: token));

        if (score != null)
            await db.ExecuteAsync(new CommandDefinition("""
                INSERT INTO watch.best AS b(day, player, attempt, points, damage)
                VALUES (@Day, @Player, @Attempt, @Points, @Damage)
                ON CONFLICT (day, player) DO UPDATE SET
                    attempt = CASE WHEN excluded.points > b.points THEN excluded.attempt ELSE b.attempt END,
                    points = greatest(b.points, excluded.points),
                    damage = greatest(b.damage, excluded.damage)
                WHERE excluded.points > b.points OR excluded.damage > b.damage
                """, args, tx, cancellationToken: token));
        await tx.CommitAsync(token);
        return score == null ? VerificationStep.Rejected : VerificationStep.Verified;
    }

    public async Task<Standings> LeadersAsync(DateOnly day, int limit, CancellationToken token)
    {
        await using var db = await pool.OpenConnectionAsync(token);
        var rows = (await db.QueryAsync<Rank>(new CommandDefinition("""
            SELECT b.player, b.points, e.floors, e.seals, e.ticks, b.damage,
                   (count(*) OVER ())::int AS participants, (sum(b.damage) OVER ())::int AS total
            FROM watch.best b JOIN watch.entries e USING (player, attempt)
            WHERE b.day = @Day ORDER BY b.points DESC, b.player COLLATE "C" LIMIT @limit
            """, new { Day = day.DayNumber, limit }, cancellationToken: token))).AsList();
        return new(day, rows.FirstOrDefault()?.Participants ?? 0, rows.FirstOrDefault()?.Total ?? 0,
            rows.Select(r => new Entry(r.Player, r.Points, r.Floors, r.Seals, r.Ticks, r.Damage)).ToArray());
    }
}
