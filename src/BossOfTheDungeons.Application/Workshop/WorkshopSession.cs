namespace BossOfTheDungeons.Application.Workshop;

public sealed record WorkshopDocument(WorkshopSource Source, HallPack Pack, string Version);

public interface IWorkshopFile
{
    WorkshopDocument Read();
    HallPack Compile(WorkshopSource source);
    WorkshopDocument Save(WorkshopSource source, string expectedVersion);
    string SaveCopy(WorkshopSource source);
}

public sealed class WorkshopSession
{
    private readonly Func<HallPack>? _read;
    private readonly IWorkshopFile? _file;
    private readonly TimeProvider _clock = TimeProvider.System;
    private long? _lastPoll;
    private string? _version;
    private string? _failure;
    private WorkshopJournal? _last;

    public WorkshopSession(Func<HallPack> read, int seed)
    {
        _read = read;
        Seed = seed;
        Pack = read();
    }

    public WorkshopSession(IWorkshopFile file, int seed, TimeProvider? clock = null)
    {
        _file = file;
        _clock = clock ?? TimeProvider.System;
        Seed = seed;
        var document = file.Read();
        _version = document.Version;
        Pack = document.Pack;
        Editor = new WorkshopEditor(document.Source, file);
    }

    public HallPack Pack { get; private set; }
    public int Seed { get; set; }
    public WorkshopRun? Run { get; private set; }
    public WorkshopEditor? Editor { get; }
    public string? Notice { get; private set; }
    public bool ReadFailed => _failure != null;
    public string? CopyPath { get; private set; }
    // Keep a finished draft until Save, but never export an unreplayable
    // journal for a draft that the author discarded.
    public WorkshopJournal? Recording
    {
        get
        {
            var journal = Run is { Finished: true } ? Run.Journal : _last;
            return journal?.Checksum == Pack.Checksum ? journal : null;
        }
    }

    public void Start()
    {
        Reset();
        Run = new WorkshopRun(Pack, Seed);
    }

    public string? TryStart()
    {
        if (Run != null) return "Завершите текущую попытку.";
        if (Editor?.Error != null) return Editor.Error;
        return Attempt(() => Run = new WorkshopRun(Editor == null ? Pack : _file!.Compile(Editor.Source), Seed));
    }

    public void Reset()
    {
        if (Run is { Finished: true }) _last = Run.Journal;
        Run = null;
        _lastPoll = null;
    }

    public string? Reload()
    {
        if (Run != null) return "Вернитесь к схеме залов, чтобы перечитать файл.";
        return Attempt(() =>
        {
            if (_file == null) Pack = _read!();
            else Apply(_file.Read());
            Notice = "Набор перечитан.";
            _last = null;
        });
    }

    private void Apply(WorkshopDocument document)
    {
        if (Pack.Checksum != document.Pack.Checksum) _last = null;
        Pack = document.Pack;
        _version = document.Version;
        Editor!.Replace(document.Source);
        _failure = null;
    }

    // Only poll between attempts. Editors also pause polling during text entry.
    // Replacing a file on save, slow writes and unchanged timestamps all work.
    public bool Poll()
    {
        if (_file == null || Run != null) return false;
        long now = _clock.GetTimestamp();
        if (_lastPoll is { } last && _clock.GetElapsedTime(last, now) < TimeSpan.FromMilliseconds(500)) return false;
        _lastPoll = now;
        bool changed = false;
        string? failure = Attempt(() =>
        {
            var next = _file.Read();
            if (next.Version == _version)
            {
                if (_failure == null && !Editor!.Conflict) return;
                Editor!.Conflict = false;
                Notice = "Файл снова доступен.";
            }
            else if (Editor!.Dirty)
            {
                if (Editor.Conflict && _failure == null) return;
                Editor.Conflict = true;
                Notice = "Файл изменён извне. Сохраните копию или перечитайте файл.";
            }
            else
            {
                Apply(next);
                Notice = "Набор обновлён из файла.";
            }
            changed = true;
        });
        if (failure != null)
        {
            Editor!.Conflict = Editor.Dirty;
            if (failure == _failure) return false;
            Notice = "Осталась предыдущая версия. " + failure;
            changed = true;
        }
        _failure = failure;
        return changed;
    }

    public string? Save()
    {
        if (Run != null || Editor == null) return "Сохранение доступно в редакторе.";
        if (Editor.Error != null) return Editor.Error;
        var error = Attempt(() =>
        {
            var document = _file!.Save(Editor.Source, _version!);
            _version = document.Version;
            Pack = document.Pack;
            if (_last?.Checksum != Pack.Checksum) _last = null;
            Editor.Saved();
            _failure = null;
            Notice = "Набор сохранён.";
        });
        if (error != null)
        {
            _lastPoll = null;
            // A clean draft can be replaced only by the UI's refresh loop.
            // The caller may still have the old hall or enemy selected.
            if (Editor.Dirty) Poll();
        }
        return error;
    }

    public string? SaveCopy()
    {
        if (Run != null || Editor == null) return "Сохранение доступно в редакторе.";
        if (Editor.Error != null) return Editor.Error;
        return Attempt(() => CopyPath = _file!.SaveCopy(Editor.Source));
    }

    private static string? Attempt(Action action)
    {
        try { action(); return null; }
        catch (InvalidDataException error) { return error.Message; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return "Не удалось открыть файл набора. Проверьте путь и права доступа.";
        }
    }
}
