using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Infrastructure.Multiplayer;
using BossOfTheDungeons.Presentation.Parties.Board;

namespace BossOfTheDungeons.Desktop.Network;

internal sealed partial class NetworkSession
{
    private const string HandoffWarning = "Передача отменит голосование. Получатель увидит имена, сид и всю историю решений. После передачи продолжить поход можно только с новой копии.";

    // Reconnect only on connection loss. Leaving the room deliberately returns false.
    private async Task<bool> Play(RoomFeed feed, Func<GameRequest, Task<Reply>> send,
        PartyHost? server = null, string? pairing = null, Func<RoomView, Task<bool>>? receive = null)
    {
        string? notice = null;
        int selection = 0;
        long? selectedSequence = null;
        while (true)
        {
            Token.ThrowIfCancellationRequested();
            var state = feed.Current;
            var view = state.View;
            if (state.Closed || server?.Disconnected?.IsCompleted == true) return true;
            if (view is { Seat: < 0 })
            {
                await Inform(string.Join(" ", view.Lines ?? []), "Комната закрыта");
                return false;
            }
            if (view != null && !Valid(view))
            {
                await Inform("Данные комнаты пришли не полностью. Сверьте версию игры с хостом.");
                return false;
            }
            if (_unconfirmedRequestId is { } sent && view != null)
            {
                notice = view.LastRequest == sent ? $"Принято · ревизия {view.LastAppliedAt}."
                    : $"Нет ответа на запрос {sent:N}. Проверьте его перед повтором.";
                _unconfirmedRequestId = null;
            }

            var page = view == null
                ? new Page("Допуск в отряд", [new("Ожидание", pairing ?? "Ждём решения хоста.")])
                : RoomMenu(view, server, notice, selectedSequence == view.Sequence ? selection : 0);
            _latest = page;
            Task answer = page.Answer.Task;
            var pending = server?.Disconnected is { } lost
                ? Task.WhenAny(answer, state.Changed, lost) : Task.WhenAny(answer, state.Changed);
            await pending.WaitAsync(Token);
            notice = null;
            selection = 0;
            if (state.Changed.IsCompleted || server?.Disconnected?.IsCompleted == true) continue;

            var input = await page.Answer.Task;
            if (view == null)
            {
                if (input.Index < 0) return false;
                continue;
            }

            int index = input.Index;
            if (index < 0)
            {
                index = Array.FindIndex(view.Choices, choice => choice.Id == "section-back");
                if (index < 0) return false;
            }
            selection = index;
            selectedSequence = view.Sequence;
            string action;
            bool preview = input.Preview;
            try
            {
                int extra = index - view.Choices.Length;
                if (extra == 0)
                {
                    await Details(view, "Сведения об отряде", view.Lines, state.Changed);
                    continue;
                }
                if (extra == 1)
                {
                    string value = await Ask("Номер запроса", "Введите номер, чтобы узнать результат. Игра не отправит команду повторно.",
                        view.LastRequest?.ToString("N") ?? "", s => Guid.TryParse(s, out _),
                        "Введите номер запроса из 32 знаков.");
                    action = $"request:{Guid.Parse(value):N}";
                }
                else if (extra > 1)
                {
                    await Details(view, page.Rows[index].Name, [page.Copy![index]!], state.Changed, page.Copy[index]);
                    continue;
                }
                else
                {
                    var choice = view.Choices[index];
                    action = choice.Id;
                    preview |= choice.PreviewOnly();
                    if (!preview && action.StartsWith("handoff:", StringComparison.Ordinal) &&
                        await Pick("Передать хост?", new("Отмена", HandoffWarning), new(choice.Label, HandoffWarning)) == 0) continue;
                    if (!preview && (action.StartsWith("receive-", StringComparison.Ordinal) ||
                        action.StartsWith("recover-", StringComparison.Ordinal)))
                    {
                        if (receive == null || await receive(view)) return false;
                        if (view.Offer is not { } offered) continue;
                        action = $"cancel-{offered.Id:N}";
                    }
                }
            }
            catch (CancelPage) { continue; }
            if (state.Changed.IsCompleted) continue;
            if (!preview && PartyBoard.NeedsTrainingReview(action))
            {
                var check = view.Request(action, preview: true);
                var result = await send(check);
                if (result.State != null) feed.Publish(result.State);
                if (result.Id != check.Id && result.Accepted) return true;
                if (!result.Accepted || result.Preview is not { Length: > 0 } lines || lines.Any(line => line == null))
                {
                    notice = result.Message;
                    continue;
                }
                if (!await ConfirmTraining(view, index, lines, state.Changed)) continue;
            }
            var request = view.Request(action, preview);
            if (!preview && !action.StartsWith("request:", StringComparison.Ordinal)) _unconfirmedRequestId = request.Id;

            var reply = await send(request);
            if (reply.Id != request.Id && reply.Accepted) return true;
            _unconfirmedRequestId = null;
            notice = reply.Message;
            if (reply.State != null) feed.Publish(reply.State);
            if (preview && reply.Preview is { Length: > 0 } forecast && forecast.All(line => line != null))
            {
                notice = null;
                await Details(view, reply.Message, forecast, state.Changed);
            }
        }
    }

