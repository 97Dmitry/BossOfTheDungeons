using BossOfTheDungeons.Contracts.Replays;

namespace BossOfTheDungeons.Tests.Interface;

// Keep only the starting conditions and accepted decisions between launches.
internal sealed class MemoryCampaignStore(string path = "run.sqlite") : ICampaignStore
{
    private bool _inUse;
    public string Location => path;
    public byte[]? Journal { get; set; }
    private Campaign? _start;
    private bool _network;
    public RunBook? Chronicle { get; private set; }
    public bool DamagedChronicle { get; set; }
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

    public Campaign? Read()
    {
        if (Journal == null) return null;
        if (_start == null) throw new InvalidDataException("Нет начальных условий похода.");
        var run = _start.Restart();
        foreach (var decision in DecisionCodec.Decode(Journal))
            if (!run.Play(decision)) throw new InvalidDataException("Недопустимое решение.");
        return run;
    }

    public SavedRun? ReadForReview()
    {
        if (Journal == null) return null;
        if (!_network) return new SavedRun(Read()!);
        var journal = NetworkJournalJson.Instance.Decode(Journal);
        return new SavedRun(journal);
    }

    public RunBook ReadChronicle() => DamagedChronicle
        ? throw new InvalidDataException("Повреждена хроника.") : Chronicle ?? RunBook.Empty;

    public void Write(Campaign run)
    {
        CheckpointAttempts++;
        if (FailJournalWrites) throw new IOException("Сбой записи похода.");
        _start = run.Restart();
        Journal = DecisionCodec.Encode(run.History);
        _network = false;
    }

    public void CreateNetwork(NetworkJournal journal)
    {
        Assert.Null(Journal);
        Journal = NetworkJournalJson.Instance.Encode(journal);
        _network = true;
    }

    public void WriteChronicle(RunBook book)
    {
        if (FailChronicleWrites) throw new IOException("Сбой записи хроники.");
        Chronicle = book;
        DamagedChronicle = false;
    }
}
