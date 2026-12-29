namespace BossOfTheDungeons.Application.Chronicle;

// The game holds the save's session lock. Opening a journal never adds it to the archive.
public sealed class RunArchive(IChronicleStore store)
{
    public RunBook Book { get; private set; } = RunBook.Empty;
    public string? Error { get; private set; }
    public string Path => store.ChroniclePath;

    public void Load() => Try(() => Book = store.ReadChronicle());

    public void Update(Campaign saved) => Try(() => Record(book => book.Record(saved)));
    public void Update(PartyCampaign saved) => Try(() => Record(book => book.Record(saved)));

    public void Update(PartyCampaign saved, NetworkJournal journal) => Try(() => Record(book => book.Record(saved, journal)));

    public void Retry() => Try(() =>
    {
        var saved = store.ReadForReview() ?? throw new InvalidDataException("Нет сохранённого похода.");
        Record(book => saved.Party is { } party ? book.Record(party, saved.Network) : book.Record(saved.Solo!));
    });

    private void Record(Func<RunBook, RunBook> update)
    {
        var before = store.ReadChronicle();
        var next = update(before);
        if (next != before) store.WriteChronicle(next);
        Book = next;
    }

    public void Clear() => Try(() =>
    {
        store.WriteChronicle(RunBook.Empty);
        Book = RunBook.Empty;
    });

    private void Try(Action action)
    {
        Error = null;
        try { action(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Error = error.Message;
        }
    }
}
