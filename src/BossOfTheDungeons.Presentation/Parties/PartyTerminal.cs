using System.Threading.Channels;
using BossOfTheDungeons.Presentation.Parties.Board;

namespace BossOfTheDungeons.Presentation.Parties;

// The console is written only by this loop. Each displayed number contains the
// view sequence, so input typed while a new menu arrives cannot change targets.
public sealed partial class PartyTerminal(bool ascii, bool plain = false, CancellationToken stop = default, bool still = false)
{
    private const int PageSize = 9;
    private const string HandoffWarning = "Начало передачи отменит голосование. Получатель увидит имена, сид и всю историю решений, включая покупки и награды. После передачи игра продолжится только с новой копии.";
    private Channel<RoomView?> _updates = Queue();
    private Task<string?>? _input;
    private int _page;
    private string _filter = "";
    private GameRequest? _unanswered;
    public bool Interactive { get; } = !plain && !Console.IsInputRedirected && !Console.IsOutputRedirected &&
        Environment.GetEnvironmentVariable("TERM") != "dumb";
    public string? Invitation { get; set; }
    public PartyTerminal ForHost() => new(ascii, plain, stop, still);
    public async Task<string?> NextLine(CancellationToken token)
    {
        _input ??= Task.Run(Console.ReadLine, token);
        var line = await _input.WaitAsync(token);
        _input = null;
        return line?.Trim();
    }

    public bool Receiving { get; private set; }
    public RoomView? Current { get; private set; }

