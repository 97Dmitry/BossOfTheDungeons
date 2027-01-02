using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Domain.Enemies;

namespace BossOfTheDungeons.Desktop.Play;

internal enum Inspector { Hall, Enemies, Exit, Reward, Pack, Talents }

internal sealed record InspectorRow(string Label, string Value, Action Open, Action<int>? Adjust = null, string? Help = null);
internal sealed record DraftPrompt(string Label, string Initial, string Hint, Func<string, string?> Submit);
internal sealed record DraftOption(string Label, string? Detail = null, EnemyKind? Enemy = null, string? Description = null);
internal sealed record DraftPicker(string Title, DraftOption[] Items, Action<int> Choose);
internal sealed record DraftConfirmation(string Question, Action Confirm);

// Selection is local to the window. All changes to the draft, including undo,
// go through the same editor and validation as in the terminal.
internal sealed partial class HallDesigner
{
    private readonly WorkshopSession _session;
    private readonly WorkshopEditor _editor;
    public WorkshopSource Source => _editor.Source;
    public HallSource Hall => Source.Halls[HallIndex];
    public ExitSource Exit => Hall.Exits[ExitIndex];
    public int Depth => WorkshopCatalog.Regions[Hall.Region];
    public int HallIndex { get; private set; }
    public int ExitIndex { get; private set; }
    public int EnemyIndex { get; private set; }
    private int Roster => Array.FindIndex(Source.Encounters, e => e.Id == Hall.Encounter);
    public EncounterSource Encounter => Source.Encounters[Roster];
    private int Prize => Array.FindIndex(Source.Rewards, r => r.Id == Exit.Reward);
    public int Seed => _session.Seed;
    public Inspector Tab { get; private set; }
    public int Cursor { get; private set; }
    public InspectorRow[] Rows { get; private set; } = [];
    public string? Message { get; private set; }
    public string? Error { get; private set; }
    public string? Invalid => _editor.Error;
    public bool Conflict => _editor.Conflict;
    public bool ReadFailed => _session.ReadFailed;
    public bool Dirty => _editor.Dirty;
    public bool CanUndo => _editor.CanUndo;
    public bool CanRedo => _editor.CanRedo;
    public DraftPrompt? Prompt { get; private set; }
    public DraftPicker? Picker { get; private set; }
    public DraftConfirmation? Confirmation { get; private set; }
    public bool Graph { get; private set; }
    public bool Linking { get; private set; }
    public int Highlight { get; private set; }
    public bool Modal => Prompt != null || Picker != null || Confirmation != null || Graph;

    public HallDesigner(WorkshopSession session, WorkshopEditor editor)
    {
        _session = session;
        _editor = editor;
        Show(Source.Start, 0);
    }

    public void Show(string id, int exit)
    {
        HallIndex = Math.Max(0, Array.FindIndex(Source.Halls, h => h.Id == id));
        ExitIndex = exit;
        EnemyIndex = 0;
        Inspect(Inspector.Hall);
    }

    public void SelectHall(int index)
    {
        HallIndex = Wrap(index, Source.Halls.Length);
        ExitIndex = EnemyIndex = 0;
        Refresh();
    }

    public void SelectExit(int index, Inspector tab)
    {
        ExitIndex = Wrap(index, Hall.Exits.Length);
        Inspect(tab);
    }

    public void SelectEnemy(int index)
    {
        EnemyIndex = Wrap(index, Encounter.Enemies.Length);
        Inspect(Inspector.Enemies);
    }

    public void Inspect(Inspector tab)
    {
        Tab = tab;
        EditingGroups = false;
        Cursor = 0;
        Refresh();
    }

    public void Focus(int index) => Cursor = Wrap(index, Rows.Length);

    private static int Wrap(int i, int count) => (count + i % count) % count;

