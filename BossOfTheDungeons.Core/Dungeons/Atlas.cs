namespace BossOfTheDungeons.Dungeons;

public enum District { Foundry, Gardens, Observatory, Heart }
public enum ReturnKind { Extracted, Lost, Conquered, Crowned }

public sealed record Crossing(District District, int Rank, int Stage, bool Peril, int Alarm, Rewards Prize)
{
    public const int WaveInterval = 3;
    public const int WavePercent = 40;
    public static int WaveDamage(int maximumLife) => maximumLife * WavePercent / 100;
    public int? NextWave(int round) => Peril ? ((round - 1) / WaveInterval + 1) * WaveInterval : null;

    public bool Final => District == District.Heart || Stage == Atlas.Stages;
    public string Name => Atlas.Describe(District).Name;
    public string Position => District == District.Heart ? "Сердце" : $"{Stage}/{Atlas.Stages}";
}

public sealed record ReturnTrip(ReturnKind Kind, Crossing Visit, Rewards Cargo, int Rounds,
    Keepsake Unlocked = Keepsake.None);

// The bank, the current stake and the encounter counter have separate lifetimes.
// Only returning to the refuge can move items into the hero's inventory.
public sealed class Atlas
{
    public const int Stages = 3;
    public const int LastRank = 3;
    public const int Pace = 4;
    public const int MaxAlarm = 4;
    public const int AlarmPower = 5;
    public const int Recovery = 15;
    public const int SealStep = 5;
    // The first seal adds one step, the second two more, and the third three more.
    private static int SealBonus(int seals) => SealStep * seals * (seals + 1) / 2;
    public static int EnemyLifeBonus(int rank, int seals = 0) => rank == LastRank ? 70 + SealBonus(seals) : 32 * (rank - 1);
    public static int EnemyPowerBonus(int rank, int seals = 0, bool tactical = true) =>
        (tactical ? 17 : 22) * (rank - 1) + (rank == LastRank ? SealBonus(seals) : 0);
    private static readonly Rewards Empty = new(0, 0, 0, 0, []);
    private readonly HashSet<District> _seals = [];
    private readonly HashSet<Keepsake> _unlocked = [];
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
    public int TripTurns { get; private set; }
    public Rewards Cargo { get; private set; } = Empty;
    public District? Active { get; private set; }
    public ReturnTrip? LastReturn { get; private set; }

    internal Atlas()
    {
        Seals = new ReadOnlySet<District>(_seals);
        Unlocked = new ReadOnlySet<Keepsake>(_unlocked);
        Visits = _visits.AsReadOnly();
        Losses = new ReadOnlySet<int>(_losses);
    }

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
        bool tactical = false)
    {
        if (!Enum.IsDefined(venture.District) || venture.District == District.Heart && !HeartOpen ||
            Active != null && Active != venture.District) return null;
        int stage = Active == null ? 1 : _visits[^1].Stage + 1;
        var reserved = Cargo.Trophies.IsEmpty ? known : known.Concat(Cargo.Trophies).ToHashSet();
        return AtlasRooms.Generate(random, Encounters + 1, venture, Rank, stage, Alarm, reserved, Seals.Count, tactical);
    }

    internal void Depart(Crossing visit)
    {
        LastReturn = null;
        _visits.Add(visit);
        Active = visit.District;
    }

    public int AlarmAfter(int rounds) => Math.Min(MaxAlarm, Alarm + Math.Max(0, rounds - Pace));

    internal Rewards? Finish(Battle battle, Character hero)
    {
        var visit = _visits[^1];
        TripTurns += battle.Round;
        CircleTurns += battle.Round;
        if (!battle.Won)
        {
            _losses.Add(battle.Room.Depth);
            Return(hero, ReturnKind.Lost);
            return null;
        }

        var prize = visit.Prize;
        Cargo = new Rewards(Cargo.Gold + prize.Gold, 0, Cargo.Shards + prize.Shards, 100,
            [.. Cargo.Drops, .. prize.Drops])
        {
            Trophies = [.. Cargo.Trophies, .. prize.Trophies],
            Essences = [.. Cargo.Essences, .. prize.Essences]
        };
        if (!visit.Final)
        {
            Alarm = AlarmAfter(battle.Round);
            int max = hero.Stats().Life;
            hero.ChangeHealth(max * Recovery / 100, max);
            return prize;
        }

        bool heart = visit.District == District.Heart;
        if (heart)
        {
            _seals.Clear();
            if (Rank == LastRank) BestThird = Math.Min(BestThird ?? int.MaxValue, CircleTurns);
            Crowns++;
            CircleTurns = 0;
        }
        else _seals.Add(visit.District);
        var keepsake = Keepsakes.From(visit.District);
        Return(hero, heart ? ReturnKind.Crowned : ReturnKind.Conquered,
            _unlocked.Add(keepsake) ? keepsake : Keepsake.None);
        return prize;
    }

    internal void Extract(Character hero) => Return(hero, ReturnKind.Extracted);

    private void Return(Character hero, ReturnKind kind, Keepsake unlocked = Keepsake.None)
    {
        LastReturn = new ReturnTrip(kind, _visits[^1], Cargo, TripTurns, unlocked);
        if (kind != ReturnKind.Lost) Cargo.Grant(hero);
        else hero.EndFight(hero.Stats().Life, Character.MaxFlasks, 3);
        Active = null;
        Alarm = 0;
        TripTurns = 0;
        Cargo = Empty;
    }
}
