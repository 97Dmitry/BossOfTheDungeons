namespace BossOfTheDungeons.Domain.Battles;

public static class Initiative
{
    public const int Tick = 1000;
    public const int Threshold = 1_000_000;
    public const int MaxActions = Battle.RoundLimit * 14 / 10;

    public static float Calculate(float value, float slowPercent = 0)
    {
        if (!float.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
        if (!float.IsFinite(slowPercent) || slowPercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(slowPercent));
        // Round only once, after all modifiers. The clock uses these same hundredths.
        double speed = value * (100d - slowPercent) / 100;
        if (speed >= 14) return 14;
        if (speed <= 6) return 6;
        decimal exact = (decimal)value * (100 - (decimal)slowPercent) / 100;
        return (float)Math.Round(exact, 2, MidpointRounding.AwayFromZero);
    }

    public static float Base(EnemyKind kind) => kind switch
    {
        EnemyKind.Revenant or EnemyKind.Bear or EnemyKind.Smelter => 8,
        EnemyKind.Guard or EnemyKind.Keeper or EnemyKind.Kiln or EnemyKind.Bran => 8.5f,
        EnemyKind.Chimera or EnemyKind.Briar or EnemyKind.Gardener or EnemyKind.Tollkeeper => 9,
        EnemyKind.Leech or EnemyKind.Ringer or EnemyKind.Iva => 9.5f,
        EnemyKind.Oracle or EnemyKind.Cinderling or EnemyKind.Astronomer or EnemyKind.Namesake => 10,
        EnemyKind.Widow or EnemyKind.Roy => 10.5f,
        EnemyKind.Wisp or EnemyKind.Viper => 11,
        EnemyKind.Hound => 12,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static int Rate(float speed) => (int)MathF.Round(speed * 100);

    internal static int Wait(int readiness, int rate) => (Threshold - readiness + rate - 1) / rate;
}

public readonly record struct Slow(int Percent, int Until);

public sealed class SlowEffects
{
    private readonly List<Slow> _active = [];
    public IReadOnlyList<Slow> Active { get; }
    public int Percent => _active.Count == 0 ? 0 : _active.Max(s => s.Percent);
    internal int NextExpiry => _active.Count == 0 ? int.MaxValue : _active.Min(s => s.Until);

    public SlowEffects() => Active = _active.AsReadOnly();
    internal SlowEffects Copy()
    {
        var copy = new SlowEffects();
        copy._active.AddRange(_active);
        return copy;
    }

    internal bool Apply(int percent, int until)
    {
        if (percent is <= 0 or > 100 || until <= 0) return false;
        int index = _active.FindIndex(s => s.Percent == percent);
        if (index < 0) _active.Add(new(percent, until));
        else if (_active[index].Until < until) _active[index] = new(percent, until);
        else return false;
        return true;
    }

    internal void Expire(int time) => _active.RemoveAll(s => s.Until <= time);
    internal void Cleanse() => _active.Clear();
}
