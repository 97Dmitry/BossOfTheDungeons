namespace BossOfTheDungeons.Persistence;

// The game holds the save's session lock. Opening a journal never adds it to the archive.
internal sealed class RunArchive(SaveStore store)
{
    public RunBook Book { get; private set; } = RunBook.Empty;
    public string? Error { get; private set; }
    public string Path => store.ChroniclePath;

    public void Load() => Try(() => Book = store.ReadChronicle());

    public void Update(Campaign saved) => Try(() => Record(saved));

    public void Retry() => Try(() => Record(store.Read() ??
        throw new InvalidDataException("Нет сохранённого похода.")));

    private void Record(Campaign saved)
    {
        var before = store.ReadChronicle();
        var next = before.Record(saved);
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
