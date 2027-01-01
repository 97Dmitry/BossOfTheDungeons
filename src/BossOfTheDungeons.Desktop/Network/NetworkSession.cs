using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Infrastructure.Multiplayer.Client;

namespace BossOfTheDungeons.Desktop.Network;

// A vote or reconnect can replace actions between frames. The game thread
// submits input only if the worker still expects an answer for this page.
internal sealed partial class NetworkSession : IDisposable
{
    private sealed record Input(int Index, string? Text = null, bool Preview = false);
    private sealed record Page(string Title, Choice[] Rows, string? Prompt = null, string Default = "",
        string? Notice = null, int Initial = 0, RoomView? Room = null, string[]? Lines = null,
        string?[]? Copy = null, bool Waiting = false, RoomView? Background = null)
    {
        public TaskCompletionSource<Input> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class CancelPage : Exception;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _worker;
    private readonly HallPack? _pack;
    private CancellationToken Token => _stop.Token;
    private volatile Page _latest = Working("Подготовка отряда");
    private Page _visible;

    public NetworkSession(int? seed = null, string? host = null, string? guest = null,
        string? path = null, int? players = null, string? recovery = null, HallPack? pack = null, bool create = false,
        string? practice = null, int turn = 1)
    {
        _visible = _latest;
        _pack = pack;
        _worker = Task.Run(() => Run(seed, host, guest, path, players, recovery, create, practice, turn));
    }

    public string Title => _visible.Title;
    public int Selected { get; private set; }
    public IReadOnlyList<Choice> Choices => _visible.Rows;
    public string? Prompt => _visible.Prompt;
    public string DefaultValue => _visible.Default;
    public bool IsSecret => false; // The wizard asks for a filename. It never accepts a host key.
    public string? Notice => _visible.Notice;
    public string? ClipboardText => _visible.Copy?[Selected];
    public RoomView? Room => _visible.Room;
    // Opening a forecast must not interrupt the last confirmed turn.
    public RoomView? FeedbackRoom => Room ?? _visible.Background;
    public bool InRoom => Room != null;
    public string? ActionId => Room is { } view && Selected < view.Choices.Length ? view.Choices[Selected].Id : null;
    // The first local row keeps the ending accessible after a hero dies and loses all host actions.
    public RoomStory? Story => Room is { Story: { } page } view &&
        (Selected == view.Choices.Length || ActionId is { } id &&
            !id.StartsWith("handoff:", StringComparison.Ordinal) &&
            !id.StartsWith("allow-", StringComparison.Ordinal) &&
            !id.StartsWith("deny-", StringComparison.Ordinal)) ? page : null;
    public bool CanPreview => ActionId is { } id && Room?.Battle?.Brace == null && Story?.Voting != true &&
        (Room?.IsPractice != true || Room.Choices[Selected].PracticePreview()) &&
        !id.StartsWith("signal:", StringComparison.Ordinal) && !id.StartsWith("section-", StringComparison.Ordinal);
    public string[] Lines => _visible.Lines ?? Room?.Lines ?? [];
    public bool Exiting => _worker.IsCompleted;
    public bool Busy => _visible.Waiting || _visible.Answer.Task.IsCompleted;

    public void Poll()
    {
        var next = _latest;
        if (ReferenceEquals(next, _visible)) return;
        _visible = next;
        Selected = next.Initial;
    }

    public void Select(int index)
    {
        if (!Busy && (uint)index < Choices.Count) Selected = index;
    }

    public void Move(int delta) => Select((Selected + delta % Choices.Count + Choices.Count) % Choices.Count);
    public void Confirm()
    {
        if (Prompt == null) Answer(new(Selected));
    }

    public void Preview()
    {
        if (CanPreview) Answer(new(Selected, Preview: true));
    }

    public void Submit(string text)
    {
        if (Prompt != null) Answer(new(Selected, text.Trim()));
    }

    public void Back()
    {
        if (_visible.Waiting) _stop.Cancel();
        else Answer(new(-1));
    }

    private void Answer(Input input)
    {
        if (!Busy && ReferenceEquals(_visible, _latest)) _visible.Answer.TrySetResult(input);
    }

    private static Page Working(string message) => new(message, [new("Подождите…", "Esc · отменить")], Waiting: true);
    private void Wait(string message) => _latest = Working(message);

    private async Task<Input> Read(Page page)
    {
        Token.ThrowIfCancellationRequested();
        _latest = page;
        var answer = await page.Answer.Task.WaitAsync(Token);
        return answer.Index < 0 ? throw new CancelPage() : answer;
    }

    private async Task<int> Pick(string title, params Choice[] rows) =>
        (await Read(new(title, rows))).Index;

    private async Task<string> Ask(string question, string detail, string initial = "",
        Func<string, bool>? valid = null, string? warning = null)
    {
        string? issue = null;
        while (true)
        {
            var answer = await Read(new("Сетевой поход", [new(question, detail)], question, initial, issue));
            string text = answer.Text!;
            if (valid?.Invoke(text) ?? text.Length > 0) return text;
            issue = warning ?? "Заполните поле перед продолжением.";
            initial = text;
        }
    }

    private async Task Inform(string message, string title = "Сетевой поход")
    {
        if (!Token.IsCancellationRequested)
            await Read(new(title, [new("Вернуться", message)]));
    }

    private static bool ConnectionError(Exception error) => PartyClient.ConnectionError(error) ||
        error is UnauthorizedAccessException or ArgumentException or InvalidDataException or NotSupportedException;

    private async Task Run(int? seed, string? host, string? guest, string? path, int? players, string? recovery, bool create,
        string? practice, int turn)
    {
        try
        {
            try
            {
                if (practice != null) await HostPractice(host, practice, turn);
                else if (_pack != null && (host != null || create))
                    await HostWorkshop(host ?? await SelectAddress(), players, seed, _pack);
                else if (_pack != null) await Guest(guest ?? await Invitation(), null);
                else if (host != null) await Host(host, path, players, seed);
                else if (guest != null) await Guest(guest, recovery);
                else await StartMenu(seed);
            }
            catch (Exception error) when (!Token.IsCancellationRequested && ConnectionError(error))
            {
                await Inform(_pack != null ? "Сверьте адрес и отпечаток. Уточните у хоста, открыта ли комната." :
                    "Сверьте адрес и отпечаток хоста. Если открываете файл отряда, проверьте путь и закройте другие копии игры с этим походом.",
                    "Не удалось открыть комнату");
            }
        }
        catch (CancelPage) { }
        catch (Exception error) when (Token.IsCancellationRequested && ConnectionError(error)) { }
    }

    public void Dispose()
    {
        _stop.Cancel();
        // An issued handoff permit must be durably activated before exit.
        try { _worker.GetAwaiter().GetResult(); }
        finally { _stop.Dispose(); }
    }
}
