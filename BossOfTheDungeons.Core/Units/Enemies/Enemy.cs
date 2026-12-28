namespace BossOfTheDungeons.Units;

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
    Cast, Bloom, Eclipse, Oblivion, Sentence, Exile, GlassHail
}

public sealed record EnemyType(string Name, int LifePercent, Defense Defense, ImmutableArray<Move> Pattern,
    ImmutableArray<Move> SecondPhase = default, string? Warning = null, Status? Legacy = null)
{
    public bool Boss => !SecondPhase.IsDefaultOrEmpty;
}

public sealed record Enemy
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
    public EnemyType Type => Bestiary.Get(Kind);
    public bool Boss => Type.Boss;
    public bool Alive => Health > 0;
    public string Name => Type.Name;
    public ImmutableArray<Move> Pattern => Enraged ? Type.SecondPhase : Type.Pattern;
    public Move Intent => Pattern[Step];
    public bool Stoked => Kind == EnemyKind.Kiln && Effects.Has(Status.Burn);
    public bool CanFeed(Effects wounds) => Trait == Trait.Vampiric ||
        (Kind == EnemyKind.Widow && Intent == Move.Feed || Intent == Move.Bloom) && wounds.Has(Status.Poison);
    public bool BreaksOnGuard => Kind == EnemyKind.Keeper && Intent is Move.Crush or Move.Slam;

    internal Enemy Copy() => this with { Effects = Effects.Copy() };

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
