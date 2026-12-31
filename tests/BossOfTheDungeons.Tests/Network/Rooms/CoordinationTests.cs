namespace BossOfTheDungeons.Tests.Network;

public sealed class CoordinationTests
{
    private static readonly string[] Names = ["Ива", "Лис", "Иней", "Руна"];
    private static string Connection(int seat) => seat == 0 ? PartyRoom.Local : Names[seat];
    private readonly Dictionary<string, RoomView> _views = [];
    private PartyRoom _room = null!;
    private NetworkJournal? _disk;
    private NetworkJournal Journal => Assert.IsType<NetworkJournal>(_disk);
    private bool _rejectWrite;
    private RoomView View(int seat) => seat == 0 ? _room.HostView() : _views[Connection(seat)];
    private RoomBattle Battle => Assert.IsType<RoomBattle>(View(0).Battle);

    private void Open(int size = 2)
    {
        bool start = _disk == null;
        _room = new(start ? new PartyMember(Names[0], CharacterClassEnum.Mage) : null,
            start ? size : null, start ? 37 : null,
            new InMemoryJournalStore(() => _disk, journal =>
            {
                if (_rejectWrite) throw new IOException();
                _disk = journal;
            }), NetworkJournalJson.Instance, new PartyBoard());
        _views.Clear();
        _room.Updated += (client, state) => _views[client] = state;
        for (int i = 1; i < size; i++) Admit(i);
        if (!start) return;
        for (int i = 0; i < size; i++) Take(i, "ready-");
        Reject(1, "signal:ready");
        Take(0, "enter:shelter");
        for (int i = 0; i < size; i++) Take(i, "yes-");
        Assert.Equal(0, Battle.ActiveSeat);
    }

    private void Admit(int seat)
    {
        Assert.True(_room.Join(Connection(seat), new(Names[seat], CharacterClassEnum.Warrior)).Accepted);
        Take(0, "allow-");
    }

    private GameRequest Request(int seat, string action)
    {
        var v = View(seat);
        return new(v.Attempt, v.Generation, v.Revision, Guid.NewGuid(), action, Sequence: v.Sequence);
    }

    private GameRequest Pick(int seat, string prefix) =>
        Request(seat, Assert.Single(View(seat).Choices, c => c.Id.StartsWith(prefix, StringComparison.Ordinal)).Id);

    private GameRequest Take(int seat, string prefix)
    {
        var request = Pick(seat, prefix);
        var reply = _room.Send(Connection(seat), request);
        Assert.True(reply.Accepted, reply.Message);
        return request;
    }

    private void Reject(int seat, string action) =>
        Assert.False(_room.Send(Connection(seat), Request(seat, action)).Accepted);

    private static object[] State(RoomBattle battle) =>
        [.. battle.Heroes.Select(h => (object)(h.Life, h.Barrier, h.Mana, h.Readiness)), battle.Time, battle.ActiveSeat!.Value];

