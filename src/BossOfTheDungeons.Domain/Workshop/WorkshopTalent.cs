namespace BossOfTheDungeons.Domain.Workshop;

// Slots are local to the compiled pack. Only exit IDs go into a replay.
public sealed record WorkshopLink(int Slot, string Name);

public sealed record WorkshopTalent(string Id, int Slot, string Group, string Name, Talent Effect, int Cost,
    ImmutableArray<WorkshopLink> Parents, ImmutableArray<WorkshopLink> Excludes);

// The same state is used to prove routes in the editor and to charge a live group once.
public readonly record struct WorkshopProgress
{
    private readonly ulong _known;
    public int Remaining { get; }

    public WorkshopProgress(int budget) => Remaining = budget;

    private WorkshopProgress(int remaining, ulong known)
    {
        Remaining = remaining;
        _known = known;
    }

    private bool Knows(int slot) => (_known & (1UL << slot)) != 0;

    public string? Blocked(WorkshopTalent? talent)
    {
        if (talent == null) return null;
        if (Knows(talent.Slot)) return "Талант уже изучен.";
        foreach (var other in talent.Excludes)
            if (Knows(other.Slot)) return $"Уже выбран талант «{other.Name}».";
        if (!talent.Parents.IsEmpty && !HasEntry(talent.Parents))
            return "Сначала изучите " + string.Join(" или ", talent.Parents.Select(p => $"«{p.Name}»")) + ".";
        return Remaining < talent.Cost ? $"Нужно {talent.Cost} очк. Осталось {Remaining}." : null;
    }

    private bool HasEntry(ImmutableArray<WorkshopLink> parents)
    {
        foreach (var entry in parents)
            if (Knows(entry.Slot)) return true;
        return false;
    }

    public WorkshopProgress? After(WorkshopTalent? talent) => talent == null ? this :
        Blocked(talent) != null ? null : new WorkshopProgress(Remaining - talent.Cost, _known | (1UL << talent.Slot));
}
