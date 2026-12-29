namespace BossOfTheDungeons.Domain.Enemies;

public enum EnemyKind
{
    Guard, Hound, Viper, Chimera, Revenant, Oracle, Leech, Bear, Keeper, Widow, Kiln, Ringer,
    Cinderling, Briar, Wisp, Smelter, Gardener, Astronomer, Namesake, Bran, Iva, Roy
}
public enum Trait { None, Plated, Vampiric, Insulated, Savage }
public enum Catalyst { None, Bulwark, Purifier, Veil }
public enum Move
{
    Strike, Slam, Bleed, Fracture, Burn, Shock, Poison, Siphon, Block, Crush, Feed, Flare, Toll,
    Cast, Bloom, Eclipse, Oblivion, Sentence, Exile, GlassHail, Taunt, Aid, Restore, Cleanse, Slow
}

public sealed record EnemyType(string Name, int LifePercent, Defense Defense, ImmutableArray<Move> Pattern,
    ImmutableArray<Move> SecondPhase = default, string? Warning = null, Status? Legacy = null)
{
    public bool Boss => !SecondPhase.IsDefaultOrEmpty;
}

public sealed partial record Enemy
{
    public required EnemyKind Kind { get; init; }
    public required int MaxHealth { get; init; }
    public required int Strength { get; init; }
    public required Defense Defense { get; init; }
    public Trait Trait { get; init; }
    public Catalyst Catalyst { get; init; }
    public Effects Effects { get; init; } = new();
    public int Health { get; internal set; }
    public int Step { get; internal set; }
    public bool Enraged { get; internal set; }
    public DamageType? Resonance { get; internal set; }
    public Status? Inherited { get; internal set; }
    public const int MaxEnergy = 3;
    public int Energy { get; internal set; } = MaxEnergy;
    public int TurnsTaken { get; internal set; }
    internal int Oblivions { get; set; }
    public bool Blocking { get; internal set; }
    public bool Marked { get; internal set; }
    public bool TauntImmune => Kind == EnemyKind.Leech;
    public int Phase => ThirdPhase ? 3 : Enraged ? 2 : 1;
    public int BoostUntil { get; internal set; }
    public int? AllySource { get; internal set; }
    public int AidUntil { get; internal set; }
    internal int AidReady { get; set; }
    internal int TauntReady { get; set; }
    internal bool ThirdPhase { get; set; }
    internal bool Resonated { get; set; }

    private int _healingTick;
    private int _healed;

    internal int Heal(int amount, int tick)
    {
        if (_healingTick != tick)
        {
            _healingTick = tick;
            _healed = 0;
        }
        int gain = Math.Min(amount, Math.Min(MaxHealth - Health,
            MaxHealth * Domain.Battles.Battle.HealingPercentPerTurn / 100 - _healed));
        Health += gain;
        _healed += gain;
        return gain;
    }

    internal void BreakAid()
    {
        AllySource = null;
        AidUntil = 0;
    }

    public EnemyType Type => Bestiary.Get(Kind);
    public bool Boss => Type.Boss;
    public bool Alive => Health > 0;
    public string Name => Type.Name;
    public ImmutableArray<Move> Pattern => Enraged ? Type.SecondPhase : Type.Pattern;
    public Move Intent => Pattern[Step];
    public bool Stoked => Kind == EnemyKind.Kiln && Effects.Has(Status.Burn);
    public bool CanFeed(Effects wounds, Move move) => Trait == Trait.Vampiric ||
        (Kind == EnemyKind.Widow && move == Move.Feed || move == Move.Bloom) && wounds.Has(Status.Poison);
    public bool BreaksOnGuardFor(Move move) => Kind == EnemyKind.Keeper && move is Move.Crush or Move.Slam;

    internal Enemy Copy() => this with { Effects = Effects.Copy(), Slows = Slows.Copy() };

    internal bool Advance()
    {
        // Changing phases must never replace a move already announced to the player.
        if (Boss && !Enraged && Health * 2 <= MaxHealth)
        {
            Enraged = true;
            Step = 0;
            return true;
        }
        Step = (Step + 1) % Pattern.Length;
        return false;
    }

    internal int Hurt(int damage)
    {
        var amount = Math.Min(Health, damage);
        Health -= amount;
        return amount;
    }
}
