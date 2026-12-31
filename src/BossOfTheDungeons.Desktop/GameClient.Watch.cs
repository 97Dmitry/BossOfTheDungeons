using System.Text.Json;
using BossOfTheDungeons.Application.Sessions;
using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Contracts.Watch;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Domain.Watch;
using BossOfTheDungeons.Infrastructure.Persistence;
using BossOfTheDungeons.Infrastructure.Watch;

namespace BossOfTheDungeons.Desktop;

// A reply may arrive after Escape. Only the game thread can open a save,
// and only while the matching request is still pending.
internal sealed partial class GameClient
{
    private WatchClient? _watchClient;
    private WatchAssignment? _watchAssignment;
    private CancellationTokenSource? _watchCancellation;
    private Task<Action>? _pendingWatchRequest;
    private string _watchAddress = "";
    private (Uri Origin, string Player, DateOnly Day)? _watchSaveOwner;

    public string? WatchStatus
    {
        get
        {
            if (_watchAssignment?.Watch is not { } watch || Solo?.Run is not { } run || DailyWatch.Finished(run)) return null;
            string target = Dungeon.Describe(watch.Order[run.Cleared], run.Cleared + 1).Name;
            return $"Дозор · {target} · Печати {watch.Score(run).Seals}/3 · Решения {run.History.Count}/{DailyWatch.Limit}";
        }
    }

    private void WatchMenu()
    {
        Page = _watchMenu = new("Дозор", [
            new("Ежедневный поход", "Подготовьте адрес сервера и файл личного ключа Дозора. Вы сами решаете, отправлять ли результат.",
                () => AskWatchAddress(true), _savePath == null ? "Для участия уберите --no-save при запуске." : null),
            new("Рейтинг", "Участники, очки и здоровье общего хранителя. Ключ не нужен.", () => AskWatchAddress(false))], Home, previous: _watchMenu);
    }

    private void AskWatchAddress(bool play)
    {
        Page = new("Сервер Дозора", [new("Адрес", "Введите HTTPS-адрес сервера Дозора. Для сервера на этом компьютере подойдёт и HTTP.", () => { })],
            WatchMenu, "Адрес сервера", address =>
            {
                _watchAddress = address;
                if (!play) ConnectWatch(address, null, null, null);
                else Page = new("Участие в Дозоре", [new("Ключ игрока", "Укажите путь к файлу личного ключа. Сам ключ сюда не вставляйте.", () => { })],
                    () => AskWatchAddress(true), "Путь к файлу ключа", file => ConnectWatch(address, file, null, null));
            }, _watchAddress);
    }

