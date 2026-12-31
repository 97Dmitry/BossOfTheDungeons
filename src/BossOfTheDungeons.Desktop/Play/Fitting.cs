using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Equipment;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Presentation.Workshop;

namespace BossOfTheDungeons.Desktop.Play;

// A pending order uses bag and shop indices. Swapping two identical rings
// changes its target, so compare references until the player confirms.
internal sealed class EquipmentSnapshot(Campaign run)
{
    private readonly int _revision = run.History.Count;
    private readonly Item[] _bag = [.. run.Hero.Inventory.Bag];
    private readonly Item[] _stock = [.. run.Shop.Products];

    public bool IsCurrent(Campaign current) => ReferenceEquals(current, run) && _revision == current.History.Count
        && _bag.SequenceEqual(current.Hero.Inventory.Bag, ReferenceEqualityComparer.Instance)
        && _stock.SequenceEqual(current.Shop.Products, ReferenceEqualityComparer.Instance);
}

internal sealed class Fitting
{
    private readonly Inventory _inventory;
    private readonly Lazy<GearComparison> _comparison;
    private readonly Lazy<IReadOnlyList<Page>> _pages;
    public Item Item { get; }
    public Slot Slot { get; }
    public string Caption { get; }
    public GearComparison Comparison => _comparison.Value;
    public IReadOnlyList<Page> Pages => _pages.Value;
    public sealed record Column(string Title, IReadOnlyList<string> Lines);
    public sealed record Page(Column Left, Column? Right);

    public Fitting(Character hero, Item item, Slot slot, string caption, Item? original = null)
    {
        _inventory = hero.Inventory;
        Item = item;
        Slot = slot;
        Caption = caption;
        _comparison = new(() => GearComparison.Create(hero, item, slot, original));
        _pages = new(() => Describe(hero.Inventory, original).ToArray());
    }

    public Item? Preview(Slot slot) => slot == Slot ? Item :
        Comparison.Displaced.Contains(slot) ? null : _inventory.Equipped.GetValueOrDefault(slot);

    private IEnumerable<Page> Describe(Inventory inventory, Item? original)
    {
        var sets = Comparison.Sets.Select(DescribeSet).ToArray();
        foreach (var page in Spread(sets[0], sets.ElementAtOrDefault(1))) yield return page;
        var worn = Comparison.Displaced.Select(slot => inventory.Equipped.GetValueOrDefault(slot)).OfType<Item>();
        var replaced = original == null ? worn.SelectMany(Properties).ToArray() : Properties(original);
        foreach (var page in Spread(new(original == null ? "Сейчас" : "До ковки",
                     replaced.Length == 0 ? ["Ячейка свободна"] : replaced), new("После", Properties(Item))))
            yield return page;
    }

    private Column DescribeSet(SetComparison set)
    {
        if (Item.Sigil == Sigil.None) return new(set.Title, set.Lines);
        var (name, condition, bonus) = Sigils.Describe(Item.Sigil);
        string state = set.After.Has(Item.Sigil) ? "активна" : "неактивна";
        return new(set.Title, [$"{name} · {state}", condition, bonus, .. set.Lines]);
    }

    private static string[] Properties(Item item)
    {
        string[] description = [item.Name, EquipmentMenu.ItemInfo(item)];
        if (item.Sigil == Sigil.None) return description;
        var rule = Sigils.Describe(item.Sigil);
        return [.. description, rule.Condition, rule.Bonus];
    }

    // Break only at word boundaries. Even the longest combination of effects and
    // reactions remains accessible without shrinking the entire card to fit it.
    private static IEnumerable<Page> Spread(Column left, Column? right)
    {
        const int rows = 6;
        string[] a = Wrap(left.Lines, right == null ? 62 : 31);
        string[] b = right == null ? [] : Wrap(right.Lines, 31);
        for (int i = 0; i < Math.Max(a.Length, b.Length); i += rows)
        {
            yield return new(new(left.Title, a.Skip(i).Take(rows).ToArray()),
                right == null ? null : new(right.Title, b.Skip(i).Take(rows).ToArray()));
        }
    }

    private static string[] Wrap(IReadOnlyList<string> lines, int limit)
    {
        var result = new List<string>();
        foreach (var text in lines)
        {
            var rest = text.AsSpan().Trim();
            while (rest.Length > limit)
            {
                int end = rest[..(limit + 1)].LastIndexOf(" · ");
                if (end < 1) end = rest[..(limit + 1)].LastIndexOf(' ');
                else end += 2;
                if (end < 1) end = limit;
                result.Add(rest[..end].ToString());
                rest = rest[end..].TrimStart();
            }
            if (!rest.IsEmpty) result.Add(rest.ToString());
        }
        return result.ToArray();
    }
}
