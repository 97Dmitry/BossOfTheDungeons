namespace BossOfTheDungeons.Tests.Interface;

// Retain only the serialized inputs between launches. Each read reconstructs
// an independent game, so mutating a review cannot change the checkpoint.
internal sealed class MemoryCampaignStore(string path = "run.sqlite") : ICampaignStore, IPartyStore
{
    private bool _inUse;
    public string Location => path;
    public byte[]? Journal { get; set; }
    public byte[]? Chronicle { get; set; }
    public bool FailJournalWrites { get; set; }
    public bool FailChronicleWrites { get; set; }
    public int CheckpointAttempts { get; private set; }

    public IDisposable OpenSession()
    {
        Assert.False(_inUse);
        _inUse = true;
        return new Lease(this);
    }

    private sealed class Lease(MemoryCampaignStore owner) : IDisposable
    {
        public void Dispose() => owner._inUse = false;
    }

    private static T? Decode<T>(byte[]? payload, Func<Stream, T> read) where T : class
    {
        if (payload == null) return null;
        using var buffer = new MemoryStream(payload, writable: false);
        return read(buffer);
    }

    public Campaign? Read() => Decode(Journal, Replay.Read);
    public PartyCampaign? ReadParty() => Decode(Journal, PartyReplay.Read);
    public NetworkJournal? ReadNetwork() => Decode(Journal, NetworkJournalJson.Read);
    public SavedRun? ReadForReview() => Decode(Journal, Replay.ReadForReview);
    public RunBook ReadChronicle() => Decode(Chronicle, RunBookJson.Read) ?? RunBook.Empty;

    public void Write(Campaign run) => Checkpoint(stream => Replay.Write(stream, run));
    public void WriteParty(PartyCampaign run) => Checkpoint(stream => PartyReplay.Write(stream, run));

    public void CreateNetwork(NetworkJournal journal)
    {
        Assert.Null(Journal);
        Checkpoint(stream => NetworkJournalJson.Write(stream, journal));
    }

    private void Checkpoint(Action<Stream> write)
    {
        CheckpointAttempts++;
        if (FailJournalWrites) throw new IOException("Сбой записи похода.");
        using var buffer = new MemoryStream();
        write(buffer);
        Journal = buffer.ToArray();
    }

    public void WriteChronicle(RunBook book)
    {
        if (FailChronicleWrites) throw new IOException("Сбой записи хроники.");
        using var buffer = new MemoryStream();
        book.Write(buffer);
        Chronicle = buffer.ToArray();
    }
}
