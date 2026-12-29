namespace BossOfTheDungeons.Domain.Equipment;

public static class ItemGenerator
{
    public const int LevelCap = 24;
    public const int ReforgeCost = 2;

    internal static Item Generate(Dice random, int level, ItemRate? rarity = null, ItemTypeEnum? type = null,
        bool tactical = false)
    {
        if (rarity == ItemRate.Unique) throw new ArgumentOutOfRangeException(nameof(rarity));
        level = Math.Clamp(level, 1, LevelCap);
        var rate = rarity ?? random.Next(100) switch
        {
            < 26 => ItemRate.Common,
            < 73 => ItemRate.Magical,
            < 97 => ItemRate.Rare,
            _ => ItemRate.Legendary
        };
        var relic = rate == ItemRate.Legendary ? (Relic)random.Next(1, Enum.GetValues<Relic>().Length) : Relic.None;
        var slot = relic switch
        {
            Relic.Bell or Relic.Cinder => ItemTypeEnum.Weapon,
            Relic.Salt => ItemTypeEnum.Gloves,
            Relic.Rod => ItemTypeEnum.Amulet,
            Relic.Furnace => ItemTypeEnum.Armor,
            Relic.Ink => ItemTypeEnum.Belt,
            _ => type ?? (ItemTypeEnum)random.Next(Enum.GetValues<ItemTypeEnum>().Length)
        };
        WeaponItemTypeEnum? weapon = slot != ItemTypeEnum.Weapon ? null : relic switch
        {
            Relic.Bell => WeaponItemTypeEnum.TwoHanded,
            Relic.Cinder => WeaponItemTypeEnum.OneHanded,
            _ => (WeaponItemTypeEnum)random.Next(3)
        };
        var count = rate switch
        {
            ItemRate.Common => 0,
            ItemRate.Magical => random.Next(1, 3),
            ItemRate.Rare => random.Next(3, 5),
            _ => 2
        };
        var item = new Item(slot, weapon, level, rate, [], relic);
        for (var i = 0; i < count; i++)
            item = item with { Affixes = [.. item.Affixes, Roll(random, item, tactical)] };
        return item;
    }

    internal static Item Upgrade(Dice random, Item item, bool universalOnly = false, bool tactical = false)
    {
        if (!item.CanUpgrade) throw new InvalidOperationException("Нет места для свойства.");
        return item.Add(Roll(random, item, tactical, universalOnly: universalOnly));
    }

    internal static Item Reforge(Dice random, Item item, int index, bool tactical = false)
    {
        if (item.Sealed) throw new InvalidOperationException("Предмет запечатан.");
        if (item.Affixes[index].Bound) throw new InvalidOperationException("Свойство закреплено.");
        var replacement = Roll(random, item, tactical, item.Affixes[index].IsPrefix);
        return item with { Affixes = item.Affixes.SetItem(index, replacement) };
    }

    private static Modifier Roll(Dice random, Item item, bool tactical, bool? prefix = null, bool universalOnly = false)
    {
        bool usePrefix = prefix ?? (item.HasSpace(true) && (!item.HasSpace(false) || random.Next(2) == 0));
        var choices = Enum.GetValues<ItemPropertyType>()
            .Where(s => tactical || s != ItemPropertyType.Initiative)
            .Where(s => Modifier.IsPrefixStat(s) == usePrefix && Modifier.Fits(s, universalOnly ? null : item)
                && item.Affixes.All(a => a.Stat != s))
            .ToArray();
        var stat = choices[random.Next(choices.Length)];
        var rank = random.Next(1, 6 - item.BestTier);
        int Damage()
        {
            var (min, max) = Modifier.DamageRange(usePrefix, 5 - rank);
            return random.Next(min, max + 1);
        }
        int roll = stat switch
        {
            ItemPropertyType.Initiative => rank * 25, // hundredths
            ItemPropertyType.Life => 7 * rank + random.Next(3, 9),
            ItemPropertyType.Armor => 6 * rank + random.Next(3, 8),
            ItemPropertyType.MagicResistance or ItemPropertyType.ChaosResistance => 4 * rank + random.Next(3, 7),
            ItemPropertyType.Affliction => rank * 7 + random.Next(3, 9),
            ItemPropertyType.HitDamage => rank * 4 + random.Next(2, 6),
            ItemPropertyType.CriticalChance => rank + random.Next(2, 5),
            ItemPropertyType.Mana => rank > 2 ? 2 : 1,
            ItemPropertyType.Power => 1 + rank,
            >= ItemPropertyType.AddedPhysical and <= ItemPropertyType.AddedHoly or
                >= ItemPropertyType.PhysicalDamage and <= ItemPropertyType.HolyDamage => Damage(),
            ItemPropertyType.PoisonOnHit => rank * 4 + random.Next(3, 7),
            _ => rank + random.Next(1, 4)
        };
        return new Modifier(stat, roll, 5 - rank);
    }
}
