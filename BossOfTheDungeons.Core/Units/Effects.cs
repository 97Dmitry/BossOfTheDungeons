using BossOfTheDungeons.Dungeons;

namespace BossOfTheDungeons.Units;

public enum Status { Bleed, Burn, Poison, Shock, Fracture }

public sealed record Effect(Status Kind, int Power, int Turns)
{
    public int? Owner { get; init; }
    public int Id { get; init; }
    public int NextAt { get; init; } = Initiative.Tick;
    public bool Explosive { get; init; }
    public bool ChaosBurn { get; init; }
    public bool Damaging => Kind is Status.Bleed or Status.Burn or Status.Poison;
    public DamageType Type => Kind switch
    {
        Status.Burn => ChaosBurn ? DamageType.ChaosDamage : DamageType.FireDamage,
        Status.Poison => DamageType.ChaosDamage,
        _ => DamageType.PhysicalDamage
    };
}

public sealed class Effects
{
    public const int PoisonCap = 6;
    private readonly List<Effect> _active;
    public IReadOnlyList<Effect> Active { get; }
    public bool Has(Status kind) => _active.Exists(e => e.Kind == kind);
    public bool HasDifferentKinds => _active.Count >= 2 && _active.Exists(e => e.Kind != _active[0].Kind);
    public Effects() : this([]) { }
    private Effects(List<Effect> active)
    {
        _active = active;
        Active = active.AsReadOnly();
    }
    internal int Time { get; set; }
    // Only the actual party (or an independent preview) can allocate party-wide IDs.
    internal Func<int>? NextId { get; set; }
    internal int NextEvent => _active.Count == 0 ? int.MaxValue : _active.Min(e => e.NextAt);
    internal Effects Copy() => new([.. _active]) { Time = Time };
    internal void Cleanse() => _active.Clear();
    internal void ConsumeDamage() => _active.RemoveAll(e => e.Damaging);
    internal void Remove(Status kind) => _active.RemoveAll(e => e.Kind == kind);

    internal Effect? ConsumeBurnTurn()
    {
        int index = _active.FindIndex(e => e.Kind == Status.Burn);
        if (index < 0) return null;
        var burn = _active[index];
        if (burn.Turns == 1) _active.RemoveAt(index);
        else _active[index] = burn with { Turns = burn.Turns - 1 };
        return burn;
    }

    internal int ConsumeWeakestDoses(int limit, bool requireAll = false) => TakeDoses(limit, requireAll).Length;

    internal Effect[] TakeDoses(int limit, bool requireAll = false)
    {
        var doses = _active.Where(e => e.Kind == Status.Poison)
            .OrderBy(e => e.Power * e.Turns).Take(limit).ToArray();
        if (requireAll && doses.Length < limit) return [];
        foreach (var dose in doses) _active.Remove(dose);
        return doses;
    }

    internal bool Apply(Status kind, int power, int turns, bool explosive = false, bool chaosBurn = false,
        int? nextAt = null, int? owner = null)
    {
        if (turns <= 0) return false;
        int due = nextAt ?? Time + Initiative.Tick;
        var existing = Active.Where(e => e.Kind == kind).ToArray();
        if (kind == Status.Poison && existing.Length == PoisonCap)
        {
            var weakest = existing.MinBy(e => e.Power * e.Turns)!;
            if (weakest.Power * weakest.Turns > power * turns) return false;
            if (weakest.Power == power) due = Math.Min(due, weakest.NextAt);
            _active.Remove(weakest);
        }
        else if (kind != Status.Poison && existing.Length > 0)
        {
            var old = existing[0];
            if (old.Damaging && old.Power == power) due = Math.Min(due, old.NextAt);
            bool newAuthor = old.Damaging && owner != null && old.Owner != owner;
            if (old.Power > power || old.Power == power && !newAuthor && (old.Turns > turns ||
                old.Turns == turns && (old.Explosive || !explosive) && (old.Damaging || old.NextAt >= due))) return false;
            _active.Remove(old);
        }
        _active.Add(new Effect(kind, power, turns)
        {
            Owner = owner,
            Id = NextId?.Invoke() ?? 0,
            NextAt = due,
            Explosive = explosive,
            ChaosBurn = kind == Status.Burn && chaosBurn
        });
        return true;
    }

    public int Damage(Defense defense, bool remaining = false) => Active.Where(e => e.Damaging)
        .Sum(e => DamagePerTurn(e, defense) * (remaining ? e.Turns : 1));

    public int DamagePerTurn(Effect effect, Defense defense) =>
        DamageCalculation.Dealt(effect.Power, effect.Type, defense, this, periodic: true);

    internal int ExtendDamage(int turns, int limit, Status? only = null)
    {
        int changed = 0;
        for (int i = 0; i < _active.Count; i++)
        {
            var effect = _active[i];
            if (!effect.Damaging || effect.Turns >= limit || only != null && effect.Kind != only) continue;
            _active[i] = effect with { Turns = Math.Min(limit, effect.Turns + turns) };
            changed++;
        }
        return changed;
    }

    internal int DueDamage(Defense defense) => Active.Where(e => e.Damaging && e.NextAt == Time)
        .Sum(e => DamagePerTurn(e, defense));

    internal void Elapse(bool timed = false, bool damageOnly = false)
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            var effect = Active[i];
            if (timed && effect.NextAt != Time || damageOnly && !effect.Damaging) continue;
            if (effect.Turns <= 1) _active.RemoveAt(i);
            else _active[i] = effect with
            {
                Turns = effect.Turns - 1,
                NextAt = timed ? Time + Initiative.Tick : effect.NextAt
            };
        }
    }
}
