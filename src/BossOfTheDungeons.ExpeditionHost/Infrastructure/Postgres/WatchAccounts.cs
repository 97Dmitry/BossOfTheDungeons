using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Domain.Heroes;
using Dapper;
using Npgsql;

namespace BossOfTheDungeons.ExpeditionHost.Infrastructure.Postgres;

internal sealed class WatchAccounts(NpgsqlDataSource pool) : IWatchAccounts
{
    public async Task<bool> RegisterAsync(string alias, byte[] keyHash, CancellationToken token)
    {
        if (!Character.ValidName(alias) || alias.Trim() != alias) throw new ArgumentException("Недопустимый псевдоним.");
        await using var db = await pool.OpenConnectionAsync(token);
        return await db.ExecuteAsync(new CommandDefinition("""
            INSERT INTO watch.players(alias, key_hash) VALUES (@alias, @keyHash)
            ON CONFLICT DO NOTHING
            """, new { alias, keyHash }, cancellationToken: token)) == 1;
    }

    public async Task<bool> RevokeAsync(string alias, CancellationToken token)
    {
        await using var db = await pool.OpenConnectionAsync(token);
        return await db.ExecuteAsync(new CommandDefinition(
            "UPDATE watch.players SET enabled = false WHERE alias = @alias AND enabled",
            new { alias }, cancellationToken: token)) == 1;
    }

    public async Task<string?> AuthenticateAsync(byte[] keyHash, CancellationToken token)
    {
        await using var db = await pool.OpenConnectionAsync(token);
        return await db.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT alias FROM watch.players WHERE key_hash = @keyHash AND enabled",
            new { keyHash }, cancellationToken: token));
    }
}
