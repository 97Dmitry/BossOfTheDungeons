using System.Security.Cryptography;
using BossOfTheDungeons.Application.Workshop;

namespace BossOfTheDungeons.Application.Rooms;

// The same gate protects admission, a vote, the check of a sender's current seat
// and publication of a durable turn. Listeners only enqueue immutable snapshots.
public sealed partial class PartyRoom : IPartyEndpoint, IHandoffEndpoint
{
    public const string Local = "local-host";
    private readonly Lock _gate = new();
    private readonly JournalWriter? _writer;
    private readonly RequestLedger _requests = new();
    private readonly IJournalFormat? _format;
    private readonly WorkshopPartyJournal? _workshop;
    private readonly IPartyBoard _board;
    private readonly RunArchive? _archive;
    private readonly int _seed;
    private readonly RoomSeat[] _seats;
    private int Owner => _journal?.HostSeat ?? 0;
    private readonly Guid _lobbyId = Guid.NewGuid();
    private Guid _vote = Guid.NewGuid();
    private long _sequence;
    private bool _paused;
    private bool _stopped;
    private string? _writeError;
    private PartyLobby _lobby;
    private PartyCampaign? _run;
    private PartyCampaign? _discussion;
    private NetworkJournal? _journal;
    private PartyCampaign? Shown => _discussion ?? _run;
    private int Size => _seats.Length;
    private Guid Attempt => _practice != null ? _lobbyId : _run?.AttemptId ?? _lobbyId;
    private IReadOnlyList<NetworkCommit> Commits => _journal?.Commits ?? _workshop?.Commits ?? [];
    private int Revision => _practice != null ? _practiceRevision : Commits.Count;
    private int Generation => _journal?.Generation ?? _practiceGeneration;
    private IEnumerable<int> Seats => Enumerable.Range(0, Size);
    private IEnumerable<int> Living => Seats.Where(i => _run?.Alive(i) ?? true);
    private bool Present(int seat) => _seats[seat].Connection != null;
    private int SeatOf(string connection) => string.IsNullOrEmpty(connection)
        ? -1 : Array.FindIndex(_seats, seat => seat.Connection == connection);

    private void ClearResumptions()
    {
        foreach (var seat in _seats) seat.Resumed = false;
    }

    public event Action<string, RoomView>? Updated;

    // The owner holds the save lock from before reading the file until server shutdown.
    public PartyRoom(PartyMember? host, int? size, int? seed, INetworkJournalStore store,
        IJournalFormat format, IPartyBoard board, RunArchive? archive = null)
        : this(host, size, seed, board, store, format, archive, null) { }

    public PartyRoom(PartyMember host, int? size, int? seed, HallPack pack, IPartyBoard board)
        : this(host, size, seed ?? 37, board, null, null, null, new WorkshopPartyJournal(pack)) { }

    private PartyRoom(PartyMember? host, int? size, int? seed, IPartyBoard board,
        INetworkJournalStore? store, IJournalFormat? format, RunArchive? archive, WorkshopPartyJournal? workshop)
    {
        _workshop = workshop;
        _writer = store == null ? null : new(store);
        _format = format;
        _board = board;
        _archive = archive;
        _journal = store?.ReadNetwork();
        if (_journal != null)
        {
            if (seed != null || size != null || host != null)
                throw new InvalidDataException("Состав и сид уже записаны. Для продолжения укажите адрес и файл отряда.");
            if (_journal.Status == HostStatus.Waiting)
                throw new InvalidDataException("Сначала получите разрешение прежнего хоста.");
            _run = _journal.Restore();
            _requests.Observe(Commits);
            _lobby = new PartyLobby(_run);
        }
        else
        {
            _lobby = new PartyLobby(size ?? 2, seed ?? RandomNumberGenerator.GetInt32(int.MaxValue), workshop?.Entry);
            if (host == null || !_lobby.Choose(0, host))
                throw new InvalidDataException("Нужен герой хоста.");
            store?.PrepareNetwork();
        }
        _seed = _lobby.Seed;
        _seats = [.. _lobby.Roster.Select(_ => new RoomSeat())];
        _seats[Owner].Attach(Local, allowReturn: false);
        _paused = _run != null && (Generation > 1 || !Living.All(Present));
    }

    public RoomView HostView()
    {
        lock (_gate) return View(Owner);
    }
}
