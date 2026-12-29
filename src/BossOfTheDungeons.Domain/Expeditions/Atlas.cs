namespace BossOfTheDungeons.Domain.Expeditions;

public enum District { Foundry, Gardens, Observatory, Heart }
public enum ReturnKind { Extracted, Lost, Conquered, Crowned, TrialWon }

public sealed record Crossing(District District, int Rank, int Stage, bool Peril, int Alarm, Rewards Prize)
{
    public const int WaveInterval = 3;
    public const int WavePercent = 40;
    public static int WaveDamage(int maximumLife) => maximumLife * WavePercent / 100;
    public int? NextWave(int round) => Peril ? ((round - 1) / WaveInterval + 1) * WaveInterval : null;

    public AtlasRoute Route { get; init; }
    public bool Trial { get; init; }
    public ImmutableArray<District> TrialOrder { get; init; } = [];
    public bool Final => District == District.Heart || !Trial && Stage == Route.Battles;
    public bool Ruler => Trial || Final;
    public string Name => Atlas.Describe(District).Name;
    public string Position => Trial ? $"{Stage}/4" : District == District.Heart ? "Сердце" : $"{Stage}/{Route.Battles}";
}

public sealed record ReturnTrip(ReturnKind Kind, Crossing Visit, Rewards Cargo, int Rounds,
    Keepsake Unlocked = Keepsake.None);

public enum Stake { Patrol, Breach, Mixed }
public sealed record CircleResult(int Rank, int Ticks, Stake Stake, AtlasRoute Map,
    ImmutableArray<Ascendancy> PathsBySeat, ImmutableArray<AtlasTalent> Talents, bool Returned = false);

// The bank, the current stake and the encounter counter have separate lifetimes.
// Only returning to the refuge can move items into the hero's inventory.
public sealed class Atlas
{
    public const int RefundPrice = 80;
    public const int Stages = 3;
    public const int LastRank = 3;
    public const int Pace = 4;
    public const int MaxAlarm = 4;
    public const int AlarmPower = 5;
    public const int Recovery = 15;
    public const int SealStep = 5;
    public const int TrialPowerBonus = 15;
    public const int TrialLifeBonus = 5;
    // The first seal adds one step, the second two more, and the third three more.
    private static int SealBonus(int seals) => SealStep * seals * (seals + 1) / 2;
    public static int EnemyLifeBonus(int rank, int seals = 0) => rank == LastRank ? 70 + SealBonus(seals) : 32 * (rank - 1);
    public static int EnemyPowerBonus(int rank, int seals = 0, bool tactical = true) =>
        (tactical ? 17 : 22) * (rank - 1) + (rank == LastRank ? SealBonus(seals) : 0);
    private readonly HashSet<AtlasTalent> _talents = [];
    private readonly HashSet<District> _seals = [];
    private readonly HashSet<Keepsake> _unlocked = [];
    private readonly List<CircleResult> _circles = [];
    private int _circleStart;
    public IReadOnlyList<CircleResult> Circles { get; }
    private readonly List<Crossing> _visits = [];
    private readonly HashSet<int> _losses = [];

    public IReadOnlySet<District> Seals { get; }
    public IReadOnlySet<Keepsake> Unlocked { get; }
    public IReadOnlyList<Crossing> Visits { get; }
    public IReadOnlySet<int> Losses { get; }
    public int Encounters => _visits.Count;
    public int Crowns { get; private set; }
    public int Rank => Math.Min(Crowns + 1, LastRank);
    public bool Complete => Crowns >= LastRank;
    public bool HeartOpen => Seals.Count == 3;
    public int Alarm { get; private set; }
    public int CircleTurns { get; private set; }
    public int? BestThird { get; private set; }
    public int? BestDirectThird { get; private set; }
    public bool UsedShortcut { get; private set; }
    public AtlasRoute CurrentRoute => Active == null ? default : _visits[^1].Route;
    public bool InTrial => Active != null && _visits[^1].Trial;
    public ImmutableArray<District> TrialWins { get; private set; } = [];
    public bool TrialComplete { get; private set; }
    public IReadOnlySet<AtlasTalent> Talents { get; }
    public int Points => 1 + _unlocked.Count(k => k != Keepsake.Coin) - _talents.Count;
    public int TripTurns { get; private set; }
    public Rewards Cargo { get; private set; } = Rewards.Empty;
    public District? Active { get; private set; }
    public ReturnTrip? LastReturn { get; private set; }

    internal Atlas()
    {
        Talents = new ReadOnlySet<AtlasTalent>(_talents);
        Seals = new ReadOnlySet<District>(_seals);
        Unlocked = new ReadOnlySet<Keepsake>(_unlocked);
        Visits = _visits.AsReadOnly();
        Circles = _circles.AsReadOnly();
        Losses = new ReadOnlySet<int>(_losses);
    }

