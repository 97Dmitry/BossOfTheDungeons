namespace BossOfTheDungeons.Domain.Equipment;

public enum Relic { None, Bell, Salt, Rod, Furnace, Ink, Cinder }

public sealed record Modifier(ItemPropertyType Stat, int Value, int Tier = 0, bool Bound = false)
{
    public const int ExceptionalTier = -1;
    public bool IsPrefix => IsPrefixStat(Stat);

    // Flat weapon damage and percentage jewelry damage share these rolls with the forge.
    internal static (int Min, int Max) DamageRange(bool prefix, int tier)
    {
        int rank = 5 - tier;
        return prefix ? (rank * 2 + 1, rank * 2 + 3) : (rank * 10 + 6, rank * 10 + 10);
    }

    public static bool IsPrefixStat(ItemPropertyType stat) => stat is ItemPropertyType.Life
        or ItemPropertyType.Armor or ItemPropertyType.Power or ItemPropertyType.HitDamage
        or ItemPropertyType.Affliction or >= ItemPropertyType.AddedPhysical and <= ItemPropertyType.AddedHoly;

    // A null base restricts a contract to properties that fit every slot.
    internal static bool Fits(ItemPropertyType stat, Item? item) => stat switch
    {
        >= ItemPropertyType.AddedPhysical and <= ItemPropertyType.AddedHoly or ItemPropertyType.PoisonOnHit =>
            item?.Weapon is WeaponItemTypeEnum.OneHanded or WeaponItemTypeEnum.TwoHanded,
        >= ItemPropertyType.PhysicalDamage and <= ItemPropertyType.HolyDamage =>
            item?.Type is ItemTypeEnum.Amulet or ItemTypeEnum.Ring,
        ItemPropertyType.Initiative => item?.Type == ItemTypeEnum.Boots,
        _ => true
    };

    private string Amount => Stat == ItemPropertyType.Initiative
        ? (Value / 100f).ToString("+0.00;−0.00;0.00", System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))
        : $"{Value:+0;−0;0}";

    public override string ToString() => Amount + (Stat switch
    {
        ItemPropertyType.Strength => " к силе",
        ItemPropertyType.Dexterity => " к ловкости",
        ItemPropertyType.Intelligence => " к интеллекту",
        ItemPropertyType.Life => " к здоровью",
        ItemPropertyType.Armor => " к броне",
        ItemPropertyType.Power => " к силе умений",
        ItemPropertyType.HitDamage => "% урона ударами",
        ItemPropertyType.Affliction => "% урона от состояний",
        ItemPropertyType.MagicResistance => " п. п. к сопротивлению магии",
        ItemPropertyType.ChaosResistance => " п. п. к сопротивлению хаосу",
        ItemPropertyType.CriticalChance => " п. п. к шансу крита",
        ItemPropertyType.Mana => " к запасу маны",
        ItemPropertyType.AddedPhysical => " физического урона к умениям",
        ItemPropertyType.AddedMagic => " магического урона к умениям",
        ItemPropertyType.AddedChaos => " урона хаосом к умениям",
        ItemPropertyType.AddedFire => " урона огнём к умениям",
        ItemPropertyType.AddedHoly => " святого урона к умениям",
        ItemPropertyType.PhysicalDamage => "% физического урона",
        ItemPropertyType.MagicDamage => "% магического урона",
        ItemPropertyType.ChaosDamage => "% урона хаосом",
        ItemPropertyType.FireDamage => "% урона огнём",
        ItemPropertyType.HolyDamage => "% святого урона",
        ItemPropertyType.PoisonOnHit => "% урона ядом. Попадания отравляют",
        ItemPropertyType.Initiative => " к инициативе",
        _ => throw new ArgumentOutOfRangeException()
    });
}