    private void ConnectWatch(string address, string? file, DateOnly? day, string? path)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
        {
            Notice = "Укажите адрес сервера Дозора.";
            return;
        }
        OpenOrShowError(() =>
        {
            if (file != null && new FileInfo(file).Length > 128)
                throw new InvalidDataException("Проверьте файл ключа Дозора.");
            _watchClient?.Dispose();
            _watchClient = new WatchClient(uri, file == null ? null : File.ReadAllText(file).Trim());
            if (file == null) { ShowWatchStandings(day); return; }
            SendWatchRequest(async (client, token) =>
            {
                var player = await client.ProfileAsync(token);
                var plan = await client.TodayAsync(token);
                var assignment = new WatchAssignment(player.Player, plan.Day, plan.Seed, plan.HeroClass,
                    plan.Order, plan.Limit, plan.BossLife);
                return () =>
                {
                    var identity = (uri, assignment.Player, plan.Day);
                    if (path != null) _watchSaveOwner = identity;
                    string slot = _watchSaveOwner == identity ? _launch.Path! : SaveStore.WatchPath(uri, assignment.Player, plan.Day);
                    ShowWatchBriefing(assignment, slot);
                };
            });
        });
    }

    private void ShowWatchBriefing(WatchAssignment assignment, string path)
    {
        _session = CampaignSession.Open(new SaveStore(path));
        if (_session.LoadError is { } error) throw new InvalidDataException(error);
        assignment.ValidateSlot(_session.Current);
        _watchAssignment = assignment;
        var watch = assignment.Watch;
        var hero = Archetypes.For(watch.HeroClass);
        var order = watch.Order.Select((route, i) => Dungeon.Describe(route, i + 1).Name);
        string info = $"{assignment.Player} · {hero.Name} · Сид {watch.Seed}. Победите Ключника за {DailyWatch.Limit} решений. Отправьте результат до полуночи по UTC. " +
            $"Путь к печатям — {string.Join(" → ", order)}. За печать +1 000 очков и +1 к урону общему хранителю.";
        var run = _session.Current;
        string label = run == null ? "Начать Дозор" : DailyWatch.Finished(run) ? "Открыть итог" : "Продолжить";
        var options = new List<Destination> { new(label, info, () => StartWatch(false)) };
        if (run != null)
        {
            const string confirm = "Предыдущую попытку нельзя будет продолжить или отправить ещё раз.";
            options.Add(new("Новая попытка", confirm, () =>
            {
                var previous = Page;
                Page = new("Заменить попытку?", [
                    new("Отмена", confirm, () => Page = previous),
                    new("Заменить попытку", confirm, () => StartWatch(true))], () => Page = previous);
            }));
        }
        Page = new(WatchTitle(watch.Day), [.. options], Home);
    }

    private static string WatchTitle(DateOnly day) => $"Дозор · {day:dd.MM.yyyy}";

    private void StartWatch(bool replace)
    {
        var watch = _watchAssignment!.Watch;
        if (_session!.Current == null || replace)
            _session.Start(_watchAssignment.Player, watch.HeroClass, watch.Seed, replace: replace);
        watch.Bind(_session.Current!);
        if (DailyWatch.Finished(_session.Current!)) ShowWatchResult();
        else Solo = new(_session, watch.Seed);
    }

    private void ShowWatchResult()
    {
        Solo = null;
        var run = _session!.Current!;
        var assignment = _watchAssignment!;
        var score = assignment.Watch.Score(run);
        if (!_session.Flush())
        {
            Page = new("Не удалось сохранить попытку", [new("Повторить запись", "Сначала сохраните попытку. Затем можно отправить результат.", ShowWatchResult)], Home);
            return;
        }
        string detail = $"{assignment.Player} · Очки {score.Points} · Урон {score.Damage} · Этажи {score.Floors} · Печати {score.Seals} · Такты {score.Ticks}. " +
            "Сервер получит дату, номер попытки и решения. Хроника останется у вас.";
        Page = new("Итог Дозора", [
            new("В меню", detail, Home),
            new("Отправить решения", detail, () => SendWatchRequest(async (client, token) =>
            {
                var attempt = assignment.PrepareSubmission(run, token);
                var entry = new EntryRequest(attempt.Day, attempt.AttemptId, DecisionCodec.Encode(attempt.Decisions));
                var receipt = await client.SubmitAsync(entry, token);
                string message = receipt.State switch
                {
                    "Pending" => "Заявка в очереди. Чтобы узнать результат проверки, повторите отправку этой же попытки до полуночи по UTC.",
                    "Failed" => "Сервер не смог проверить попытку. Обратитесь к оператору.",
                    "Rejected" => "Сервер отклонил журнал Дозора.",
                    _ => $"Проверено · Очки {receipt.Result!.Points} · Урон {receipt.Result.Damage}"
                };
                return () => Page = new("Итог проверки", [
                    new("Рейтинг", message, () => ShowWatchStandings(attempt.Day)),
                    new("К результату", message, ShowWatchResult)], Home);
            }))], Home);
    }

    private void ShowWatchStandings(DateOnly? day) => SendWatchRequest(async (client, token) =>
    {
        var board = await client.LeadersAsync(day, token);
        if (board.Leaders == null || board.Leaders.Length > WatchProtocol.MaxRows ||
            board.Leaders.Any(r => r == null || !Character.ValidName(r.Player)))
            throw new InvalidDataException("В таблице рейтинга есть ошибки. Сообщите оператору Дозора.");
        string info = $"Участников {board.Participants} · Здоровье хранителя {Math.Max(0, board.BossLife - board.Damage)}/{board.BossLife}";
        var rows = board.Leaders.Select((r, i) => new Destination($"{i + 1}. {r.Player} · {r.Points}",
            $"{info}. Вклад {r.Damage} · Этажи {r.Floors} · Печати {r.Seals} · Такты {r.Ticks}.", Home));
        return () => Page = new(WatchTitle(board.Day), [.. rows, new("В меню", info, Home)], Home);
    });

    private void SendWatchRequest(Func<WatchClient, CancellationToken, Task<Action>> job)
    {
        _watchCancellation = new CancellationTokenSource();
        var token = _watchCancellation.Token;
        var client = _watchClient!;
        _pendingWatchRequest = Task.Run(() => job(client, token), token);
        Page = new("Дозор", [new("Прервать ожидание", "Ждём ответа сервера. Если он успел принять заявку, выход не отменит проверку.", Home)], Home);
    }

    private void PollWatch()
    {
        if (_pendingWatchRequest is { IsCompleted: true } result)
        {
            _pendingWatchRequest = null;
            _watchCancellation?.Dispose();
            _watchCancellation = null;
            try { result.GetAwaiter().GetResult()(); }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or InvalidDataException
                or IOException or UnauthorizedAccessException or ArgumentException or JsonException)
            {
                string message = ex is InvalidDataException or UnauthorizedAccessException ? ex.Message :
                    "Проверьте связь с сервером и доступ к файлу. Если подтверждения нет, снова отправьте ту же попытку.";
                Page = new("Дозор недоступен", [new("В меню", message, Home)], Home);
            }
        }
        if (_watchAssignment != null && Solo?.Run is { } run && DailyWatch.Finished(run)) ShowWatchResult();
    }

    private void CloseWatch()
    {
        _watchCancellation?.Cancel();
        _watchCancellation?.Dispose();
        _watchCancellation = null;
        _pendingWatchRequest = null;
        _watchClient?.Dispose();
        _watchClient = null;
        _watchAssignment = null;
    }
}
