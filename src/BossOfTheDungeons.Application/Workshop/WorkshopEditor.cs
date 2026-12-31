namespace BossOfTheDungeons.Application.Workshop;

// All operations replace records and copy only changed arrays. A rename updates
// references in the same history entry. Arrays exposed to views are read-only by convention.
public sealed partial class WorkshopEditor
{
    private const int HistoryLimit = 100;
    private readonly List<WorkshopSource> _history;
    private readonly IWorkshopFile _file;
    private WorkshopSource _saved;
    private int _position;

    internal WorkshopEditor(WorkshopSource source, IWorkshopFile file)
    {
        _file = file;
        _saved = source;
        _history = [source];
    }

    public WorkshopSource Source => _history[_position];
    public bool CanUndo => _position > 0;
    public bool CanRedo => _position < _history.Count - 1;
    public bool Dirty => !ReferenceEquals(Source, _saved);
    public bool Conflict { get; internal set; }
    public string? Error { get; private set; }

    internal void Saved()
    {
        _saved = Source;
        Conflict = false;
    }

    internal void Replace(WorkshopSource source)
    {
        _saved = source;
        Conflict = false;
        Discard();
    }

    public void Discard()
    {
        _history.Clear();
        _history.Add(_saved);
        _position = 0;
        Error = null;
    }

    public string? Undo() => CanUndo ? Select(_position - 1) : "Нечего отменять.";
    public string? Redo() => CanRedo ? Select(_position + 1) : "Нечего повторять.";

    private string? Select(int index)
    {
        _position = index;
        try
        {
            _file.Compile(Source);
            Error = null;
        }
        catch (InvalidDataException error) { Error = error.Message; }
        return null;
    }

    private string? Change(WorkshopSource next)
    {
        try { WorkshopCompiler.CheckFields(next); }
        catch (InvalidDataException error) { return error.Message; }
        if (CanRedo) _history.RemoveRange(_position + 1, _history.Count - _position - 1);
        _history.Add(next);
        if (_history.Count > HistoryLimit + 1) _history.RemoveAt(0);
        return Select(_history.Count - 1);
    }

    private static T[] Put<T>(T[] items, int index, T value)
    {
        var copy = (T[])items.Clone();
        copy[index] = value;
        return copy;
    }

    private static T[] Without<T>(T[] items, int index) => [.. items[..index], .. items[(index + 1)..]];

    private static string NextId(string stem, IEnumerable<string> ids)
    {
        var used = ids.ToHashSet(StringComparer.Ordinal);
        int i = 1;
        while (used.Contains($"{stem}-{i}")) i++;
        return $"{stem}-{i}";
    }

    public string? SetPack(string id, string name, string start) =>
        Change(Source with { Id = id, Name = name, Start = start });

    public string? SetHall(int hall, HallSource value)
    {
        string old = Source.Halls[hall].Id;
        var halls = Put(Source.Halls, hall, value);
        if (old != value.Id) halls = Redirect(halls, old, value.Id);
        return Change(Source with { Halls = halls, Start = Source.Start == old ? value.Id : Source.Start });
    }

    private static HallSource[] Redirect(HallSource[] halls, string old, string? target) =>
        [.. halls.Select(h => h.Exits.Any(e => e.Target == old) ? h with
        {
            Exits = [.. h.Exits.Select(e => e.Target == old ? e with { Target = target } : e)]
        } : h)];

    public string? SetExit(int hall, int exit, ExitSource value)
    {
        var h = Source.Halls[hall];
        return SetHall(hall, h with { Exits = Put(h.Exits, exit, value) });
    }

    public string? Link(int hall, int exit, string? target) =>
        SetExit(hall, exit, Source.Halls[hall].Exits[exit] with { Target = target });

    public string? AddHall(int from, int exit)
    {
        var halls = Source.Halls;
        string id = NextId("hall", halls.Select(h => h.Id));
        var origin = from < 0 ? halls[0] : halls[from];
        var door = origin.Exits[from < 0 ? 0 : exit];
        if (from >= 0)
            halls = Put(halls, from, origin with { Exits = Put(origin.Exits, exit, door with { Target = id }) });
        var next = new ExitSource("out", "Дальше", "На пороге видны следы сапог.", ">", from < 0 ? null : door.Target, door.Reward);
        HallSource hall = new(id, $"Зал {halls.Length + 1}", "Под ногами хрустит битый камень.", "H", origin.Region, [],
            origin.Encounter, [next]);
        return Change(Source with { Halls = [.. halls, hall] });
    }

    public string? RemoveHall(int hall)
    {
        if (Source.Halls.Length == 1) return "Оставьте хотя бы один зал.";
        var removed = Source.Halls[hall];
        var halls = Without(Source.Halls, hall);
        string? bypass = removed.Exits.Length == 1 && removed.Exits[0].Target != removed.Id
            ? removed.Exits[0].Target : null;
        return Change(Source with
        {
            Start = Source.Start == removed.Id ? bypass ?? halls[0].Id : Source.Start,
            Halls = Redirect(halls, removed.Id, bypass)
        });
    }

    public string? AddExit(int hall)
    {
        var origin = Source.Halls[hall];
        string id = NextId("exit", origin.Exits.Select(e => e.Id));
        ExitSource door = new(id, $"Выход {origin.Exits.Length + 1}", "На пороге видны следы сапог.", ">", null, Source.Rewards[0].Id);
        return SetHall(hall, origin with { Exits = [.. origin.Exits, door] });
    }

    public string? RemoveExit(int hall, int exit)
    {
        var h = Source.Halls[hall];
        if (h.Exits.Length == 1) return "Оставьте хотя бы один выход.";
        return SetHall(hall, h with { Exits = Without(h.Exits, exit) });
    }
}