    public bool Has(AtlasTalent talent) => _talents.Contains(talent);

    public bool CanLearn(AtlasTalent talent) => Active == null && Points > 0 && !Has(talent) && talent switch
    {
        AtlasTalent.Supplies or AtlasTalent.Guides or AtlasTalent.Cartography => true,
        AtlasTalent.Essences => Has(AtlasTalent.Supplies),
        AtlasTalent.Recovery => Has(AtlasTalent.Guides),
        AtlasTalent.DoubleHazard => Has(AtlasTalent.Cartography),
        _ => false
    };

    internal bool Learn(AtlasTalent talent) => CanLearn(talent) && _talents.Add(talent);

    internal bool Refund(Character hero)
    {
        if (Active != null || _talents.Count == 0 || hero.Gold < RefundPrice) return false;
        hero.Gold -= RefundPrice;
        _talents.Clear();
        return true;
    }

    public bool CanChallenge(District district) => Complete && (Active == null || InTrial) &&
        Enum.IsDefined(district) && !TrialWins.Contains(district) &&
        (district == District.Heart) == (TrialWins.Length == 3);

    public static Node Describe(District district) => district switch
    {
        District.Foundry => new("Литейная", "Оружие и щиты. Снимайте поджог до Отливки."),
        District.Gardens => new("Солёные сады", "Кольца, пояса и амулеты. Яд питает хозяина садов."),
        District.Observatory => new("Обсерватория", "Доспехи. Храните ману для срыва Затмения."),
        District.Heart => new("Сердце города", "Именник. Чем больше на вас состояний, тем опаснее Забвение."),
        _ => throw new ArgumentOutOfRangeException(nameof(district))
    };

    public static EnemyKind Ruler(District district) => district switch
    {
        District.Foundry => EnemyKind.Smelter,
        District.Gardens => EnemyKind.Gardener,
        District.Observatory => EnemyKind.Astronomer,
        District.Heart => EnemyKind.Namesake,
        _ => throw new ArgumentOutOfRangeException(nameof(district))
    };

    internal Dungeon? Scout(RunRandom random, Decision.Venture venture, IReadOnlySet<SkillId> known,
        bool tactical = false, Rewards? cargo = null, RunRandom? loot = null)
    {
        if (InTrial || !Enum.IsDefined(venture.District) ||
            venture.District == District.Heart && (!HeartOpen || venture.Route != null) ||
            Active != null && (Active != venture.District || venture.Route != null)) return null;

        cargo ??= Cargo;
        var route = venture.Route ?? CurrentRoute;
        if (route.Siege && route.RaisedAlarm && !Has(AtlasTalent.DoubleHazard)) return null;
        int stage = Active == null ? 1 : _visits[^1].Stage + 1;
        int alarm = Active == null ? route.StartingAlarm : Alarm;
        var room = AtlasRooms.Generate(random, Encounters + 1, venture with { Route = route }, Rank, stage, alarm,
            KnownWithCargo(known, cargo), Seals.Count, tactical, loot: loot);
        if (venture.District == District.Heart) return room;
        var visit = room.Visit!;
        var prize = visit.Prize;
        if (visit.Ruler)
            prize = prize with
            {
                Gold = prize.Gold + route.RulerGold(Has(AtlasTalent.Cartography)),
                Shards = prize.Shards + route.RulerShards
            };
        else
            prize = prize with
            {
                Shards = prize.Shards + (Has(AtlasTalent.Supplies) ? 1 : 0),
                HealPercent = route.Direct ? 0 : Recovery
            };
        if (Has(AtlasTalent.Essences) && cargo.Essences.IsEmpty && !prize.Essences.IsEmpty)
            prize = prize with { Essences = prize.Essences.Insert(0, prize.Essences[0]) };
        return room with { Visit = visit with { Prize = prize } };
    }

    private static IReadOnlySet<SkillId> KnownWithCargo(IReadOnlySet<SkillId> known, Rewards cargo) =>
        cargo.Trophies.IsEmpty ? known : known.Concat(cargo.Trophies).ToHashSet();

    internal Dungeon? Scout(RunRandom random, Decision.Trial order, IReadOnlySet<SkillId> known, bool tactical,
        Rewards? cargo = null, RunRandom? loot = null)
    {
        if (!CanChallenge(order.District)) return null;
        // Only this trial's victories increase the difficulty. Ordinary seals stay in the refuge.
        return AtlasRooms.Generate(random, Encounters + 1, new(order.District, true), LastRank,
            TrialWins.Length + 1, Alarm, KnownWithCargo(known, cargo ?? Cargo), TrialWins.Length, tactical, TrialWins, loot);
    }