    private static Channel<RoomView?> Queue() => Channel.CreateBounded<RoomView?>(new BoundedChannelOptions(2)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true
    });

    public void NewConnection() => _updates = Queue();
    public void Update(RoomView view) => _updates.Writer.TryWrite(view);
    public void ShowUncertain()
    {
        if (_unanswered == null) return;
        Print(Interactive
            ? "Ответа нет. Подключитесь снова, нажмите R и введите номер запроса."
            : "Ответа нет. Подключитесь снова и введите команду для проверки запроса.");
        Print($"{(Interactive ? "" : "!")}{_unanswered.Id:N}");
    }

    public void Closed() => _updates.Writer.TryWrite(null);

    private void Print(string value)
    {
        string safe = Terminal.SafeText(value);
        if (ascii) safe = safe.Replace('·', '.').Replace('→', '>').Replace('×', 'x')
            .Replace('—', '-').Replace('–', '-').Replace('№', '#').Replace('«', '"').Replace('»', '"');
        int width = Console.IsOutputRedirected ? 99 : Math.Clamp(Console.WindowWidth - 1, 41, 119);
        while (safe.Length > width)
        {
            int n = safe.LastIndexOf(' ', width);
            if (n <= width / 2) n = width;
            Console.WriteLine(safe[..n]);
            safe = safe[n..].TrimStart();
        }
        Console.WriteLine(safe);
    }

    private int[] Options() => Current!.Choices.Select((c, i) => (c, i))
        .Where(p => p.c.Label.Contains(_filter, StringComparison.OrdinalIgnoreCase)).Select(p => p.i).ToArray();

    private static RoomStory? VisibleStory(RoomView view) =>
        view.Battle == null && view.Story is { } story && story.Valid() ? story : null;

    private void Draw()
    {
        if (Current is not { } view) return;
        Console.WriteLine();
        Print($"Отряд · место {view.Seat + 1} · ревизия {view.Revision} · экран {view.Sequence}");
        foreach (var line in view.Lines) Print(line);
        if (view.LastRequest != null) Print($"Ваш запрос {view.LastRequest:N} · принят · ревизия {view.LastAppliedAt}");
        var options = Options();
        int last = Math.Max(0, (options.Length - 1) / PageSize);
        _page = Math.Clamp(_page, 0, last);
        if (_filter.Length > 0) Print($"Поиск · {_filter} · / сбросить");
        var story = VisibleStory(view);
        foreach (int i in options.Skip(PageSize * _page).Take(PageSize))
        {
            var item = view.Choices[i];
            Print($"{view.Sequence}.{i + 1}  {item.Label}");
            if (story?.Consequence(item.Id) is { } effect) Print("    " + effect);
        }
        if (last > 0) Print($"[ ] Страница {_page + 1}/{last + 1} · /текст поиск");
        if (options.Length != 0)
        {
            string key = $"{view.Sequence}.{options[_page * PageSize] + 1}";
            Print($"Введите номер, например {key}");
            int example = Array.FindIndex(view.Choices, choice => CanPreview(view, choice));
            Print(example < 0 ? "q выход" : $"?{view.Sequence}.{example + 1} прогноз · q выход");
        }
        else Print("Ожидание · q выход");
    }

    private static bool CanPreview(RoomView view, MenuChoice choice) =>
        view.Battle?.Brace == null && !choice.Id.StartsWith("signal:", StringComparison.Ordinal) &&
        (!view.IsPractice || choice.PracticePreview());

    internal static GameRequest? Parse(RoomView view, string value)
    {
        if (value.StartsWith('!') && Guid.TryParse(value.AsSpan(1), out var id))
            return view.Request($"request:{id:N}");
        bool preview = value.StartsWith('?');
        if (preview) value = value[1..].Trim();
        string prefix = $"{view.Sequence}.";
        if (!value.StartsWith(prefix, StringComparison.Ordinal) ||
            !int.TryParse(value.AsSpan(prefix.Length), out int index) || index < 1 || index > view.Choices.Length)
            return null;
        var choice = view.Choices[index - 1];
        if (preview && !CanPreview(view, choice)) return null;
        return view.Request(choice.Id, preview || choice.PreviewOnly());
    }

    private bool TakeOver(GameRequest request)
    {
        if (request.Preview || !request.Action.StartsWith("receive-", StringComparison.Ordinal) &&
            !request.Action.StartsWith("recover-", StringComparison.Ordinal)) return false;
        Receiving = true;
        return true;
    }

    private static Line? SettledNote(RoomView view) =>
        (view.Battle ?? view.FinalBattle) is { } battle && battle.ValidFor(view.Seat) ? BattleNotes.Party(battle) : null;

    private void Accept(RoomView view)
    {
        if (Current != null && view.Sequence <= Current.Sequence) return;
        if (!Interactive && Current?.Revision != view.Revision && SettledNote(view) is { } note)
            Print(note.Text);
        Current = view;
        _filter = "";
        _page = 0;
        if (_unanswered is { } sent)
        {
            _notice = view.LastRequest == sent.Id
                ? $"Последнее действие принято · ревизия {view.LastAppliedAt}."
                : "Ответа нет. Команду не повторяем.";
            if (!Interactive) Print(_notice);
            _unanswered = null;
        }
        if (!Interactive) Draw();
    }

    // One pending read survives a reconnect. Never start a second reader for
    // the same terminal or silently submit a previous line against a new view.
    public async Task<bool> Play(Func<GameRequest, Task<Reply>> send)
    {
        Receiving = false;
        if (Interactive) return await Screen(send);
        var reader = _updates.Reader;
        var ready = reader.WaitToReadAsync().AsTask();
        GameRequest? confirm = null;
        while (true)
        {
            _input ??= Task.Run(Console.ReadLine);
            await Task.WhenAny(ready, _input);
            if (ready.IsCompleted)
            {
                while (reader.TryRead(out var update))
                {
                    if (update == null) return false;
                    if (update.Seat < 0)
                    {
                        foreach (var message in update.Lines) Print(message);
                        return true;
                    }
                    if (Current != null && update.Sequence <= Current.Sequence) continue;
                    confirm = null;
                    Accept(update);
                }
                ready = reader.WaitToReadAsync().AsTask();
            }
            if (!_input.IsCompleted) continue;
            var line = await NextLine(stop);
            if (line == null || line is "q" or "Q" or "й" or "Й") return true;
            if (line == "i" && Invitation != null) { Console.WriteLine(Invitation); continue; }
            if (Current == null) { Print("Ждём подтверждения хоста."); continue; }
            if (confirm == null && (line.StartsWith('/') || line is "[" or "]" or ""))
            {
                if (line.StartsWith('/')) { _filter = line[1..].Trim(); _page = 0; }
                else if (line.Length > 0) _page += line == "]" ? 1 : -1;
                Draw();
                continue;
            }
            GameRequest? request;
            bool inspect = false;
            if (confirm != null)
            {
                request = confirm;
                confirm = null;
                if (line.ToLowerInvariant() is not ("да" or "yes"))
                {
                    Draw();
                    continue;
                }
            }
            else
            {
                request = Parse(Current, line);
                if (request == null)
                {
                    Print("Введите номер действия с текущего экрана.");
                    continue;
                }
                if (TakeOver(request)) return true;
                if (!request.Preview && request.Action.StartsWith("handoff:", StringComparison.Ordinal))
                {
                    Print(HandoffWarning + " Передать хост? Введите «да».");
                    confirm = request;
                    continue;
                }
                inspect = !request.Preview && PartyBoard.NeedsTrainingReview(request.Action);
                if (inspect) request = request with { Preview = true };
            }
            if (!request.Preview) _unanswered = request;
            var reply = await send(request);
            _unanswered = null;
            if (reply.Id != request.Id && reply.Accepted) continue;
            Print(reply.Message);
            if (reply.State != null) Accept(reply.State);
            if (request.Preview && Current.Revision == request.Revision && !ready.IsCompleted &&
                reply.Preview is { } forecast && Current.Choices.FirstOrDefault(c => c.Id == request.Action) is { } choice)
            {
                foreach (var detail in forecast) Print(detail);
                if (inspect && reply.Accepted && forecast.Length > 0 && Current.Sequence == request.Sequence)
                {
                    confirm = Current.Request(choice.Id);
                    Print("Чтобы подтвердить выбор, введите «да». Enter отменит его.");
                }
                else if (!choice.PreviewOnly()) Print("Чтобы выполнить действие, введите номер без знака вопроса.");
            }
        }
    }
}
