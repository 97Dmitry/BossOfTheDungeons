namespace BossOfTheDungeons.Application.Chronicle;

// Opening a save must not restore a chronicle entry the player cleared.
public sealed class RunArchive(IChronicleStore store)
{
    public RunBook Book { get; private set; } = RunBook.Empty;
    public string? Error { get; private set; }
    public string Path => store.Location;

    public void Load() => CaptureStorageError(() => Book = store.ReadChronicle());

    public void Update(Campaign saved) => CaptureStorageError(() => Record(book => book.Record(saved)));
    public void Update(PartyCampaign saved) => CaptureStorageError(() => Record(book => book.Record(saved)));

    public void Update(PartyCampaign saved, NetworkJournal journal) => CaptureStorageError(() => Record(book => book.Record(saved, journal)));

    public void Retry() => CaptureStorageError(() =>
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

    public void Clear() => CaptureStorageError(() =>
    {
        store.WriteChronicle(RunBook.Empty);
        Book = RunBook.Empty;
    });

    private void CaptureStorageError(Action action)
    {
        Error = null;
        try { action(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Error = error.Message;
        }
    }
}
