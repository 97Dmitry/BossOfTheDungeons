using BossOfTheDungeons.Persistence;

namespace BossOfTheDungeons.Network;

internal sealed partial class PartyRoom
{
    // A transient vote can only refer to the current invitation/proposal. Old
    // votes never become durable commands after an offer is withdrawn.
    private readonly Dictionary<(int Seat, Guid Id), string> _temporary = [];

    public Reply Send(string connection, GameRequest request)
    {
        lock (_gate)
        {
            int seat = Array.IndexOf(_connections, connection);
            if (string.IsNullOrEmpty(connection) || seat < 0)
                return new(false, "Сначала подтвердите место у хоста.");
            if (request == null || request.Id == Guid.Empty || request.Action is not { Length: > 0 and <= 64 })
                return new(false, "Некорректный запрос.");
            Reply Refuse(string reason) => new(false, reason, View(seat), request.Id);
            if (_stopped) return Refuse("Игра остановлена.");
            if (request.Attempt != Attempt || request.Generation != Generation)
                return Refuse("Сменился поход или хост.");

            if (request.Action.StartsWith("request:", StringComparison.Ordinal) &&
                Guid.TryParseExact(request.Action.AsSpan(8), "N", out var check))
            {
                for (int i = Revision - 1; i >= 0; i--)
                    if (_journal!.Commits[i].Seat == seat && _journal.Commits[i].RequestId == check)
                        return new(true, $"Принято на ревизии {i + 1} · {_journal.Commits[i].ActionId}.",
                            View(seat), request.Id, AppliedAt: i + 1);
                return Refuse("В журнале этого места запроса нет.");
            }

            // Retries are checked before revision and turn. Another player may
            // already have taken a turn since the response was lost.
            for (int i = Revision - 1; i >= 0; i--)
            {
                var old = _journal!.Commits[i];
                if (old.Seat != seat || old.RequestId != request.Id) continue;
                if (old.ActionId != request.Action || request.Preview) return Refuse("Номер запроса уже использован.");
                return new(true, $"Уже принято на ревизии {i + 1}.", View(seat), request.Id, AppliedAt: i + 1);
            }
            if (_temporary.TryGetValue((seat, request.Id), out var prior))
                return prior == request.Action && !request.Preview
                    ? new(true, "Запрос уже обработан.", View(seat), request.Id)
                    : Refuse("Номер запроса уже использован.");
            if (request.Revision != Revision) return Refuse("Состояние изменилось. Выберите действие заново.");

            if (request.Preview)
            {
                if (_paused || Transferred || _offered != null || _discussion != null || _run == null)
                    return Refuse("Сейчас прогноз недоступен.");
                var choice = Available(_run, seat).FirstOrDefault(c => c.Id == request.Action);
                if (choice == null || PartyBoard.Preview(_run, seat, choice, _bagPages[seat], _sections[seat]) is not { } lines)
                    return Refuse("У этого действия нет прогноза.");
                return new(true, "Прогноз", View(seat), request.Id, lines);
            }

            var action = request.Action;
            if (seat == Owner && _applicants.FirstOrDefault(a => action == $"allow-{a.Id:N}" || action == $"deny-{a.Id:N}") is { } applicant)
            {
                if (action.StartsWith("deny-", StringComparison.Ordinal)) Reject(applicant);
                else
                {
                    if (Present(applicant.Seat)) return Refuse("Место уже занято.");
                    if (_run == null && !_lobby.Choose(applicant.Seat, applicant.Member))
                        return Refuse("Не удалось выбрать героя.");
                    _applicants.Remove(applicant);
                    Attach(applicant.Connection, applicant.Seat);
                }
            }
            else if (Transferred) return Refuse("Хост уже передан. Запись запрещена.");
            else if (_offered is { } offered)
            {
                if (action != $"cancel-{offered.Id:N}" || seat != Owner && seat != offered.To)
                    return Refuse("Идёт передача хоста.");
                CancelTransfer();
            }
            else if (seat == Owner && _run != null && action.StartsWith("handoff:", StringComparison.Ordinal))
            {
                int to = Living.FirstOrDefault(i => i != Owner && Present(i) && action == $"handoff:{i}", -1);
                if (to < 0 || !BeginTransfer(to)) return Refuse("Проверьте получателя и размер журнала.");
            }
            else if (_run == null)
            {
                if (!Seats.All(Present)) return Refuse("Нужен полный состав.");
                if (action == $"reset-{_vote:N}") ResetLobby();
                else if (action != $"ready-{_vote:N}" || !_lobby.Confirm(seat, _lobby.Revision))
                    return Refuse("Состав изменился или голос уже принят.");
                else if (_lobby.Campaign is { } start)
                {
                    if (!Persist(NetworkJournal.Start(start), start))
                    {
                        ResetLobby();
                        Publish();
                        return Refuse(_writeError!);
                    }
                    _temporary.Clear();
                }
            }
            else if (_paused)
            {
                if (action != $"resume-{_vote:N}" || !_run.Alive(seat) || _resumed[seat] || !Living.All(Present))
                    return Refuse("Поход на паузе.");
                _resumed[seat] = true;
                if (Living.All(i => _resumed[i]))
                {
                    _paused = false;
                    _writeError = null;
                    Array.Clear(_resumed);
                }
            }
            else if (_discussion?.Pending is { } pending)
            {
                if (action == $"no-{_vote:N}" && (pending.Required.Contains(seat) || pending.Decision.Seat == seat))
                    _discussion = null;
                else if (action == $"yes-{_vote:N}" && pending.Waiting.Contains(seat))
                {
                    var consent = new PartyDecision.Confirm(seat, pending.Number);
                    if (!_discussion.Play(seat, consent)) return Refuse("Это согласие уже недействительно.");
                    if (_discussion.Pending == null)
                        return Commit(seat, request, _discussion);
                }
                else return Refuse("Это предложение закрыто или ответ уже принят.");
            }
            else if (action.StartsWith("section-", StringComparison.Ordinal))
            {
                bool back = action == "section-back";
                if (back ? _sections[seat] == null : !PartyBoard.Sections(_run, seat, _bagPages[seat]).Any(c => c.Id == action))
                    return Refuse("Раздел недоступен.");
                _sections[seat] = back ? null : action[8..];
                _shownSequence[seat] = ++_sequence;
                return new(true, "Раздел лагеря", View(seat), request.Id);
            }
            else if (BagNavigation(_run, seat).Any(c => c.Id == action))
            {
                _bagPages[seat] = int.Parse(action.AsSpan(4));
                _shownSequence[seat] = ++_sequence;
                return new(true, "Сумка", View(seat), request.Id);
            }
            else
            {
                var option = Available(_run, seat).FirstOrDefault(c => c.Id == action);
                if (option == null) return Refuse("Недоступное действие.");
                var candidate = _journal!.Restore();
                if (!candidate.Play(seat, option.Decision)) return Refuse("Правила похода не допускают это действие.");
                if (candidate.Pending == null) return Commit(seat, request, candidate);
                Array.Clear(_sections);
                _discussion = candidate;
                _vote = Guid.NewGuid();
            }

            if (_temporary.Count >= 256) _temporary.Remove(_temporary.Keys.First());
            _temporary[(seat, request.Id)] = action;
            Publish();
            return new(true, "Принято.", View(seat), request.Id);
        }
    }

