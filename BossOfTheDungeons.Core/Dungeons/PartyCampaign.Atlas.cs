namespace BossOfTheDungeons.Dungeons;

public sealed partial class PartyCampaign
{
    private readonly Rewards?[] _prizes;
    private readonly Rewards[] _cargo;
    private readonly ReturnTrip?[] _lastReturns;

    // One map, alarm and encounter history. Only the cargo and receipts are personal.
    public Atlas? Atlas => _camps[0].Atlas;
    public IReadOnlyList<Rewards> Cargo { get; }
    public IReadOnlyList<ReturnTrip?> LastReturns { get; }

    public Dungeon? Scout(int seat, Decision order) =>
        AtlasRoom(seat, order) is { } room ? PartyBattle.Scale(room, Heroes.Count) : null;

    private Dungeon? AtlasRoom(int seat, Decision order)
    {
        if (Atlas == null || State is not (CampaignState.Camp or CampaignState.Crossroads) || !Alive(seat))
            return null;
        var random = new RunRandom(Seed);
        var loot = random.ForSeat(seat);
        var known = Heroes[seat].Trophies;
        var room = order switch
        {
            Decision.Venture venture => Atlas.Scout(random, venture, known, true, Cargo[seat], loot),
            Decision.Trial trial => Atlas.Scout(random, trial, known, true, Cargo[seat], loot),
            _ => null
        };
        if (room?.Visit is not { } visit) return null;
        return room with { Visit = visit with { Prize = Rescues.Include(loot, room, visit.Prize) } };
    }

    private Dungeon Depart(Decision order)
    {
        var room = AtlasRoom(Leader, order)!;
        var visit = room.Visit!;
        Array.Clear(_lastReturns);
        Array.Clear(_prizes);
        foreach (int seat in Living)
        {
            _prizes[seat] = seat == Leader ? visit.Prize : AtlasRoom(seat, order)!.Visit!.Prize;
            if (visit.Route.Direct && visit.Ruler && Atlas!.Has(AtlasTalent.Recovery))
            {
                int max = Heroes[seat].Stats().Life;
                Heroes[seat].ChangeHealth(max * AtlasRoute.DirectRecovery / 100, max);
            }
        }
        Atlas!.Depart(visit);
        return room;
    }

    private void FinishAtlas(PartyBattle battle)
    {
        Atlas!.Advance(battle.Round, battle.Room.Depth, battle.Won, Heroes[0].Path, Returns > 0);
        if (battle.Won)
        {
            foreach (int seat in _entrants)
            {
                var prize = _prizes[seat]!;
                _lastRewards[seat] = prize;
                _cargo[seat] = _cargo[seat].Pack(prize);
                if (Atlas.Active != null) prize.Recover(Heroes[seat]);
            }
        }
        if (Atlas.LastReturn is { } trip) ReturnToRefuge(trip);
        foreach (var camp in _camps) camp.AdvanceAtlas(battle.Won);
    }

    private void Extract()
    {
        Atlas!.Extract();
        ReturnToRefuge(Atlas.LastReturn!);
        foreach (var camp in _camps) camp.RefreshRefuge();
    }

    private void ReturnToRefuge(ReturnTrip trip)
    {
        for (int seat = 0; seat < Heroes.Count; seat++)
        {
            var cargo = _cargo[seat];
            if (trip.Kind != ReturnKind.Lost)
            {
                cargo = RegisterDrops(seat, cargo);
                cargo.Grant(Heroes[seat]);
                _discoveries.Collect(cargo);
            }
            _lastReturns[seat] = trip with
            {
                Cargo = cargo,
                Visit = trip.Visit with { Prize = _prizes[seat] ?? Rewards.Empty }
            };
            _cargo[seat] = Rewards.Empty;
        }
    }
}
