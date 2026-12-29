using Npgsql;
using Testcontainers.PostgreSql;

namespace BossOfTheDungeons.Backend.Tests;

public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _server = new PostgreSqlBuilder("postgres:17-alpine").Build();
    public async ValueTask InitializeAsync() => await _server.StartAsync(TestContext.Current.CancellationToken);
    public ValueTask DisposeAsync() => _server.DisposeAsync();

    public async Task<string> NewDatabase()
    {
        var token = TestContext.Current.CancellationToken;
        string name = "test_" + Guid.NewGuid().ToString("N");
        await using var connection = new NpgsqlConnection(_server.GetConnectionString());
        await connection.OpenAsync(token);
        await using var cmd = new NpgsqlCommand("CREATE DATABASE " + name, connection);
        await cmd.ExecuteNonQueryAsync(token);
        return new NpgsqlConnectionStringBuilder(_server.GetConnectionString()) { Database = name }.ConnectionString;
    }
}