    private async Task<bool> ConfirmTraining(RoomView view, int index, string[] lines, Task changed)
    {
        if (changed.IsCompleted) return false;
        // A path description includes all fifteen talents. The full list is available via Preview.
        var choice = view.Choices[index];
        string detail = string.Join(" ", choice.Id.StartsWith("path:", StringComparison.Ordinal) ? lines.Take(3) : lines);
        var page = new Page("Подтвердить выбор?", [new("Отмена", detail), new(choice.Label, detail)], Background: view);
        _latest = page;
        await Task.WhenAny(changed, page.Answer.Task).WaitAsync(Token);
        return !changed.IsCompleted && (await page.Answer.Task).Index == 1;
    }

    private static Page RoomMenu(RoomView view, PartyHost? server, string? notice, int selection)
    {
        var rows = new List<Choice>();
        string status = view.Lines.FirstOrDefault(line => line.StartsWith("Пауза", StringComparison.Ordinal)
            || line.StartsWith("Передано", StringComparison.Ordinal) || line.StartsWith("Заявка", StringComparison.Ordinal)
            || line.StartsWith("Предлагает", StringComparison.Ordinal) || line.StartsWith("Ход ·", StringComparison.Ordinal))
            ?? string.Join(" · ", view.Lines.Take(3));
        if (view is { IsPractice: true, Battle: { } practice } && practice.Heroes.Any(hero => !hero.Online))
        {
            var waiting = practice.Heroes.Where(hero => !hero.Online)
                .Select(hero => $"{hero.Name} · {Archetypes.For(hero.Class).Name}");
            status = $"Свободные места · {string.Join(", ", waiting)}. Сообщите друзьям имена и классы из записи.";
        }
        int proposal = Array.FindIndex(view.Lines, line => line.StartsWith("Предлагает", StringComparison.Ordinal));
        if (proposal >= 0)
        {
            string terms = string.Join(" · ", view.Lines.Skip(proposal)
                .TakeWhile(line => !line.StartsWith("Ждём ответа", StringComparison.Ordinal) &&
                    (view.Story is not { Voting: true } story || line != $"{story.Speaker} · {story.Dialogue}")));
            status = terms.Length > 290 ? terms[..290] + "… См. «Сведения об отряде»." : terms;
        }
        if (view.Battle is { Brace: { } brace } battle)
        {
            var actor = battle.Heroes[brace.Seat];
            var partner = battle.Heroes[brace.Partner];
            status = $"Щит к щиту · {actor.Name} +{brace.ActorBarrier} Б, {partner.Name} +{brace.PartnerBarrier} Б. " +
                $"Каждый потратит {brace.Cost} маны. Ход потратит только {actor.Name}. " +
                (view.Seat == brace.Partner ? "При отказе мана и ход сохранятся. Согласны?" : $"Ждём ответа · {partner.Name}.");
        }
        string? receipt = PartyBoard.CoordinationNotice(view.Battle);
        foreach (var item in view.Choices) rows.Add(RoomAction(item, view.Story, status, receipt));
        rows.Add(new(view is { IsPractice: true, FinalBattle: not null } ? "Сравнить с записью" : "Сведения об отряде", status));
        rows.Add(new("Проверить запрос", view.LastRequest is { } id
            ? $"Ваш запрос {id:N} принят · ревизия {view.LastAppliedAt}." : "Узнать, записано ли действие в журнал."));
        string?[]? copy = null;
        if (server != null)
        {
            rows.Add(new("Приглашение", $"Ctrl+C · скопировать адрес. Отправьте его другу. {server.Address}"));
            rows.Add(new("Отпечаток SHA-256", $"Ctrl+C · скопировать отпечаток. Передайте его по другому каналу. {server.Fingerprint}"));
            copy = new string?[rows.Count];
            copy[^2] = server.Address.ToString();
            copy[^1] = server.Fingerprint;
        }
        string title = view.IsPractice ? $"Проба отряда · место {view.Seat + 1}" :
            view.Battle == null ? $"Отряд · место {view.Seat + 1}" : $"Бой · место {view.Seat + 1}";
        return new(title, [.. rows], Notice: notice, Initial: Math.Clamp(selection, 0, rows.Count - 1), Room: view, Copy: copy);
    }

