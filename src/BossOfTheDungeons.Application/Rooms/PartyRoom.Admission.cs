using System.Security.Cryptography;

namespace BossOfTheDungeons.Application.Rooms;

public sealed partial class PartyRoom
{
    private sealed record Applicant(string Connection, PartyMember Member, int Seat, string Code, Guid Id);
    private readonly List<Applicant> _applicants = [];

    public Reply Join(string connection, JoinRequest request)
    {
        lock (_gate)
        {
            if (_stopped || string.IsNullOrEmpty(connection) || SeatOf(connection) >= 0 ||
                _applicants.Any(a => a.Connection == connection))
                return new(false, "Вы уже подключены или игра остановлена.");
            if (request is not { Protocol: RoomProtocol.Version, Rules: RulesEdition.Version, Edition: RulesEdition.Party })
                return new(false, $"Версии не совпадают. У хоста протокол {RoomProtocol.Version} и правила v{RulesEdition.Version}.{RulesEdition.Party}. " +
                    (request == null || request.Protocol < RoomProtocol.Version || request.Rules < RulesEdition.Version ||
                     request.Edition < RulesEdition.Party ? "Обновите клиент." : "Обновите хост."));
            // Check before allocating an applicant or evicting an existing ticket.
            // All admitted seats refer to the same immutable graph even on rejoin.
            if (ModStamp.Difference(_workshop?.Mod, request.Mod) is { } mismatch) return new(false, mismatch);
            if (!Character.ValidName(request.Name) || !Enum.IsDefined(request.Class) || request.Seen < 0)
                return new(false, "Проверьте имя и класс героя.");

            var member = new PartyMember(request.Name.Trim(), request.Class);
            if (Transferred)
            {
                if (request.Recovery != _journal!.Transfer || member != _lobby.Roster[_journal.Transfer!.To] || request.Ticket != null)
                    return new(false, "Хост уже передан. Чтобы снова получить разрешение, укажите копию этой передачи.");
            }
            else if (request.Recovery != null) return new(false, "Прежний хост ещё не подтвердил передачу.");
            if (request.Ticket != null)
            {
                int seat = Array.FindIndex(_seats, s => s.Ticket == request.Ticket);
                if (seat < 0 || seat == Owner || _lobby.Roster[seat] != member || request.Seen > Revision)
                    return new(false, "Не удалось вернуть место. Подключитесь заново и сверьте код с хостом.");
                if (_seats[seat].Connection is { } old)
                {
                    Disconnected(seat);
                    Updated?.Invoke(old, new(Guid.Empty, 0, 0, ++_sequence, -1, ["Ваше место занято в другом сеансе."], []));
                }
                Attach(connection, seat);
                Publish();
                return new(true, "Вы снова в отряде.", View(seat));
            }
            int free = _run == null ? Seats.FirstOrDefault(i => !Present(i), -1)
                : Seats.FirstOrDefault(i => !Present(i) && _lobby.Roster[i] == member, -1);
            if (free < 0 || _applicants.Count >= 8 ||
                _run == null && _lobby.Roster.Any(m => m?.Name.Equals(member.Name, StringComparison.OrdinalIgnoreCase) == true))
                return new(false, "Место недоступно. Проверьте имя, класс и приглашение.");

            string code;
            do code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
            while (_applicants.Any(a => a.Code == code));
            _applicants.Add(new(connection, member, free, code, Guid.NewGuid()));
            Publish();
            return new(true, $"Сверьте с хостом код {code} и имя «{member.Name}». Ждём решения хоста.");
        }
    }

    private void Attach(string connection, int seat)
    {
        _seats[seat].Attach(connection, allowReturn: !Transferred);
        if (_run == null) ResetLobby();
        foreach (var other in _applicants.Where(a => a.Seat == seat).ToArray())
        {
            int free = _run == null && _lobby.Roster.All(m => !string.Equals(m?.Name, other.Member.Name, StringComparison.OrdinalIgnoreCase))
                ? Seats.FirstOrDefault(i => !Present(i), -1) : -1;
            if (free >= 0) _applicants[_applicants.IndexOf(other)] = other with { Seat = free };
            else Reject(other);
        }
    }

    private void Reject(Applicant applicant)
    {
        _applicants.Remove(applicant);
        Updated?.Invoke(applicant.Connection, new(Guid.Empty, 0, 0, ++_sequence, -1, ["Заявка закрыта. Уточните у хоста, свободно ли место."], []));
    }

    public void Leave(string connection)
    {
        lock (_gate)
        {
            int seat = SeatOf(connection);
            if (seat >= 0 && seat != Owner)
            {
                Disconnected(seat);
                if (_run == null)
                {
                    _seats[seat].RevokeReturn();
                    ResetLobby();
                }
            }
            else if (_applicants.RemoveAll(a => a.Connection == connection) == 0) return;
            Publish();
        }
    }

    private void Disconnected(int seat)
    {
        _seats[seat].Disconnect();
        if (_practice != null)
        {
            CancelPracticeVotes();
            return;
        }
        if (_offered?.To == seat) CancelTransfer();
        if (_run == null || _run.State is CampaignState.Fallen or CampaignState.Victory) return;
        if (_run.Alive(seat))
        {
            ClearSignals();
            _paused = true;
            ClearResumptions();
            _vote = Guid.NewGuid();
            _discussion = null;
        }
        else if (_discussion?.Pending?.Required.Contains(seat) == true)
            _discussion = null;
    }

    private void ResetLobby()
    {
        var next = new PartyLobby(Size, _seed, _workshop?.Entry);
        foreach (int i in Seats.Where(Present))
            next.Choose(i, _lobby.Roster[i]!);
        _lobby = next;
        _vote = Guid.NewGuid();
    }
}
