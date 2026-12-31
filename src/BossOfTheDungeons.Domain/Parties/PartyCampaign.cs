using BossOfTheDungeons.Domain.Trading;
using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Domain.Parties;

public sealed partial class PartyCampaign
{
    private readonly Campaign[] _camps;
    private readonly List<PartyDecision> _history = [];
    private readonly Rewards?[] _lastRewards;
    private PartyContract? _contract;
    private readonly IReadOnlyList<EchoContract?> _unsigned;
    private ImmutableArray<int> _entrants = [];
    private IEnumerable<int> Living => Enumerable.Range(0, Heroes.Count).Where(Alive);

    private readonly RunDiscoveries _discoveries = new();
    public IReadOnlySet<EnemyKind> Encountered => _discoveries.Encountered;
    public IReadOnlySet<EventKind> Witnessed => _discoveries.Witnessed;
    public IReadOnlySet<UniqueId> Collected => _discoveries.Collected;
    public int Seed { get; }
    public Guid AttemptId { get; }
    public IReadOnlyList<PartyMember> Roster { get; }
    public IReadOnlyList<Character> Heroes { get; }
    public IReadOnlyList<Shop> Shops { get; }
    public IReadOnlyList<Rewards?> LastRewards { get; }
    public IReadOnlyList<EchoContract?> Contracts => _contract?.Signatures ?? _unsigned;
    public IReadOnlyList<PartyDecision> History { get; }
    public int DecisionsLeft => Campaign.DecisionLimit - _history.Count;
    public PartyBattle? Battle { get; private set; }
    public PartyBattle? LastBattle { get; private set; }
    // Votes can advance the journal without resolving an action. Conversely a
    // final vote on a joint action or an entrance can itself include enemy moves.
    private int _battleDecision = -1;
    public bool ResolvedCombat => _battleDecision == History.Count;
    public PartyProposal? Pending { get; private set; }
    public int Leader { get; private set; }
    public CampaignState State => Battle != null ? CampaignState.Fighting : _workshopState ?? _camps[Leader].State;
    public int Cleared => CurrentHall == null ? _camps[0].Cleared : _workshopCleared;
    public int Depth => CurrentHall?.Encounter.Depth ?? _camps[0].Depth;
    public int DisplayDepth => CurrentHall?.Encounter.Depth ?? _camps[0].DisplayDepth;
    public int RestPrice => _camps[0].RestPrice;
    public bool EnteredEcho => _camps[0].EnteredEcho;
    // The party owns the names together, including after a change of leader.
    public GateNames Names { get; private set; }
    public StoryPage[] Story => CurrentHall == null ? Names.Read(Cleared, State) : [];
    public CampCache? Cache => CacheResult == null && State == CampaignState.Camp
        ? CampCache.At(Seed, DisplayDepth) : null;
    public CampCache? CacheResult { get; private set; }
    public CampTrade? Trade => TradeResult == null && State == CampaignState.Camp
        ? CampTrade.At(Seed, DisplayDepth) : null;
    public CampTrade? TradeResult { get; private set; }
    public bool SecretUnlocked => CacheResult?.Opened == true || TradeResult?.Accepted == true;
    public Route[] Routes => Dungeon.Routes(DisplayDepth, SecretUnlocked);
    public bool OffersContracts => State == CampaignState.Camp && _camps[Leader].OffersContracts &&
        _contract == null;

    private PartyCampaign(IReadOnlyList<PartyMember> roster, int seed, Guid attemptId)
    {
        Seed = seed;
        AttemptId = attemptId;
        var random = new RunRandom(seed);
        _camps = new Campaign[roster.Count];
        for (int seat = 0; seat < roster.Count; seat++)
        {
            var member = roster[seat];
            if (member == null || !Enum.IsDefined(member.Class))
                throw new ArgumentException("Неизвестный участник отряда.", nameof(roster));
            _camps[seat] = Campaign.Start(member.Name, member.Class, random.ForSeat(seat).Seed, default, attemptId);
            _camps[seat].Hero.InParty = true;
        }

        Heroes = Array.AsReadOnly(_camps.Select(c => c.Hero).ToArray());
        Roster = Array.AsReadOnly(Heroes.Select(h => new PartyMember(h.Name, h.Class)).ToArray());
        Shops = Array.AsReadOnly(_camps.Select(c => c.Shop).ToArray());
        _lastRewards = new Rewards?[Heroes.Count];
        LastRewards = Array.AsReadOnly(_lastRewards);
        _unsigned = Array.AsReadOnly(new EchoContract?[Heroes.Count]);
        History = _history.AsReadOnly();
        _cargo = Enumerable.Repeat(Rewards.Empty, Heroes.Count).ToArray();
        _lastReturns = new ReturnTrip?[Heroes.Count];
        _prizes = new Rewards?[Heroes.Count];
        Cargo = Array.AsReadOnly(_cargo);
        LastReturns = Array.AsReadOnly(_lastReturns);
    }

    public static PartyCampaign Start(IReadOnlyList<PartyMember> roster, int seed, Guid? attemptId = null,
        WorkshopStage? entry = null)
    {
        ArgumentNullException.ThrowIfNull(roster);
        if (roster.Count is < 2 or > 4)
            throw new ArgumentOutOfRangeException(nameof(roster), "В отряде от двух до четырёх героев.");
        var party = new PartyCampaign(roster, seed, attemptId ?? Guid.NewGuid());
        if (entry != null) party.EnterWorkshop(entry);
        return party;
    }

    public bool Alive(int seat) => seat >= 0 && seat < Heroes.Count &&
        (Battle == null ? Heroes[seat].Alive : Battle.Members[seat].Life > 0);

