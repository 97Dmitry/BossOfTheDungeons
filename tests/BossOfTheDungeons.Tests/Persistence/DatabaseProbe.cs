using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace BossOfTheDungeons.Tests.Persistence;

// Open only existing files, independently of EF and of the game's connection.
// A short timeout also lets a test simulate a competing SQLite writer.
internal static class DatabaseProbe
{
    internal static string? Sql(this SaveStore store, string sql, params string[] values)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = store.Location,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
            ForeignKeys = true,
            DefaultTimeout = 1
        }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = sql;
        for (int i = 0; i < values.Length; i++)
            command.Parameters.AddWithValue($"${i + 1}", values[i]);
        var value = command.ExecuteScalar();
        return value is null or DBNull ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    // Hash the entire closed file so even a write outside the replay is visible.
    internal static string Checkpoint(this SaveStore store)
    {
        using var stream = File.OpenRead(store.Location);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