    private Reply Commit(int seat, GameRequest request, PartyCampaign candidate)
    {
        PartyDecision[] batch = [.. candidate.History.Skip(_run!.History.Count)];
        _discussion = null;
        var next = _journal!.Append(new NetworkCommit(seat, request.Id, request.Action, batch));
        bool accepted = Persist(next, candidate);
        Publish();
        return new(accepted, accepted ? $"Сохранено · ревизия {Revision}." : _writeError!, View(seat),
            request.Id, AppliedAt: accepted ? Revision : null);
    }

    private static bool StorageFailure(Exception error) =>
        error is IOException or UnauthorizedAccessException or InvalidDataException;

    // A rename can succeed even if its acknowledgement is lost. Verify the
    // entire durable record under the file lock before publishing or retrying.
    private bool Persist(NetworkJournal next, PartyCampaign candidate)
    {
        try { _write(next); }
        catch (Exception error) when (StorageFailure(error))
        {
            NetworkJournal? disk;
            try { disk = _load(); }
            catch (Exception readError) when (StorageFailure(readError))
            {
                return Halt();
            }

            if (!SameJournal(disk, next))
            {
                if (!SameJournal(disk, _journal)) return Halt();
                _writeError = "Запись не удалась. Действие отменено. Проверьте файл и свободное место.";
                _paused = _run != null;
                _vote = Guid.NewGuid();
                Array.Clear(_resumed);
                return false;
            }
        }
        _writeError = null;
        _journal = next;
        Array.Clear(_sections);
        foreach (int i in Seats)
            if (_run?.Heroes[i].Inventory.Bag.Count != candidate.Heroes[i].Inventory.Bag.Count)
                _bagPages[i] = 0;
        _run = candidate;
        // A return can bring back a hero who disconnected while spectating.
        if (!Living.All(Present))
        {
            _paused = true;
            _vote = Guid.NewGuid();
            Array.Clear(_resumed);
        }
        if (!Transferred) _archive?.Invoke(candidate);
        return true;
    }

    private bool Halt()
    {
        _stopped = true;
        _writeError = "Не удалось подтвердить состояние журнала. Новые команды заблокированы.";
        return false;
    }

    private static bool SameJournal(NetworkJournal? a, NetworkJournal? b) => a?.Digest == b?.Digest;
}
