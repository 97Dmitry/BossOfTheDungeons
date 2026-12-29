using System.Security.Cryptography;
using BossOfTheDungeons.Persistence;

namespace BossOfTheDungeons.Network;

// The same gate protects admission, a vote, the check of a sender's current seat
// and publication of a durable turn. Listeners only enqueue immutable snapshots.
internal sealed partial class PartyRoom : IPartyEndpoint, IHandoffEndpoint
{
    internal const string Local = "local-host";
    private readonly Lock _gate = new();
    private readonly Func<NetworkJournal?> _load;
    private readonly Action<NetworkJournal> _write;
    private readonly Action<PartyCampaign>? _archive;
    private readonly int _seed;
    private readonly string?[] _connections;
    private readonly string?[] _tickets;
    private readonly bool[] _resumed;
    private readonly int[] _bagPages;
    private readonly string?[] _sections;
    private int Owner => _journal?.HostSeat ?? 0;
    private readonly Guid _lobbyId = Guid.NewGuid();
    private Guid _vote = Guid.NewGuid();
    private long _sequence;
    private readonly long[] _shownSequence;
    private bool _paused;
    private bool _stopped;
    private string? _writeError;
    private PartyLobby _lobby;
    private PartyCampaign? _run;
    private PartyCampaign? _discussion;
    private NetworkJournal? _journal;
    private PartyCampaign? Shown => _discussion ?? _run;
    private int Size => _connections.Length;
    private Guid Attempt => _journal?.AttemptId ?? _lobbyId;
    private int Revision => _journal?.Revision ?? 0;
    private int Generation => _journal?.Generation ?? 1;
    private IEnumerable<int> Seats => Enumerable.Range(0, Size);
    private IEnumerable<int> Living => Seats.Where(i => _run?.Alive(i) ?? true);
    private bool Present(int seat) => _connections[seat] != null;
    public event Action<string, RoomView>? Updated;

    // The owner holds the save lock from before reading the file until server shutdown.
    public PartyRoom(PartyMember? host, int? size, int? seed, Func<NetworkJournal?> load,
        Action<NetworkJournal> write, Action<PartyCampaign>? archive = null)
    {
        _load = load;
        _write = write;
        _archive = archive;
        _journal = load();
        if (_journal != null)
        {
            if (seed != null || size != null || host != null)
                throw new InvalidDataException("Состав и сид уже записаны. Для продолжения укажите только адрес и файл.");
            if (_journal.Status == HostStatus.Waiting)
                throw new InvalidDataException("Сначала получите разрешение прежнего хоста.");
            _run = _journal.Restore();
            _lobby = new PartyLobby(_run);
        }
        else
        {
            _lobby = new PartyLobby(size ?? 2, seed ?? RandomNumberGenerator.GetInt32(int.MaxValue));
            if (host == null || !_lobby.Choose(0, host))
                throw new InvalidDataException("Нужен герой хоста.");
        }
        _seed = _lobby.Seed;
        _connections = new string?[_lobby.Roster.Count];
        _connections[Owner] = Local;
        _tickets = new string?[Size];
        _resumed = new bool[Size];
        _bagPages = new int[Size];
        _sections = new string?[Size];
        _shownSequence = new long[Size];
        _paused = _run != null && (Generation > 1 || !Living.All(Present));
    }

    public RoomView HostView()
    {
        lock (_gate) return View(Owner);
    }

    private sealed record Applicant(string Connection, PartyMember Member, int Seat, string Code, Guid Id);
    private readonly List<Applicant> _applicants = [];

