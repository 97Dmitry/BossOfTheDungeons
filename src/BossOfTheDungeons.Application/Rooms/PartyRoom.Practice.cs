namespace BossOfTheDungeons.Application.Rooms;

public sealed partial class PartyRoom
{
    private readonly PracticeBoard? _practice;
    private int _practiceRevision;
    private int _practiceGeneration = 1;
    private sealed record Rewind(string Action, int Proposer, HashSet<int> Votes);
    private Rewind? _rewind;

    // A recording supplies the anonymised roster. This room never acquires
    // a campaign store, a host transfer permit or access to the original save.
    public PartyRoom(BattleRecording recording, int turn, IPartyBoard board)
    {
        if (recording.Party is not { } party)
            throw new InvalidDataException("Для совместной пробы нужна запись боя отряда.");
        var positions = recording.PartyPositions;
        int last = positions.Count - 1;
        int limit = recording.PartyPracticeTurns;
        if (limit == 0) throw new InvalidDataException("Отряд погиб до первого хода.");
        if (turn < 1 || turn > limit)
            throw new InvalidDataException(limit == 1 ? "В этой записи доступен только ход 1." :
                $"Укажите номер хода от 1 до {limit}.");
        var point = PartyPracticePoint.At(party, positions[Math.Min(turn, last)])
            ?? throw new InvalidDataException("Не удалось открыть выбранный ход.");
        _board = board;
        _practice = new(point.Start(turn > last && last > 0), board);
        _run = _practice.Run;
        _lobby = new PartyLobby(_run);
        _seed = _run.Seed;
        _seats = [.. _run.Roster.Select(_ => new RoomSeat())];
        _seats[Owner].Attach(Local, allowReturn: false);
    }

    private RoomView PracticeView(int seat)
    {
        var table = _practice!;
        var (admissions, options) = _board.Present(Admissions(seat));
        List<string> lines = [.. admissions, $"Проба отряда · без сохранения · действий {table.Practice.Count}"];
        List<MenuChoice> choices = [.. options];
        if (!Seats.All(Present))
        {
            lines.Add("Пауза · для входа укажите имя и класс из записи.");
            foreach (int i in Seats)
            {
                var member = table.Run.Roster[i];
                lines.Add($"{member.Name} · {Archetypes.For(member.Class).Name} · {(Present(i) ? "в комнате" : "ждём")}");
            }
        }
        else if (_rewind is { } vote)
        {
            string change = vote.Action == "practice:undo" ? "отменить последнее действие" : "начать пробу заново";
            lines.Add($"Предлагает герой {vote.Proposer + 1} · {change}.");
            lines.Add($"Ждём ответа · {string.Join(", ", Seats.Except(vote.Votes).Select(i => i + 1))}");
            if (!vote.Votes.Contains(seat)) choices.Add(new("practice:agree", "Подтвердить"));
            choices.Add(new("practice:cancel", "Оставить как есть"));
        }
        else
        {
            choices.AddRange(table.Choices(seat).Select(option => new MenuChoice(option.Id, option.Label)));
            if (table.Run.Pending == null && table.Practice.Count > 0)
            {
                choices.Add(new("practice:undo", "Предложить отменить действие"));
                choices.Add(new("practice:retry", "Предложить начать заново"));
            }
            if (table.Run.Pending == null && !table.Practice.Finished)
                choices.Add(new("practice:compare", "Сравнить с записью"));
        }
        lines.AddRange(table.Lines(seat));
        var last = _requests.Last(seat);
        return new(Attempt, Generation, Revision, _seats[seat].Sequence, seat, [.. lines], [.. choices],
            _seats[seat].Ticket, last?.Id, last?.Revision, Battle: table.Battle(Present),
            FinalBattle: table.FinalBattle(Present), IsPractice: true);
    }

    private Reply PreviewPractice(int seat, GameRequest request)
    {
        if (_rewind == null && Seats.All(Present) && _practice!.Run.Pending == null && !_practice.Practice.Finished)
        {
            if (request.Action == "practice:compare")
                return new(true, "Сравнение с записью", View(seat), request.Id, _practice.Practice.Comparison());
            if (_practice.Preview(seat, request.Action) is { } lines)
                return new(true, "Прогноз", View(seat), request.Id, lines);
        }
        return new(false, "Сейчас прогноз недоступен.", View(seat), request.Id);
    }

    private Reply PlayPractice(int seat, GameRequest request)
    {
        var table = _practice!;
        var trial = table.Practice;
        Reply Refuse() => new(false, "Сейчас это действие недоступно.", View(seat), request.Id);
        if (!Seats.All(Present)) return Refuse();
        if (_rewind is { } vote)
        {
            if (request.Action == "practice:cancel") _rewind = null;
            else if (request.Action != "practice:agree" || !vote.Votes.Add(seat)) return Refuse();
            else if (vote.Votes.Count == Size)
            {
                if (vote.Action == "practice:undo") trial.Undo();
                else trial.Retry();
                _rewind = null;
                // Keep receipts and revision numbers monotonic across rewinds.
                // A new generation also clears any queued animation on clients.
                _practiceGeneration++;
                _practiceRevision++;
            }
        }
        else if (request.Action is "practice:undo" or "practice:retry")
        {
            if (trial.Count == 0 || table.Run.Pending != null) return Refuse();
            _rewind = new(request.Action, seat, [seat]);
        }
        else
        {
            int before = trial.Count;
            if (!table.Play(seat, request.Action)) return Refuse();
            if (trial.Count != before) _practiceRevision++;
        }
        _run = table.Run;
        _requests.RecordPractice(seat, request, Revision);
        Publish();
        return new(true, "Принято.", View(seat), request.Id, AppliedAt: Revision);
    }

    private void CancelPracticeVotes()
    {
        _rewind = null;
        if (_practice!.Run.Pending == null) return;
        _practice.Practice.Undo();
        _run = _practice.Run;
    }
}