public sealed record Item(ItemTypeEnum Type, WeaponItemTypeEnum? Weapon, int Level, ItemRate Rarity,
    ImmutableArray<Modifier> Affixes, Relic Relic = Relic.None, Sigil Sigil = Sigil.None, UniqueId Unique = UniqueId.None)
{
    public bool Refined { get; init; }
    public int? TemperedAffix { get; init; }
    public bool Sealed => TemperedAffix != null || Relic != Relic.None || Unique != UniqueId.None;
    public Ascendancy RequiredPath => Unique == UniqueId.None ? Ascendancy.None : Uniques.RequiredPath(Unique);
    public string Name => Unique != UniqueId.None ? Uniques.Name(Unique) : Relic switch
    {
        Relic.Bell => "Могильный звон",
        Relic.Salt => "Соль на ране",
        Relic.Rod => "Громоотвод",
        Relic.Furnace => "Сердце печи",
        Relic.Ink => "Чернильный омут",
        Relic.Cinder => "Долг кузнеца",
        _ => $"{BaseName} {Suffix()}"
    };

    public string Effect => Unique != UniqueId.None ? Uniques.Effect(Unique) : Relic switch
    {
        Relic.Bell => "При гибели врага взрыв наносит остальным урон хаосом в размере 20% его максимального здоровья. Запас маны −2.",
        Relic.Salt => "Удары, вызывающие кровотечение, также отравляют цель. Урон ударов −20%.",
        Relic.Rod => "Критические удары накладывают шок. Сопротивление магии −20 п. п.",
        Relic.Furnace => "В начале боя даёт барьер на 30% здоровья. Максимум здоровья −15%.",
        Relic.Ink => "Фляга полностью восстанавливает ману, но лечение уменьшается на 15% максимального здоровья.",
        Relic.Cinder => "Поджигающие удары также накладывают излом. Сопротивление хаосу −15 п. п.",
        _ => ""
    };

    public string BaseName => Type switch
    {
        ItemTypeEnum.Helmet => "Шлем",
        ItemTypeEnum.Gloves => "Перчатки",
        ItemTypeEnum.Boots => "Сапоги",
        ItemTypeEnum.Armor => "Кираса",
        ItemTypeEnum.Belt => "Пояс",
        ItemTypeEnum.Ring => "Кольцо",
        ItemTypeEnum.Amulet => "Амулет",
        ItemTypeEnum.Weapon when Weapon == WeaponItemTypeEnum.Shield => "Щит",
        ItemTypeEnum.Weapon when Unique == UniqueId.Longbow => "Лук",
        ItemTypeEnum.Weapon when Weapon == WeaponItemTypeEnum.TwoHanded => "Секира",
        ItemTypeEnum.Weapon => "Клинок",
        _ => throw new ArgumentOutOfRangeException()
    };

    private string Suffix() => Affixes.FirstOrDefault()?.Stat switch
    {
        ItemPropertyType.Life => "истока",
        ItemPropertyType.Armor => "стража",
        ItemPropertyType.Power => "охотника",
        ItemPropertyType.HitDamage => "раскола",
        ItemPropertyType.Affliction => "тления",
        ItemPropertyType.Strength => "титана",
        ItemPropertyType.Dexterity => "рыси",
        ItemPropertyType.Intelligence => "архивиста",
        ItemPropertyType.MagicResistance => "завесы",
        ItemPropertyType.ChaosResistance => "затмения",
        ItemPropertyType.CriticalChance => "иглы",
        ItemPropertyType.Mana => "сна",
        ItemPropertyType.AddedPhysical or ItemPropertyType.PhysicalDamage => "стали",
        ItemPropertyType.AddedMagic or ItemPropertyType.MagicDamage => "чародея",
        ItemPropertyType.AddedChaos or ItemPropertyType.ChaosDamage => "хаоса",
        ItemPropertyType.AddedFire or ItemPropertyType.FireDamage => "пламени",
        ItemPropertyType.AddedHoly or ItemPropertyType.HolyDamage => "света",
        ItemPropertyType.PoisonOnHit => "гадюки",
        ItemPropertyType.Initiative => "стремительности",
        _ => "дозора"
    };

    public Modifier Base => Type switch
    {
        ItemTypeEnum.Helmet => new(ItemPropertyType.MagicResistance, 7 + Level / 2),
        ItemTypeEnum.Gloves => new(ItemPropertyType.HitDamage, 6 + Level / 2),
        ItemTypeEnum.Boots => new(ItemPropertyType.ChaosResistance, 7 + Level / 2),
        ItemTypeEnum.Armor => new(ItemPropertyType.Armor, 12 + Level * 2),
        ItemTypeEnum.Belt => new(ItemPropertyType.Life, 10 + Level),
        ItemTypeEnum.Ring => new(ItemPropertyType.CriticalChance, 3 + Level / 4),
        ItemTypeEnum.Amulet => new(ItemPropertyType.Affliction, 10 + Level),
        ItemTypeEnum.Weapon when Weapon == WeaponItemTypeEnum.Shield => new(ItemPropertyType.Armor, 16 + Level * 2),
        ItemTypeEnum.Weapon when Weapon == WeaponItemTypeEnum.TwoHanded => new(ItemPropertyType.Power, 7 + Level),
        ItemTypeEnum.Weapon => new(ItemPropertyType.Power, 3 + Level / 3),
        _ => throw new ArgumentOutOfRangeException()
    };

    public int Price => 8 + Level * 2 + (Rarity switch
    {
        ItemRate.Common => 0,
        ItemRate.Magical => 9,
        ItemRate.Rare => 22,
        _ => 46
    });
    public int SellPrice => Price / 3;
    public int Salvage => (int)Rarity + 1;
    public int UpgradeCost => Affixes.Length + 1;
    public bool CanUpgrade => !Sealed && Affixes.Length < 4;
    public int BestTier => Math.Max(1, 4 - Level / 5);
    public bool HasImprint => Affixes.Any(m => m.Bound);

    // The first two affixes must be a prefix and a suffix, even when upgrading a common item.
    internal bool HasSpace(bool prefix) => Affixes.Length < 4 &&
        Affixes.Count(m => m.IsPrefix == prefix) < (Affixes.Length < 2 ? 1 : 2);

    internal Item Add(Modifier affix) => this with
    {
        Rarity = Affixes.Length < 2 ? ItemRate.Magical : ItemRate.Rare,
        Affixes = [.. Affixes, affix]
    };
}
