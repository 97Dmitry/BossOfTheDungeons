namespace BossOfTheDungeons.Application.Journals;

internal enum WriteOutcome { Committed, Unchanged, Indeterminate }

// A rename can succeed even if its acknowledgement is lost. Under the save
// lease, compare the entire durable record, including ownership and votes.
internal sealed class JournalWriter(INetworkJournalStore store)
{
    public WriteOutcome Commit(NetworkJournal? previous, NetworkJournal next)
    {
        try
        {
            store.WriteNetwork(next);
            return WriteOutcome.Committed;
        }
        catch (Exception error) when (StorageFailure(error))
        {
            NetworkJournal? disk;
            try { disk = store.ReadNetwork(); }
            catch (Exception readError) when (StorageFailure(readError))
            {
                return WriteOutcome.Indeterminate;
            }
            if (disk?.Digest == next.Digest) return WriteOutcome.Committed;
            return disk?.Digest == previous?.Digest ? WriteOutcome.Unchanged : WriteOutcome.Indeterminate;
        }
    }

    private static bool StorageFailure(Exception error) =>
        error is IOException or UnauthorizedAccessException or InvalidDataException;
}