    public Reply Join(string connection, JoinRequest request)
    {
        lock (_gate)
        {
            if (_stopped || string.IsNullOrEmpty(connection) || _connections.Contains(connection) ||
                _applicants.Any(a => a.Connection == connection))
                return new(false, "Подключение уже использовано или игра остановлена.");
            if (request is not { Protocol: 2, Rules: Replay.CurrentVersion, Edition: Replay.CurrentRevision })
                return new(false, "Версии не совпадают. У хоста протокол 2 и правила v15.1. " +
                    (request == null || request.Protocol < 2 || request.Rules < Replay.CurrentVersion ||
                     request.Edition < Replay.CurrentRevision ? "Обновите клиент." : "Обновите хост."));
            if (!Character.ValidName(request.Name) || !Enum.IsDefined(request.Class) || request.Seen < 0)
                return new(false, "Проверьте имя и класс героя.");

            var member = new PartyMember(request.Name.Trim(), request.Class);
            if (Transferred)
            {
                if (request.Recovery != _journal!.Transfer || member != _lobby.Roster[_journal.Transfer!.To] || request.Ticket != null)
                    return new(false, "Хост передан. Только повторная доставка по совпадающей копии.");
            }
            else if (request.Recovery != null) return new(false, "Передача ещё не подтверждена прежним хостом.");
            if (request.Ticket != null)
            {
                int seat = Array.IndexOf(_tickets, request.Ticket);
                if (seat < 0 || seat == Owner || _lobby.Roster[seat] != member || request.Seen > Revision)
                    return new(false, "Право возврата утрачено. Нужна новая сверка с хостом.");
                if (_connections[seat] is { } old)
                {
                    Disconnected(seat);
                    Updated?.Invoke(old, new(Guid.Empty, 0, 0, ++_sequence, -1, ["Место восстановлено в другом соединении."], []));
                }
                Attach(connection, seat);
                Publish();
                return new(true, "Возвращение подтверждено.", View(seat));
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
            return new(true, $"Сверьте с хостом код {code} · {member.Name}. Ждём допуска.");
        }
    }

    private void Attach(string connection, int seat)
    {
        _connections[seat] = connection;
        _tickets[seat] = Transferred ? null : Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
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
        Updated?.Invoke(applicant.Connection, new(Guid.Empty, 0, 0, ++_sequence, -1, ["Заявка закрыта."], []));
    }

    public void Leave(string connection)
    {
        lock (_gate)
        {
            int seat = Array.IndexOf(_connections, connection);
            if (seat >= 0 && seat != Owner)
            {
                Disconnected(seat);
                if (_run == null)
                {
                    _tickets[seat] = null;
                    ResetLobby();
                }
            }
            else if (_applicants.RemoveAll(a => a.Connection == connection) == 0) return;
            Publish();
        }
    }

    private void Disconnected(int seat)
    {
        _connections[seat] = null;
        _sections[seat] = null;
        if (_offered?.To == seat) CancelTransfer();
        if (_run == null || _run.State == CampaignState.Fallen) return;
        if (_run.Alive(seat))
        {
            _paused = true;
            Array.Clear(_resumed);
            _vote = Guid.NewGuid();
            _discussion = null;
        }
        else if (_discussion?.Pending?.Required.Contains(seat) == true)
            _discussion = null;
    }

    private void ResetLobby()
    {
        var next = new PartyLobby(Size, _seed);
        foreach (int i in Seats.Where(Present))
            next.Choose(i, _lobby.Roster[i]!);
        _lobby = next;
        _vote = Guid.NewGuid();
    }

    private void Publish()
    {
        Array.Fill(_shownSequence, ++_sequence);
        foreach (int i in Seats.Where(Present))
            Updated?.Invoke(_connections[i]!, View(i));
    }

    private RoomView View(int seat)
    {
        List<string> lines = [];
        List<MenuChoice> choices = [];
        if (_stopped) lines.Add("Игра остановлена. Проверьте целостность файла похода.");
        if (_writeError != null) lines.Add(_writeError);
        if (seat == Owner && !_stopped)
            foreach (var a in _applicants)
            {
                string name = $"{a.Member.Name} · {Labels.Class(a.Member.Class)}";
                lines.Add($"Заявка {a.Code} · {name}. Сверьте код с другом.");
                choices.Add(new($"allow-{a.Id:N}", $"Допустить {a.Code} · {name}"));
                choices.Add(new($"deny-{a.Id:N}", $"Отклонить {a.Code}"));
            }
        if (Shown is not { } run)
        {
            lines.Add("Сбор отряда. Сохранение у хоста.");
            lines.Add("При передаче хоста новый владелец получит сид и историю решений всех героев, включая покупки и награды.");
            lines.Add("Находки личные. Опыт общий. При гибели всех без возврата поход окончен.");
            foreach (int i in Seats)
            {
                string who = _lobby.Roster[i] is { } m ? $"{m.Name} · {Labels.Class(m.Class)}" : "свободно";
                lines.Add($"{i + 1}. {who}" + (_lobby.Confirmed[i] ? " · готов" : ""));
            }
            if (!_stopped && Seats.All(Present))
            {
                if (!_lobby.Confirmed[seat]) choices.Add(new($"ready-{_vote:N}", "Подтвердить состав"));
                choices.Add(new($"reset-{_vote:N}", "Снять готовность"));
            }
        }
        else
        {
            lines.Add($"Хост · {run.Heroes[Owner].Name} · поколение {Generation} · поход {Attempt:N}");
            if (Revision > 0)
            {
                var lastCommand = _journal!.Commits[^1];
                lines.Add($"Принято · {run.Heroes[lastCommand.Seat].Name} · ревизия {Revision}" +
                    (lastCommand.Seat == seat ? $" · {lastCommand.ActionId}" : ""));
            }
            lines.AddRange(PartyBoard.Describe(run, seat, _bagPages[seat], _sections[seat]));
            foreach (int i in Seats.Where(i => !Present(i))) lines.Add($"{run.Heroes[i].Name} · нет связи");
            if (Transferred || _offered != null)
            {
                if (!_stopped) TransferOptions(seat, lines, choices);
            }
            else if (_paused)
            {
                lines.Add("Пауза. Нужны связь и согласие всех живых.");
                foreach (int i in Living.Where(i => _resumed[i])) lines.Add($"{run.Heroes[i].Name} · готов продолжить");
                if (!_stopped && Living.All(Present) && run.Alive(seat) && !_resumed[seat])
                    choices.Add(new($"resume-{_vote:N}", "Продолжить поход"));
            }
            else if (!_stopped && run.Pending is { } proposal)
            {
                if (proposal.Waiting.Contains(seat)) choices.Add(new($"yes-{_vote:N}", "Подтвердить предложение"));
                if (proposal.Required.Contains(seat) || proposal.Decision.Seat == seat)
                    choices.Add(new($"no-{_vote:N}", "Отменить предложение"));
            }
            else if (!_stopped)
            {
                if (_sections[seat] == null) choices.AddRange(PartyBoard.Sections(run, seat, _bagPages[seat]));
                else choices.Add(new("section-back", "Назад в лагерь"));
                choices.AddRange(BagNavigation(run, seat));
                choices.AddRange(Available(run, seat).Select(c => new MenuChoice(c.Id, c.Label)));
            }
            if (!_stopped && !Transferred && _offered == null && seat == Owner)
            {
                // In the line-oriented client keep transfers on the first
                // page, after the primary game controls whenever possible.
                var targets = Living.Where(i => i != Owner && Present(i)).Select(i =>
                    new MenuChoice($"handoff:{i}", $"Передать хост · {run.Heroes[i].Name}")).ToArray();
                choices.InsertRange(Math.Min(choices.Count, 9 - targets.Length), targets);
            }
        }
        int last = Revision;
        while (last > 0 && _journal!.Commits[last - 1].Seat != seat) last--;
        return new(Attempt, Generation, Revision, _shownSequence[seat], seat, [.. lines], [.. choices], _tickets[seat],
            last > 0 ? _journal!.Commits[last - 1].RequestId : null, last > 0 ? last : null,
            _offered?.To == seat ? _offered : null, Transferred);
    }

    private IEnumerable<MenuChoice> BagNavigation(PartyCampaign run, int seat)
    {
        if (run.State != CampaignState.Camp || !run.Alive(seat)) yield break;
        int page = _bagPages[seat];
        if (page > 0) yield return new($"bag:{page - 1}", "Сумка · новее");
        if (page < PartyBoard.LastBagPage(run.Heroes[seat])) yield return new($"bag:{page + 1}", "Сумка · старее");
    }

    private IEnumerable<BoardChoice> Available(PartyCampaign run, int seat) =>
        PartyBoard.Choices(run, seat, _bagPages[seat], _sections[seat]).Where(c => c.Decision is not PartyDecision.Revive revival || Present(revival.To));
}