    internal static Choice RoomAction(MenuChoice item, RoomStory? story, string status, string? receipt)
    {
        if (story?.Consequence(item.Id) is { } consequence)
            return new(item.Label, consequence) { ProposesAnswer = true };
        string note = item.Id.StartsWith("handoff:", StringComparison.Ordinal) ? HandoffWarning
            : item.Id.StartsWith("signal:", StringComparison.Ordinal) ? "Отряд увидит сигнал. Вы сохраните ход и цель атаки."
            : item.Id == "practice:compare" ? "Посмотрите здоровье и запасы героев в записи и в пробе."
            : item.Id is "practice:undo" or "practice:retry" ? "Каждый игрок должен подтвердить отмену."
            : item.PreviewOnly() ? "Примерка без оплаты." : status;
        string detail = $"{item.Label.TrimEnd('.')}. {note}";
        return new(item.Label, receipt == null ? detail : $"{receipt} {detail}");
    }

    private async Task Details(RoomView view, string title, string[] lines, Task changed, string? copy = null)
    {
        var rows = lines.SelectMany(line => line.Chunk(130).Select(chunk => new string(chunk)))
            .Select(line => new Choice(line.Length > 30 ? line[..29] + "…" : line, line)).ToArray();
        if (rows.Length == 0 || changed.IsCompleted) return;
        var page = new Page(title, rows, Lines: lines, Background: view,
            Copy: copy == null ? null : [.. Enumerable.Repeat(copy, rows.Length)]);
        _latest = page;
        // A proposal can invalidate a forecast without advancing the journal.
        await Task.WhenAny(changed, page.Answer.Task).WaitAsync(Token);
    }

    private static bool Valid(RoomView view) =>
        view.Seat is >= 0 and < 4 && view.Lines != null && view.Lines.All(l => l != null) &&
        view.Choices != null && view.Choices.All(c => c is { Id.Length: > 0 and <= 64, Label: not null }) &&
        (view.Story == null || view.Battle == null && view.Story.Valid()) &&
        (view.Battle == null || view.Battle.ValidFor(view.Seat)) &&
        (view.FinalBattle == null || view.Battle == null && view.FinalBattle.ValidFor(view.Seat));
}
