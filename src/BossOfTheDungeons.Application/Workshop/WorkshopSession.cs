namespace BossOfTheDungeons.Application.Workshop;

public sealed class WorkshopSession(Func<HallPack> read, int seed)
{
    public HallPack Pack { get; private set; } = read();
    public int Seed { get; } = seed;
    public WorkshopRun? Run { get; private set; }

    // Both clients can return to the map before closing the editor. Keep the
    // most recent completed run available for explicit export until reload.
    private WorkshopJournal? _last;
    public WorkshopJournal? Recording => Run is { Finished: true } ? Run.Journal : _last;

    public void Start()
    {
        Reset();
        Run = new WorkshopRun(Pack, Seed);
    }

    public void Reset()
    {
        _last = Recording;
        Run = null;
    }

    public string? Reload()
    {
        if (Run != null) return "Вернитесь к схеме залов, чтобы перечитать файл.";
        try
        {
            Pack = read();
            _last = null;
            return null;
        }
        catch (InvalidDataException error) { return error.Message; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return "Не удалось открыть файл набора. Проверьте путь и права чтения.";
        }
    }
}
