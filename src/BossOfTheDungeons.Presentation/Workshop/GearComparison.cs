namespace BossOfTheDungeons.Presentation.Workshop;

// The forge compares two versions of the same item in the same slot. A normal
// fitting instead compares the proposed loadout against what the hero wears.
public sealed class GearComparison
{
    public Item Item { get; }
    public Slot Slot { get; }
    public IReadOnlyList<Slot> Displaced { get; }
    public IReadOnlyList<SetComparison> Sets { get; }

    private GearComparison(Character hero, Item item, Slot slot, Item? original)
    {
        Item = item;
        Slot = slot;
        var bag = hero.Inventory;
        Displaced = bag.Displaced(item, slot);
        Item[] before = original == null ? [.. bag.Equipped.Values] : [.. bag.Preview(original, slot)];
        Sets = CompareSets(hero, before, [.. bag.Preview(item, slot)]);
    }

    public static GearComparison Create(Character hero, Item item, Slot slot, Item? original = null) =>
        new(hero, item, slot, original);

    internal static IReadOnlyList<SetComparison> CompareSets(Character hero, Item[] before, Item[] after)
    {
        var active = new SetComparison(hero, hero.ActiveSet, before, after);
        return hero.ReserveSet is { } reserve
            ? [active, new SetComparison(hero, reserve, before, after)]
            : [active];
    }

    public static IEnumerable<ForgeOutcome> Outcomes(EssencePlan plan)
    {
        for (int i = 0; i < plan.Bands.Length; i++)
        {
            var band = plan.Bands[i];
            bool range = band.Minimum != band.Maximum;
            yield return new(plan.Preview(i, false), band.Chance, range ? "мин." : "");
            if (range) yield return new(plan.Preview(i, true), band.Chance, "макс.");
        }
    }
}

public readonly record struct ForgeOutcome(Item Result, int Chance, string Bound);

public sealed class SetComparison
{
    public SkillSet Set { get; }
    public string Title { get; }
    public HeroStats Before { get; }
    public HeroStats After { get; }
    public IReadOnlyList<string> Lines => [.. Details.Select(line => line.Text)];
    internal Panel Details { get; } = [];

    internal SetComparison(Character hero, SkillSet set, Item[] current, Item[] candidate)
    {
        Set = set;
        Title = $"{SkillSets.Name(set)} · {Auras.Describe(set.Aura).Name}";
        Before = HeroStats.Calculate(hero, current, set.Aura);
        After = HeroStats.Calculate(hero, candidate, set.Aura);
        GearInfo.RuneChanges(Details, Before, After);
        GearInfo.UniqueChanges(Details, Before, After, current, candidate);
        GearInfo.CompareBuild(Details, hero, hero, Before, After, candidate, current, set);
    }
}
