namespace BossOfTheDungeons.Domain.Crafting;

public readonly record struct ForgeBand(int Chance, int Tier, int Minimum, int Maximum);

// Previewing a range must leave the campaign's next roll untouched.
public sealed class EssencePlan
{
    public const int MinimumLevel = 15;
    public Item Original { get; }
    public int Affix { get; }
    public Essence Material { get; }
    public bool Temper { get; }
    public ItemPropertyType Stat { get; }
    public int Shards => Temper ? 12 : 4;
    public int Units => Temper ? 2 : 1;
    public ImmutableArray<ForgeBand> Bands { get; }

    private EssencePlan(Item item, int affix, Essence material, bool temper)
    {
        Original = item;
        Affix = affix;
        Material = material;
        Temper = temper;
        var old = item.Affixes[affix];
        bool flat = old.IsPrefix;
        Stat = flat ? material.Prefix : material.Suffix;
        if (temper)
        {
            int best = flat ? 15 : 70;
            int worst = Modifier.DamageRange(flat, 4).Min;
            Bands = [new(40, Modifier.ExceptionalTier, best, best), new(40, 1, old.Value, old.Value), new(20, 4, worst, worst)];
        }
        else
        {
            var low = Modifier.DamageRange(flat, 2);
            var high = Modifier.DamageRange(flat, 1);
            Bands = [new(75, 2, low.Min, low.Max), new(25, 1, high.Min, high.Max)];
        }
    }

    public static bool Accepts(Item item) =>
        !item.Sealed && item.Rarity == ItemRate.Rare && item.Level is >= MinimumLevel and <= ItemGenerator.LevelCap &&
        (item.Type is ItemTypeEnum.Ring or ItemTypeEnum.Amulet ||
            item is { Type: ItemTypeEnum.Weapon, Weapon: WeaponItemTypeEnum.OneHanded or WeaponItemTypeEnum.TwoHanded });

    // Tempering uses the current type. A directed replacement always supplies a different one.
    public static EssencePlan? Create(Item item, int affix, DamageType? target)
    {
        if (!Accepts(item) || affix < 0 || affix >= item.Affixes.Length) return null;
        var old = item.Affixes[affix];
        if (old.Bound || old.IsPrefix != (item.Type == ItemTypeEnum.Weapon)) return null;
        ItemPropertyType Property(Essence e) => old.IsPrefix ? e.Prefix : e.Suffix;
        if (target is null)
        {
            var source = Essence.All.FirstOrDefault(e => Property(e) == old.Stat);
            return old.Tier == 1 && source != null ? new(item, affix, source, true) : null;
        }
        if (item.Refined) return null;
        var material = Essence.All.FirstOrDefault(e => e.Type == target);
        if (material == null || item.Affixes.Any(m => m.Stat == Property(material))) return null;
        return new(item, affix, material, false);
    }

    public bool CanPay(Character hero) => hero.Shards >= Shards && hero.EssenceCount(Material.Type) >= Units;
    public Decision Order(int index) => Temper ? new Decision.Temper(index, Affix) : new Decision.Refine(index, Affix, Material.Type);

    public Item Preview(int band, bool maximum)
    {
        var range = Bands[band];
        return WithRolledAffix(range.Tier, maximum ? range.Maximum : range.Minimum);
    }

    internal ForgeBand BandAt(int roll)
    {
        if (roll < 0) throw new ArgumentOutOfRangeException(nameof(roll));
        foreach (var band in Bands)
        {
            if (roll < band.Chance) return band;
            roll -= band.Chance;
        }
        throw new ArgumentOutOfRangeException(nameof(roll));
    }

    internal Item Roll(Dice random)
    {
        var band = BandAt(random.Next(100));
        return WithRolledAffix(band.Tier, random.Next(band.Minimum, band.Maximum + 1));
    }

    private Item WithRolledAffix(int tier, int value) => Original with
    {
        Affixes = Original.Affixes.SetItem(Affix, new Modifier(Stat, value, tier)),
        Refined = Original.Refined || !Temper,
        TemperedAffix = Temper ? Affix : null
    };
}
