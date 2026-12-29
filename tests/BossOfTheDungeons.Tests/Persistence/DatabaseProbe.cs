using BossOfTheDungeons.Infrastructure.Persistence.PGlite;

namespace BossOfTheDungeons.Tests.Persistence;

// Inspect a closed slot through a separate PostgreSQL session. No production
// bypass of the journal's storage or validation API is needed by these tests.
internal static class DatabaseProbe
{
    internal static string? Sql(this SaveStore store, string sql, params string?[] values)
    {
        Assert.True(File.Exists(Path.Combine(store.Location, "PG_VERSION")));
        using var db = new SaveDatabase(store.Location);
        return db.Connection.Scalar(sql, values);
    }

    internal static string Checkpoint(this SaveStore store) =>
        Assert.IsType<string>(store.Sql("SELECT document::text FROM checkpoint"));
}
