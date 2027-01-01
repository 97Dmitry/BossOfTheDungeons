namespace BossOfTheDungeons.Application.Rooms;

public sealed partial class PartyRoom
{
    public Reply Send(string connection, GameRequest request)
    {
        lock (_gate)
        {
            int seat = SeatOf(connection);
            if (string.IsNullOrEmpty(connection) || seat < 0)
                return new(false, "Сверьте код и дождитесь допуска хоста.");
            if (request == null || request.Id == Guid.Empty || request.Action is not { Length: > 0 and <= 64 })
                return new(false, "Некорректный запрос.");
            Reply Refuse(string reason) => new(false, reason, View(seat), request.Id);
            if (_stopped) return Refuse("Игра остановлена.");
            if (request.Attempt != Attempt || request.Generation != Generation)
                return Refuse("Поход или хост сменился.");

            if (_requests.Lookup(seat, request, _practice != null) is { } reply) return reply with { State = View(seat) };
            // A lobby vote, pause or seat change can replace the visible menu
            // without advancing the durable revision. A receipt still wins over a stale view.
            if (request.Revision != Revision || request.Sequence != _seats[seat].Sequence)
                return Refuse("Состояние отряда изменилось. Выберите действие заново.");

            if (_practice != null && request.Preview) return PreviewPractice(seat, request);
            return request.Preview ? Preview(seat, request) : Execute(seat, request);
        }
    }

    private Reply Preview(int seat, GameRequest request)
    {
        Reply Refuse(string reason) => new(false, reason, View(seat), request.Id);
        if (_paused || Transferred || _offered != null || _discussion != null || _run == null)
            return Refuse("Сейчас прогноз недоступен.");
        if (_board.FittingPreview(_run, seat, _seats[seat].Section, request.Action) is { } fitting)
            return new(true, "Примерка", View(seat), request.Id, fitting);
        var choice = Available(_run, seat).FirstOrDefault(c => c.Id == request.Action);
        if (choice == null || _board.Preview(_run, seat, choice, _seats[seat].BagPage, _seats[seat].Section) is not { } lines)
            return Refuse("У этого действия нет прогноза.");
        return new(true, "Прогноз", View(seat), request.Id, lines);
    }

    private Reply Execute(int seat, GameRequest request)
    {
        Reply Refuse(string reason) => new(false, reason, View(seat), request.Id);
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
        else if (_practice != null) return PlayPractice(seat, request);
        else if (Transferred) return Refuse("Попросите приглашение у нового хоста.");
        else if (_offered is { } offered)
        {
            if (action != $"cancel-{offered.Id:N}" || seat != Owner && seat != offered.To)
                return Refuse("Идёт передача хоста.");
            CancelTransfer();
        }
        else if (seat == Owner && _run != null && action.StartsWith("handoff:", StringComparison.Ordinal))
        {
            if (_workshop != null) return Refuse("В мастерской нельзя передать хост.");
            int to = Living.FirstOrDefault(i => i != Owner && Present(i) && action == $"handoff:{i}", -1);
            if (to < 0 || !BeginTransfer(to)) return Refuse("Проверьте получателя и размер журнала.");
        }
        else if (_run == null)
        {
            if (!Seats.All(Present)) return Refuse("Дождитесь, пока все подключатся.");
            if (action == $"reset-{_vote:N}") ResetLobby();
            else if (action != $"ready-{_vote:N}" || !_lobby.Confirm(seat, _lobby.Revision))
                return Refuse("Состав изменился или голос уже принят.");
            else if (_lobby.Campaign is { } start)
            {
                if (_workshop != null) AcceptRun(start);
                else if (!Persist(NetworkJournal.Start(_format!, start), start))
                {
                    ResetLobby();
                    Publish();
                    return Refuse(_writeError!);
                }
                _requests.ForgetLobby();
            }
        }
        else if (_paused)
        {
            if (action != $"resume-{_vote:N}" || !_run.Alive(seat) || _seats[seat].Resumed || !Living.All(Present))
                return Refuse("Поход на паузе. Ждём остальных.");
            _seats[seat].Resumed = true;
            if (Living.All(i => _seats[i].Resumed))
            {
                _paused = false;
                _writeError = null;
                ClearResumptions();
            }
        }
        else if (_discussion?.Pending is { } pending)
        {
            if (action == $"no-{_vote:N}" && (pending.Required.Contains(seat) || pending.Decision.Seat == seat))
            {
                if (pending.Decision is PartyDecision.Brace) _declinedBy = seat;
                _discussion = null;
            }
            else if (action == $"yes-{_vote:N}" && pending.Waiting.Contains(seat))
            {
                var consent = new PartyDecision.Confirm(seat, pending.Number);
                if (!_discussion.Play(seat, consent)) return Refuse("Предложение больше не действует.");
                if (_discussion.Pending == null)
                    return Commit(seat, request, _discussion);
            }
            else return Refuse("Голосование завершено или вы уже ответили.");
        }
        else if (action.StartsWith("signal:", StringComparison.Ordinal))
        {
            if (!Signal(_run, seat, action)) return Refuse("Сигнал недоступен. Проверьте цель и текущий ход.");
        }
        else if (action.StartsWith("section-", StringComparison.Ordinal))
        {
            bool back = action == "section-back";
            var viewer = _seats[seat];
            if (back ? viewer.Section == null : !_board.Sections(_run, seat, viewer.BagPage, viewer.Section).Any(c => c.Id == action))
                return Refuse("Раздел недоступен.");
            viewer.OpenSection(back ? null : action[8..], ++_sequence);
            return new(true, "Раздел отряда", View(seat), request.Id);
        }
        else if (RequestedPage(_run, seat, action) is int page)
        {
            _seats[seat].Browse(page, ++_sequence);
            return new(true, "Сумка", View(seat), request.Id);
        }
        else
        {
            var option = Available(_run, seat).FirstOrDefault(c => c.Id == action);
            if (option == null) return Refuse("Выберите действие из списка.");
            var candidate = _workshop?.Restore(_run) ?? _journal!.Restore();
            if (!candidate.Play(seat, option.Decision)) return Refuse("Сейчас это действие недоступно.");
            if (candidate.Pending == null) return Commit(seat, request, candidate);
            foreach (var member in _seats) member.CloseSection();
            _declinedBy = null;
            _discussion = candidate;
            _vote = Guid.NewGuid();
        }

        _requests.Remember(seat, request);
        Publish();
        return new(true, "Принято.", View(seat), request.Id);
    }
}
