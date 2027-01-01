namespace BossOfTheDungeons.Application.Rooms;

// Built from the committed prefix on restart and updated under the room gate.
// The same request id may legitimately be used by two different seats.
internal sealed class RequestLedger
{
    internal sealed record Receipt(Guid Id, string Action, int Revision);

    private const int VoteLimit = 256;
    private readonly Dictionary<(int Seat, Guid Id), Receipt> _committed = [];
    private readonly Dictionary<int, Receipt> _last = [];
    private readonly Dictionary<(int Seat, Guid Id), string> _temporary = [];
    private readonly Queue<(int Seat, Guid Id)> _order = [];

    public void Observe(IReadOnlyList<NetworkCommit> commits)
    {
        // Relinquishing ownership advances no revisions. Only index new commits.
        for (int i = _committed.Count; i < commits.Count; i++)
        {
            var command = commits[i];
            var receipt = new Receipt(command.RequestId, command.ActionId, i + 1);
            _committed.Add((command.Seat, command.RequestId), receipt);
            _last[command.Seat] = receipt;
        }
    }

    public Receipt? Last(int seat) => _last.GetValueOrDefault(seat);

    public void RecordPractice(int seat, GameRequest request, int revision)
    {
        Remember(seat, request);
        _last[seat] = new(request.Id, request.Action, revision);
    }

    public void ForgetLobby()
    {
        _temporary.Clear();
        _order.Clear();
    }

    public void Remember(int seat, GameRequest request)
    {
        var key = (seat, request.Id);
        if (_temporary.Count >= VoteLimit) _temporary.Remove(_order.Dequeue());
        _temporary.Add(key, request.Action);
        _order.Enqueue(key);
    }

    // Check retries before revision and turn. Another player may already have
    // taken a turn since the response was lost. Status queries are seat-private.
    public Reply? Lookup(int seat, GameRequest request, bool practice = false)
    {
        Reply Conflict() => new(false, "Номер запроса уже использован.", Id: request.Id);

        if (request.Action.StartsWith("request:", StringComparison.Ordinal) &&
            Guid.TryParseExact(request.Action.AsSpan(8), "N", out var check))
        {
            if (practice && _temporary.TryGetValue((seat, check), out var action))
                return new(true, $"Запрос принят · {action}.", Id: request.Id);
            if (!_committed.TryGetValue((seat, check), out var receipt))
                return new(false, "В журнале нет вашего запроса.", Id: request.Id);
            return new(true, $"Принято · ревизия {receipt.Revision} · {receipt.Action}.",
                Id: request.Id, AppliedAt: receipt.Revision);
        }

        if (_committed.TryGetValue((seat, request.Id), out var old))
            return old.Action == request.Action && !request.Preview
                ? new(true, $"Уже принято · ревизия {old.Revision}.", Id: request.Id, AppliedAt: old.Revision)
                : Conflict();
        if (_temporary.TryGetValue((seat, request.Id), out var prior))
            return prior == request.Action && !request.Preview
                ? new(true, "Запрос уже обработан.", Id: request.Id)
                : Conflict();
        return null;
    }
}
