using System.Collections.Immutable;

namespace BossOfTheDungeons.Application.Rooms;

public sealed partial class PartyRoom
{
    private Reply Commit(int seat, GameRequest request, PartyCampaign candidate)
    {
        ImmutableArray<PartyDecision> batch = [.. candidate.History.Skip(_run!.History.Count)];
        _discussion = null;
        var commit = new NetworkCommit(seat, request.Id, request.Action, batch);
        if (_workshop != null)
        {
            _workshop.Append(commit);
            AcceptRun(candidate);
            Publish();
            return new(true, $"Мастерская · ревизия {Revision}.", View(seat), request.Id, AppliedAt: Revision);
        }
        bool accepted = Persist(_journal!.Append(commit), candidate);
        Publish();
        return new(accepted, accepted ? $"Сохранено · ревизия {Revision}." : _writeError!, View(seat),
            request.Id, AppliedAt: accepted ? Revision : null);
    }

    private bool Persist(NetworkJournal next, PartyCampaign candidate)
    {
        ClearSignals();
        switch (_writer!.Commit(_journal, next))
        {
            case WriteOutcome.Indeterminate:
                _stopped = true;
                _writeError = "Неясно, сохранилось ли действие. Игра остановлена. Хосту нужно заново открыть файл отряда и сверить последний ход.";
                return false;
            case WriteOutcome.Unchanged:
                _writeError = "Запись не удалась. Действие отменено. Проверьте доступ к файлу и место на диске.";
                _paused = _run != null;
                _vote = Guid.NewGuid();
                ClearResumptions();
                return false;
        }
        _journal = next;
        AcceptRun(candidate);
        _archive?.Update(candidate, next);
        return true;
    }

    private void AcceptRun(PartyCampaign candidate)
    {
        ClearSignals();
        _requests.Observe(Commits);
        _writeError = null;
        foreach (int i in Seats)
            _seats[i].CloseSection(resetBag: _run?.Heroes[i].Inventory.Bag.Count != candidate.Heroes[i].Inventory.Bag.Count);
        _run = candidate;
        // A return can bring back a hero who disconnected while spectating.
        if (!Living.All(Present))
        {
            _paused = true;
            _vote = Guid.NewGuid();
            ClearResumptions();
        }
    }
}