    [Fact]
    public void MarksArePublicForOneDecisionButForecastsArePrivate()
    {
        Open();
        var start = Journal;
        var guest = View(1);
        var old = Pick(0, "brace:1");
        var preview = _room.Send(Connection(0), old with { Preview = true });
        Assert.True(preview.Accepted);
        Assert.Contains(preview.Preview!, l => l.Contains("по 1 м."));
        Assert.Equal(2, preview.Preview!.Count(l => l.Contains("барьер +")));
        Assert.Same(guest, View(1));
        Assert.Null(Battle.Brace);
        Reject(1, "brace:0");
        Reject(1, "signal:3");
        Take(1, "signal:ready");
        Assert.False(_room.Send(Connection(0), old).Accepted);
        Take(1, "signal:0");
        Assert.Equal(new RoomSignal(1, 0, false), Assert.Single(Battle.Signals));
        Take(1, "signal:ready");
        Take(0, "signal:0");
        Assert.Equal([new RoomSignal(0, 0, false), new RoomSignal(1, 0, true)], Battle.Signals);
        Assert.Equal(Battle.Signals, View(1).Battle!.Signals);
        Assert.Contains(View(0).Lines, l => l.Contains("Лис · цель — враг 1 · готов"));
        Take(1, "signal:wait");
        Take(1, "signal:clear");
        Assert.Equal(0, Assert.Single(Battle.Signals).Seat);
        Assert.Same(start, Journal);
        Take(0, "guard");
        Assert.Empty(Battle.Signals);
        Assert.Equal(2, Journal.Revision);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void OnlyTheChosenPartnerCanPayAndTheirConsentCommitsExactlyOnce(int size)
    {
        Open(size);
        var before = Battle;
        int partner = size - 1;
        string action = $"brace:{partner}";
        Take(partner, "signal:ready");
        Take(0, action);
        var pair = Assert.IsType<RoomBrace>(Battle.Brace);
        Assert.Equal((0, partner, 1), (pair.Seat, pair.Partner, pair.Cost));
        for (int i = 0; i < size; i++)
        {
            var frame = View(i).Battle!;
            Assert.True(frame.ValidFor(i));
            Assert.Equal(pair, frame.Brace);
            Assert.Equal(State(before), State(frame));
            Assert.Contains(View(i).Lines, l => l.Contains("по 1 м. с каждого"));
        }
        var stale = Pick(partner, "yes-");
        Reject(0, stale.Action);
        Reject(0, "guard");
        Reject(partner, "signal:wait");
        if (size > 2)
        {
            Reject(1, stale.Action);
            Reject(1, Pick(0, "no-").Action);
        }
        Take(partner, "no-");
        Assert.Equal(State(before), State(Battle));
        Assert.Contains(View(0).Lines, l => l.Contains("Мана и ход сохранены"));
        Assert.Equal(partner, Battle.DeclinedBy);
        Assert.Contains("отменяет", PartyBoard.CoordinationNotice(Battle)!);
        Assert.Null(Battle.Brace);
        Assert.Single(Journal.Commits);
        Take(0, action);
        Reject(partner, stale.Action);
        var request = Pick(partner, "yes-");
        Assert.False(_room.Send(Connection(partner), request with { Generation = 2 }).Accepted);
        Assert.False(_room.Send(Connection(partner), request with { Revision = 0 }).Accepted);
        var consent = Take(partner, "yes-");
        Assert.Equal(2, _room.Send(Connection(partner), consent).AppliedAt);
        Assert.Equal(2, Journal.Revision);
        var last = Journal.Commits[^1];
        Assert.Equal(consent.Id, last.RequestId);
        Assert.Collection(last.Decisions,
            d => Assert.Equal(new PartyDecision.Brace(0, partner), d),
            d => Assert.Equal(partner, Assert.IsType<PartyDecision.Confirm>(d).Seat));
        var after = Battle;
        Assert.Empty(after.Signals);
        Assert.Null(after.Brace);
        Assert.Single(after.Events, e => e.Kind == EventKind.Braced && e.Subject == partner);
        Assert.Contains("потрачено по 1 м.", PartyBoard.CoordinationNotice(after)!);
        for (int i = 0; i < size; i++)
            Assert.Equal(before.Heroes[i].Mana - (i == 0 || i == partner ? 1 : 0), after.Heroes[i].Mana);
        Open(size);
        Assert.Equal(State(after), State(Battle));
        Assert.Equal(2, _room.Send(Connection(partner), consent).AppliedAt);
        Assert.Equal(2, Journal.Revision);
        Assert.Equal(consent.Id, View(partner).LastRequest);
        Assert.NotEqual(consent.Id, View(0).LastRequest);
        Assert.Contains(View(0).Lines, l => l.Contains($"Щит к щиту · Ива и {Names[partner]} · потрачено по 1 м."));
        Assert.Contains(View(partner).Lines, l => l.Contains($"Ход · герой {after.ActiveSeat + 1}"));
    }

    [Fact]
    public void DecliningTheNextOfferTakesPrecedenceOverThePreviousReceipt()
    {
        Open();
        Take(0, "brace:1");
        Take(1, "yes-");
        var after = Battle;
        Assert.Equal(1, after.ActiveSeat);
        Take(1, "brace:0");
        Assert.Null(PartyBoard.CoordinationNotice(Battle));
        Take(0, "no-");
        Assert.Equal("Ива отменяет «Щит к щиту». Мана и ход сохранены.", PartyBoard.CoordinationNotice(Battle));
        Assert.Equal(State(after), State(Battle));
        Assert.Equal(2, Journal.Revision);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DisconnectOrTransferCancelsEvenIfTheSamePairReforms(bool disconnect)
    {
        Open();
        var before = Battle;
        Take(1, "signal:0");
        Take(0, "brace:1");
        var vote = Pick(1, "yes-");
        if (disconnect)
        {
            _room.Leave(Connection(1));
            Admit(1);
            Take(0, "resume-");
            Take(1, "resume-");
        }
        else
        {
            Take(0, "handoff:1");
            Take(1, "cancel-");
        }
        Assert.Null(Battle.Brace);
        Assert.Empty(Battle.Signals);
        Take(0, "brace:1");
        Reject(1, vote.Action);
        Take(0, "no-");
        Assert.Equal(State(before), State(Battle));
        Assert.Single(Journal.Commits);
    }

    [Fact]
    public void FailedSaveRevertsBothChargesAndLeavesNoReceipt()
    {
        Open();
        var before = Battle;
        Take(0, "brace:1");
        var consent = Pick(1, "yes-");
        _rejectWrite = true;
        var reply = _room.Send(Connection(1), consent);
        Assert.False(reply.Accepted);
        Assert.Null(reply.AppliedAt);
        Assert.Null(Battle.Brace);
        Assert.Equal(State(before), State(Battle));
        Assert.Single(Journal.Commits);
        Reject(1, $"request:{consent.Id:N}");
    }

    [Fact]
    public void InvalidPublicSignalsAndDefendersAreRejectedBeforeDrawing()
    {
        Open();
        Take(0, "signal:0");
        Take(0, "brace:1");
        var frame = Battle;
        var claim = frame.Brace!;
        var signal = Assert.Single(frame.Signals);
        Assert.True(frame.ValidFor(0));
        Assert.False((frame with { Signals = [signal, signal] }).ValidFor(0));
        Assert.False((frame with { Signals = [signal with { Enemy = 3 }] }).ValidFor(0));
        Assert.False((frame with { Signals = [signal with { Seat = -1 }] }).ValidFor(0));
        Assert.False((frame with { Signals = [new(0, null, false)] }).ValidFor(0));
        Assert.False((frame with { Brace = claim with { Partner = 0 } }).ValidFor(0));
        Assert.False((frame with { Brace = claim with { ActorBarrier = int.MaxValue } }).ValidFor(0));
        Assert.False((frame with { Brace = claim with { Cost = 0 } }).ValidFor(0));
        Assert.False((frame with { DeclinedBy = 0 }).ValidFor(0));
        Assert.False((frame with { ActiveSeat = 1 }).ValidFor(0));
        Assert.False((frame with { Heroes = [frame.Heroes[0], frame.Heroes[1] with { Online = false }] }).ValidFor(0));
    }
}
