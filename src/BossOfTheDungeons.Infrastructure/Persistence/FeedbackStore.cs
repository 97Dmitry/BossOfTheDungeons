using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Application.Preferences;
using Microsoft.Data.Sqlite;

namespace BossOfTheDungeons.Infrastructure.Persistence;

// One local profile per OS account. Neither opening a replay nor changing a
// volume slider acquires a campaign lease or touches the network journal.
public sealed class FeedbackStore(string? path = null) : IFeedbackStore
{
    private string Location => path ?? Path.Combine(Path.GetDirectoryName(SaveStore.DefaultPath)!, "feedback.sqlite");

    private static SqliteConnection Connect(string file, SqliteOpenMode mode) => new(new SqliteConnectionStringBuilder
    {
        DataSource = file,
        Mode = mode,
        Pooling = false,
        DefaultTimeout = 1
    }.ToString());

    private static bool Unavailable(Exception error) => error is IOException or UnauthorizedAccessException or SqliteException
        or InvalidCastException or OverflowException or FormatException;

    public FeedbackOptions Load()
    {
        try
        {
            string file = Location;
            if (!File.Exists(file)) return new();
            using var db = Connect(file, SqliteOpenMode.ReadOnly);
            db.Open();
            using var select = db.CreateCommand();
            select.CommandText = "SELECT music,effects,ambience,muted,captions,reduce_flashes,shake FROM feedback WHERE id=1";
            using var row = select.ExecuteReader();
            if (!row.Read()) return new();
            var options = new FeedbackOptions(row.GetInt32(0), row.GetInt32(1), row.GetInt32(2),
                row.GetBoolean(3), row.GetBoolean(4), row.GetBoolean(5), row.GetBoolean(6));
            return options.Valid ? options : new();
        }
        catch (Exception ex) when (Unavailable(ex)) { return new(); }
    }

    public bool TrySave(FeedbackOptions options)
    {
        if (!options.Valid) return false;
        try
        {
            string file = Location;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            using var db = Connect(file, SqliteOpenMode.ReadWriteCreate);
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS feedback (
                    id INTEGER PRIMARY KEY CHECK(id=1),
                    music INTEGER NOT NULL, effects INTEGER NOT NULL, ambience INTEGER NOT NULL,
                    muted INTEGER NOT NULL, captions INTEGER NOT NULL, reduce_flashes INTEGER NOT NULL, shake INTEGER NOT NULL
                ) STRICT;
                INSERT OR REPLACE INTO feedback (id,music,effects,ambience,muted,captions,reduce_flashes,shake)
                VALUES (1,$music,$effects,$ambience,$muted,$captions,$flashes,$shake);
                """;
            command.Parameters.AddWithValue("$music", options.Music);
            command.Parameters.AddWithValue("$effects", options.Effects);
            command.Parameters.AddWithValue("$ambience", options.Ambience);
            command.Parameters.AddWithValue("$muted", options.Muted);
            command.Parameters.AddWithValue("$captions", options.Captions);
            command.Parameters.AddWithValue("$flashes", options.ReduceFlashes);
            command.Parameters.AddWithValue("$shake", options.Shake);
            command.ExecuteNonQuery();
            return true;
        }
        catch (Exception ex) when (Unavailable(ex)) { return false; }
    }
}