    // A replacement file or undo can remove whichever row, enemy or exit had focus.
    public void Refresh(string? message = null)
    {
        Error = null;
        Message = message;
        HallIndex = Math.Min(HallIndex, Source.Halls.Length - 1);
        if (Graph) Highlight = Math.Min(Highlight, Source.Halls.Length - 1);
        ExitIndex = Math.Min(ExitIndex, Hall.Exits.Length - 1);
        EnemyIndex = Math.Min(EnemyIndex, Encounter.Enemies.Length - 1);
        _talent = Math.Clamp(_talent, 0, Math.Max(0, Tree.Nodes.Length - 1));
        _group = Math.Clamp(_group, 0, Math.Max(0, Tree.Groups.Length - 1));
        if (!EditingGroups && SelectedTalent is { } node)
            _group = Array.FindIndex(Tree.Groups, g => g.Id == node.Group);
        Rows = Fields();
        Cursor = Math.Min(Cursor, Rows.Length - 1);
    }

    public void Report(string error)
    {
        Error = error;
        Message = null;
    }

    public void Cancel()
    {
        Prompt = null;
        Picker = null;
        Confirmation = null;
        Graph = Linking = false;
        Error = null;
    }

    public void Ask(string question, Action confirm)
    {
        Cancel();
        Confirmation = new(question, confirm);
    }

    public void Submit(string text)
    {
        if (Prompt is not { } prompt) return;
        if (prompt.Submit(text.Trim()) is { } error) { Report(error); return; }
        Cancel();
        Refresh();
    }

    public void OpenGraph(bool link)
    {
        Graph = true;
        Linking = link;
        int target = Array.FindIndex(Source.Halls, h => h.Id == Exit.Target);
        Highlight = link && target >= 0 ? target : HallIndex;
        Error = null;
    }

    public void HighlightAt(int index) =>
        Highlight = Wrap(index, Graph ? Source.Halls.Length : Picker!.Items.Length);

    public void Choose(int index)
    {
        if (Graph)
        {
            if (Linking)
            {
                if (index == HallIndex) { Report("Выход не может вести в тот же зал. Выберите другой."); return; }
                var target = index < 0 ? null : Source.Halls[index];
                Apply(_editor.Link(HallIndex, ExitIndex, target?.Id),
                    $"{Exit.Name} → {target?.Name ?? "Конец пути"}");
            }
            else SelectHall(index);
            if (Error == null) Cancel();
        }
        else if (Picker is { } picker)
        {
            Cancel();
            picker.Choose(index);
        }
    }

    private bool Apply(string? error, string? success = null)
    {
        if (error != null) { Report(error); return false; }
        Refresh(success);
        return true;
    }

    public void History(bool redo) => Apply(redo ? _editor.Redo() : _editor.Undo(),
        redo ? "Изменение восстановлено." : "Изменение отменено.");

    public void Save(bool copy)
    {
        if (copy)
        {
            var error = _session.SaveCopy();
            Apply(error, $"Копия сохранена · {_session.CopyPath}");
        }
        else
        {
            var error = _session.Save();
            Refresh("Набор проверен и сохранён.");
            if (error != null) Report(error);
        }
    }

    public void Discard()
    {
        _editor.Discard();
        Refresh();
    }

    public void Reload()
    {
        void Read() => Apply(_session.Reload(), "Файл перечитан.");
        if (Dirty) Ask("Отбросить правки и перечитать набор с диска?", Read);
        else Read();
    }

    public void AddHall()
    {
        if (!Apply(_editor.AddHall(HallIndex, ExitIndex))) return;
        SelectHall(Source.Halls.Length - 1);
        Inspect(Inspector.Hall);
    }

    public void AddExit()
    {
        if (Apply(_editor.AddExit(HallIndex))) SelectExit(Hall.Exits.Length - 1, Inspector.Exit);
    }

    public void RemoveHall() =>
        Ask($"Удалить зал «{Hall.Name}»?", () => Apply(_editor.RemoveHall(HallIndex)));
}