    public bool Play(int sender, PartyDecision decision) => decision != null && decision.Seat == sender && Play(decision);

    internal bool Play(PartyDecision decision)
    {
        if (decision == null || DecisionsLeft == 0) return false;
        bool accepted = decision switch
        {
            PartyDecision.Confirm confirm => Confirm(confirm),
            PartyDecision.Decline decline => Decline(decline),
            _ when !Alive(decision.Seat) || Pending?.Decision is PartyDecision.Revive or PartyDecision.Brace => false,
            PartyDecision.Revive or PartyDecision.Brace => Propose(decision),
            PartyDecision.Act act => Act(act),
            _ when Battle != null => false,
            _ when CurrentHall != null => decision is PartyDecision.Passage && Propose(decision),
            PartyDecision.Personal personal => Personal(personal),
            PartyDecision.Propose or PartyDecision.PassLead or PartyDecision.OfferGift => Propose(decision),
            _ => false
        };
        if (accepted) _history.Add(decision);
        return accepted;
    }

    private bool Personal(PartyDecision.Personal personal)
    {
        bool accepted = State switch
        {
            CampaignState.Camp => _camps[personal.Seat].Personal(personal.Action),
            CampaignState.Crossroads when DecisionsLeft > ExitBudget => personal.Action switch
            {
                Decision.SwitchSkills => Heroes[personal.Seat].SwitchSkills(),
                Decision.Attune { Aura: Aura.None } when Heroes[personal.Seat].ActiveSet.Aura == Aura.Challenge &&
                    !PartyBattle.CanBegin(Heroes) => Heroes[personal.Seat].Attune(Aura.None),
                _ => false
            },
            _ => false
        };
        if (!accepted) return false;
        RemoveUsedItems(personal.Seat);
        Pending = null;
        return true;
    }

    private Dungeon Floor(Route route) => Dungeon.Generate(new RunRandom(Seed), Depth, route);

    public Dungeon Scout(Route route)
    {
        if (route == Route.Secret && !SecretUnlocked)
            throw new ArgumentException("Сначала найдите схему прохода.", nameof(route));
        return PartyBattle.Scale(Floor(route), Heroes.Count);
    }

    private void ResolveCache(bool open)
    {
        var cache = Cache!;
        // Confirm has rechecked all balances and the set of living voters.
        if (open)
            foreach (int seat in Living) cache.Grant(Heroes[seat]);
        CacheResult = cache with { Opened = open };
    }

    private void ResolveTrade(bool accept)
    {
        var trade = Trade!;
        if (accept)
            foreach (int seat in Living) trade.Grant(Heroes[seat]);
        TradeResult = trade with { Accepted = accept };
    }

    public EchoContract? Offer(int seat, Decision.Sign order) =>
        OffersContracts && Alive(seat) ? _camps[seat].Offer(order) : null;

    private void Sign(Decision.Sign sign)
    {
        _contract = PartyContract.Sign([.. Enumerable.Range(0, Heroes.Count).Select(seat => Offer(seat, sign))]);
        foreach (int seat in Living) Heroes[seat].Shards -= EchoContract.Price;
    }

    private void Begin(Dungeon room, Prayer prayer, int? payer)
    {
        if (CurrentHall == null) Array.Clear(_lastRewards);
        LastBattle = null;
        _entrants = [.. Living];
        _contract = _contract?.Enter(room.Route);
        Battle = PartyBattle.Begin(Heroes, room, Seed, prayer: prayer, prayerPayer: payer);
        Resolve(Battle, drank: false);
    }

    private bool Act(PartyDecision.Act act)
    {
        if (Battle is not { } battle || !battle.Play(new PartyCommand(act.Seat, act.Action))) return false;
        Resolve(battle, act.Action.Kind == ActionKind.Flask);
        return true;
    }

    private void Resolve(PartyBattle battle, bool drank)
    {
        _battleDecision = History.Count + 1;
        if (!Alive(Leader)) Leader = Living.FirstOrDefault(Leader);
        _contract = _contract?.Observe(battle, drank);
        if (battle.Over) Finish(battle);
        _discoveries.Observe(battle.Room, battle.Events.Select(e => e.Event), battle.Prayer, battle.Over, battle.Won);
    }

    private void Finish(PartyBattle battle)
    {
        if (!ReturnOnDefeat(battle))
        {
            ElapsedTicks += battle.Round;
            foreach (int seat in _entrants)
            {
                var member = battle.Members[seat];
                Heroes[seat].EndFight(member.Life, member.Flasks, member.KillsToCharge);
            }
            if (CurrentHall != null) FinishWorkshop(battle);
            else if (Atlas != null) FinishAtlas(battle);
            else if (battle.Won) AwardFloor(battle.Room);
            if (_contract is { Active: false }) _contract = null;
        }
        FinishPrayer(battle);
        LastBattle = battle;
        Battle = null;
    }

    private void AwardFloor(Dungeon room)
    {
        for (int seat = 0; seat < Heroes.Count; seat++)
        {
            if (_entrants.Contains(seat))
            {
                var personal = new RunRandom(Seed).ForSeat(seat);
                var rewards = RegisterDrops(seat, Rescues.Include(personal, room, _camps[seat].RollFloor(room)));
                if (_contract?.Prize(seat) is { } prize)
                    rewards = rewards with { Drops = rewards.Drops.Add(prize) };
                rewards.Grant(Heroes[seat]);
                _discoveries.Collect(rewards);
                _lastRewards[seat] = rewards;
            }
            else Heroes[seat].GainExperience(Rewards.Guaranteed(room).Experience);
            _camps[seat].AdvanceFloor(room);
        }
    }
}
