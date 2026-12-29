using System.Globalization;
using System.Text;
using System.Text.Json;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Parties;
using BossOfTheDungeons.Infrastructure.Persistence.PGlite;
using BossOfTheDungeons.Infrastructure.Persistence.Serialization;
using static BossOfTheDungeons.Infrastructure.Persistence.Projection;

namespace BossOfTheDungeons.Infrastructure.Persistence;

// A checkpoint is a projection of ordered events. Within one lease the same
// live campaign only appends decisions. Replacing the campaign rebuilds the
// projection atomically, including its roster, independent of the chronicle.
internal sealed class JournalRepository(PGliteConnection db)
{
    private object? _source;
    private int _saved;
    private int _bytes;

    internal T? Read<T>(Func<Stream, T> decode) where T : class
    {
        var document = db.Scalar("SELECT document::text FROM checkpoint");
        if (document == null) return null;
        using var input = Input(document);
        return decode(input);
    }

    internal void Write(Campaign run) =>
        Checkpoint(run, run.AttemptId, run.History, output => Replay.Write(output, run));

    internal void Write(PartyCampaign run) =>
        Checkpoint(run, run.AttemptId, run.History, output => PartyReplay.Write(output, run));

    private void Checkpoint<T>(object source, Guid id, IReadOnlyList<T> history, Action<Stream> write)
    {
        int length;
        if (ReferenceEquals(source, _source))
        {
            if (history.Count == _saved) return;
            string tail = Encode(output => JsonSerializer.Serialize(output, history.Skip(_saved), Replay.Options));
            length = _bytes + Encoding.UTF8.GetByteCount(tail) - (_saved > 0 ? 1 : 2);
            if (length > MaxBytes) throw new InvalidDataException("Журнал слишком велик.");
            db.Scalar("SELECT append_decisions($1, $2, $3)", id.ToString(), _saved.ToString(CultureInfo.InvariantCulture), tail);
        }
        else
        {
            string snapshot = Encode(write);
            length = Encoding.UTF8.GetByteCount(snapshot);
            db.Scalar("SELECT save_checkpoint($1, NULL, false)", snapshot);
        }
        _source = source;
        _saved = history.Count;
        _bytes = length;
    }

    internal void WriteNetwork(NetworkJournal journal, bool createOnly)
    {
        var previous = createOnly ? null : Read(input => Replay.ReadDocument(input, NetworkJournalJson.Parse));
        if (previous != null)
        {
            if (previous.Revision == journal.Revision && previous.Digest == journal.Digest) return;
            if (!journal.CanReplace(previous))
                throw new InvalidDataException("Сетевой журнал перешёл другому хосту или изменился.");
        }

        // PostgreSQL rechecks the digest inside the transaction. A lost
        // acknowledgement can be retried without committing another request.
        string snapshot = Encode(output => NetworkJournalJson.Write(output, journal));
        try
        {
            db.Scalar("SELECT save_checkpoint($1, $2, true)", snapshot, previous?.Digest);
            _source = null;
        }
        catch (PGliteException error) when (error.SqlState == "23505")
        {
            throw new IOException("База уже содержит поход.", error);
        }
    }
}
