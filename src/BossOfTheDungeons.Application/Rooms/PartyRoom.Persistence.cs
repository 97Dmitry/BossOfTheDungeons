using System.Collections.Immutable;

namespace BossOfTheDungeons.Application.Rooms;

public sealed partial class PartyRoom
{
    private Reply Commit(int seat, GameRequest request, PartyCampaign candidate)
    {
        ImmutableArray<PartyDecision> batch = [.. candidate.History.Skip(_run!.History.Count)];
        _discussion = null;
        var next = _journal!.Append(new NetworkCommit(seat, request.Id, request.Action, batch));
        bool accepted = Persist(next, candidate);
        Publish();
        return new(accepted, accepted ? $"Сохранено · ревизия {Revision}." : _writeError!, View(seat),
            request.Id, AppliedAt: accepted ? Revision : null);
    }

    private bool Persist(NetworkJournal next, PartyCampaign candidate)
    {
        switch (_writer.Commit(_journal, next))
        {
            case WriteOutcome.Indeterminate:
                _stopped = true;
                _writeError = "Не удалось подтвердить состояние журнала. Новые команды заблокированы.";
                return false;
            case WriteOutcome.Unchanged:
                _writeError = "Запись не удалась. Действие отменено. Проверьте файл и свободное место.";
                _paused = _run != null;
                _vote = Guid.NewGuid();
                ClearResumptions();
                return false;
        }
        _requests.Observe(next);
        _writeError = null;
        _journal = next;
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
        _archive?.Update(candidate, next);
        return true;
    }
}
