using BossOfTheDungeons.Application.Watch;
using Dapper;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace BossOfTheDungeons.ExpeditionHost.Infrastructure.Postgres;

internal static class WatchPersistence
{
    // Maintenance commands run without Kestrel or the background workers.
    internal static async Task<T> WithAccountsAsync<T>(string connection, Func<IWatchAccounts, Task<T>> command)
    {
        await using var pool = NpgsqlDataSource.Create(connection);
        await WatchDatabase.InitializeAsync(pool, CancellationToken.None);
        return await command(new WatchAccounts(pool));
    }

    internal static void AddWatchPersistence(this IServiceCollection services, string connection)
    {
        // The container owns a single pool. The store, startup and readiness probe borrow it.
        services.AddSingleton(_ => NpgsqlDataSource.Create(connection));
        services.AddSingleton<IWatchStore, WatchDatabase>();
        services.AddSingleton<IWatchAccounts, WatchAccounts>();
        services.AddHostedService<InitializeSchema>();
        services.AddHealthChecks().AddCheck<DatabaseHealth>("postgres", tags: ["ready"]);
    }

    // Registered before the verification workers and Kestrel. A failed initialization
    // must stop startup before any web request or queued replay is processed.
    private sealed class InitializeSchema(NpgsqlDataSource pool) : IHostedService
    {
        public Task StartAsync(CancellationToken token) => WatchDatabase.InitializeAsync(pool, token);
        public Task StopAsync(CancellationToken token) => Task.CompletedTask;
    }

    private sealed class DatabaseHealth(NpgsqlDataSource pool) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken token)
        {
            await using var db = await pool.OpenConnectionAsync(token);
            bool ready = await db.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT to_regclass('watch.best') IS NOT NULL", cancellationToken: token));
            return ready ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
        }
    }
}