    // During a fight only departure has touched the map. Rewards, losses and the
    // circle clock are applied afterwards, so no reroll or replay is needed.
    internal readonly record struct Entrance(District? Active, int Alarm, bool UsedShortcut, ReturnTrip? LastReturn);
    internal Entrance BeforeDeparture() => new(Active, Alarm, UsedShortcut, LastReturn);
    internal void UndoDeparture(Entrance previous)
    {
        _visits.RemoveAt(_visits.Count - 1);
        Active = previous.Active;
        Alarm = previous.Alarm;
        UsedShortcut = previous.UsedShortcut;
        LastReturn = previous.LastReturn;
    }

    internal void Depart(Crossing visit)
    {
        LastReturn = null;
        _visits.Add(visit);
        Active = visit.District;
        Alarm = visit.Alarm;
        UsedShortcut |= visit.Route.Direct;
    }

    public int AlarmAfter(int rounds)
    {
        int alarm = Math.Min(MaxAlarm, Alarm + Math.Max(0, rounds - Pace));
        if (InTrial || Active == null || _visits[^1].Stage != 1) return alarm;
        if (CurrentRoute.Direct) return Math.Min(MaxAlarm, alarm + AtlasRoute.AlarmCost);
        return Has(AtlasTalent.Guides) ? Math.Max(0, alarm - 1) : alarm;
    }

    internal Rewards? Finish(Battle battle, Character hero, bool returned = false)
    {
        var prize = battle.Won ? _visits[^1].Prize : null;
        if (prize != null) Cargo = Cargo.Pack(prize);
        Advance(battle.Round, battle.Room.Depth, battle.Won, [hero], returned);
        if (LastReturn is { } trip)
        {
            if (trip.Kind != ReturnKind.Lost) trip.Cargo.Grant(hero);
            else if (!hero.Rules.OneLife) hero.EndFight(hero.Stats().Life, Character.MaxFlasks, 3);
        }
        else prize!.Recover(hero);
        return prize;
    }

    // Shared progress advances once per encounter. A party banks its personal
    // cargo separately and never uses the solo recovery on defeat.
    internal void Advance(int rounds, int depth, bool won, IReadOnlyList<Character> heroes, bool returned = false)
    {
        var visit = _visits[^1];
        TripTurns += rounds;
        if (!visit.Trial) CircleTurns += rounds;
        if (!won)
        {
            _losses.Add(depth);
            Return(ReturnKind.Lost);
            return;
        }
        if (!visit.Final)
        {
            if (visit.Trial) TrialWins = TrialWins.Add(visit.District);
            Alarm = AlarmAfter(rounds);
            return;
        }

        if (visit.Trial)
        {
            TrialComplete = true;
            Return(ReturnKind.TrialWon);
            return;
        }

        bool heart = visit.District == District.Heart;
        if (heart)
        {
            // Include failed and evacuated trips, never the independent four-ruler trial.
            var visits = _visits.Skip(_circleStart).Where(v => !v.Trial).ToArray();
            var stake = visits.All(v => v.Peril) ? Stake.Breach : visits.Any(v => v.Peril) ? Stake.Mixed : Stake.Patrol;
            var map = new AtlasRoute(UsedShortcut, visits.Any(v => v.Route.Siege), visits.Any(v => v.Route.RaisedAlarm));
            // A later specialization or change of host must not rewrite a finished circle.
            _circles.Add(new(Rank, CircleTurns, stake, map, [.. heroes.Select(hero => hero.Path)],
                [.. Talents.Order()], returned));
            _circleStart = Encounters;
            _seals.Clear();
            if (Rank == LastRank)
            {
                if (UsedShortcut) BestDirectThird = Math.Min(BestDirectThird ?? int.MaxValue, CircleTurns);
                else BestThird = Math.Min(BestThird ?? int.MaxValue, CircleTurns);
            }
            UsedShortcut = false;
            Crowns++;
            CircleTurns = 0;
        }
        else _seals.Add(visit.District);
        var keepsake = Keepsakes.From(visit.District);
        Return(heart ? ReturnKind.Crowned : ReturnKind.Conquered,
            _unlocked.Add(keepsake) ? keepsake : Keepsake.None);
    }

    internal void Extract(Character? hero = null)
    {
        Return(ReturnKind.Extracted);
        if (hero != null) LastReturn!.Cargo.Grant(hero);
    }

    private void Return(ReturnKind kind, Keepsake unlocked = Keepsake.None)
    {
        LastReturn = new ReturnTrip(kind, _visits[^1], Cargo, TripTurns, unlocked);
        TrialWins = [];
        Active = null;
        Alarm = 0;
        TripTurns = 0;
        Cargo = Rewards.Empty;
    }
}
