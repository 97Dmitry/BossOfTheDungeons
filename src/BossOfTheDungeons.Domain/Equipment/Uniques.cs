using static BossOfTheDungeons.Domain.Equipment.ItemPropertyType;

namespace BossOfTheDungeons.Domain.Equipment;

// Each prize carries one bit. The combined mask belongs to the evaluated loadout.
[Flags]
public enum UniqueId : long
{
    None = 0, Reprisal = 1, AshSeal = 2, Spindle = 4, Reaper = 8, Midnight = 16, WindAsh = 32,
    RedOath = 1L << 6, IronEcho = 1L << 7, Unmask = 1L << 8,
    DawnNeedle = 1L << 9, RaidSpurs = 1L << 10, ThinIce = 1L << 11,
    Stormglass = 1L << 12, BoneLantern = 1L << 13, ToxicStar = 1L << 14,
    Retort = 1L << 15, DarkOrbit = 1L << 16, NullShell = 1L << 17,
    Lockpick = 1L << 18, BlackSail = 1L << 19, TwinStep = 1L << 20,
    Purse = 1L << 21, Firefly = 1L << 22, RedSilk = 1L << 23,
    ShieldBell = 1L << 24, Censer = 1L << 25, ChoirRing = 1L << 26,
    Longbow = 1L << 27, Talon = 1L << 28, Barbs = 1L << 29,
    EmberRing = 1L << 30, TwinFangs = 1L << 31
}

public static class Uniques
{
    private sealed record Prize(Item Item, string Name, string Effect, Ascendancy Path = Ascendancy.None);

    private static Prize Signature(Ascendancy path, UniqueId id, string name, ItemTypeEnum slot,
        Modifier first, Modifier second, string effect, WeaponItemTypeEnum? weapon = null) =>
        new(new Item(slot, weapon, 14, ItemRate.Unique, [first, second], Unique: id), name, effect, path);

    // Immutable, level-independent rolls. Looking at an altar consumes no loot rolls.
    private static readonly Dictionary<UniqueId, Prize> Prizes = new Prize[]
    {
        new(new(ItemTypeEnum.Weapon, WeaponItemTypeEnum.Shield, 9, ItemRate.Unique,
            [new(Life, 22), new(HitDamage, -15)], Unique: UniqueId.Reprisal),
            "Щит отплаты", "Пока вы защищаетесь, атакующие вас враги получают шок на 2 такта."),
        new(new(ItemTypeEnum.Amulet, null, 9, ItemRate.Unique,
            [new(Intelligence, 5), new(MagicResistance, -18)], Unique: UniqueId.AshSeal),
            "Печать пепла", "Огненная часть ваших ударов и ваши поджоги наносят урон хаосом."),
        new(new(ItemTypeEnum.Gloves, null, 9, ItemRate.Unique,
            [new(CriticalChance, 6), new(Affliction, -25)], Unique: UniqueId.Spindle),
            "Веретено охоты", "Попадание по невредимой цели открывает кровотечение и накладывает излом."),
        new(new(ItemTypeEnum.Weapon, WeaponItemTypeEnum.TwoHanded, 21, ItemRate.Unique,
            [new(Affliction, 35), new(Strength, 6)], Unique: UniqueId.Reaper),
            "Секира жнеца", "«Удар» сразу наносит оставшийся урон от прежнего кровотечения и снимает его. Восстанавливает на 1 ману меньше."),
        new(new(ItemTypeEnum.Belt, null, 21, ItemRate.Unique,
            [new(Power, 6), new(Mana, -3)], Unique: UniqueId.Midnight),
            "Полночный узел", "Если цена приёма равна остатку маны, он вернёт 3 маны. Доплата за срыв не считается."),
        new(new(ItemTypeEnum.Ring, null, 21, ItemRate.Unique,
            [new(HitDamage, 20), new(ChaosResistance, -20)], Unique: UniqueId.WindAsh),
            "Зола ветров", "Если враг погибает под шоком, остальные враги получают шок на 2 такта."),
        new(new(ItemTypeEnum.Ring, null, 14, ItemRate.Unique,
            [new(Intelligence, 4), new(MagicResistance, -15)], Unique: UniqueId.EmberRing),
            "Кольцо углей", "До реакции защита продлевает поджоги врагов на такт, максимум до 5 тактов. Защита больше не даёт базовые 3 маны."),
        new(new(ItemTypeEnum.Amulet, null, 14, ItemRate.Unique,
            [new(Mana, 2), new(ChaosResistance, -15)], Unique: UniqueId.TwinFangs),
            "Парные клыки", "При ручной атаке по одной цели первую наложенную дозу яда получает и первый из остальных живых врагов. Копия длится на такт меньше."),

        Signature(Ascendancy.Berserker, UniqueId.RedOath, "Красная клятва", ItemTypeEnum.Belt,
            new(Strength, 6), new(HitDamage, 15), "Если у вас не больше половины здоровья, приём с затратой маны возвращает 2 маны."),
        Signature(Ascendancy.Guardian, UniqueId.IronEcho, "Гул бастиона", ItemTypeEnum.Weapon,
            new(Armor, 24), new(MagicResistance, 12), "Защита добавляет к отражённому урону 35% вашей брони.", WeaponItemTypeEnum.Shield),
        Signature(Ascendancy.Inquisitor, UniqueId.Unmask, "Лик дознавателя", ItemTypeEnum.Helmet,
            new(Mana, 2), new(Power, 4), "Если на цели хотя бы два разных состояния, удары пробивают блок и наносят в 1,2 раза больше урона."),
        Signature(Ascendancy.Assassin, UniqueId.DawnNeedle, "Игла рассвета", ItemTypeEnum.Weapon,
            new(Dexterity, 6), new(HitDamage, 16), "Крит по невредимой цели накладывает шок.", WeaponItemTypeEnum.OneHanded),
        Signature(Ascendancy.Raider, UniqueId.RaidSpurs, "Шпоры налётчика", ItemTypeEnum.Boots,
            new(Dexterity, 5), new(Life, 22), "Если сразу после «Удара» выбрать умение вручную, его удары ×1,45."),
        Signature(Ascendancy.Trickster, UniqueId.ThinIce, "Тонкий лёд", ItemTypeEnum.Ring,
            new(Affliction, 24), new(Mana, 2), "Когда отравленный враг получает урон от ран, вы получаете 1 ману. Мгновенный урон от оставшихся ран тоже учитывается."),
        Signature(Ascendancy.Elementalist, UniqueId.Stormglass, "Грозовое стекло", ItemTypeEnum.Amulet,
            new(Intelligence, 5), new(Life, 20), "Удары по горящей цели под шоком ×1,3."),
        Signature(Ascendancy.Necromancer, UniqueId.BoneLantern, "Костяной фонарь", ItemTypeEnum.Belt,
            new(Mana, 2), new(Affliction, 24), "Смерть врага с раной даёт барьер в 15% здоровья и 2 маны."),
        Signature(Ascendancy.Occultist, UniqueId.ToxicStar, "Звезда тления", ItemTypeEnum.Ring,
            new(Affliction, 26), new(ChaosResistance, 14), "Если удар с уроном хаосом отравляет горящую цель, он добавляет ещё одну дозу яда."),
        Signature(Ascendancy.Alchemist, UniqueId.Retort, "Ртутная реторта", ItemTypeEnum.Amulet,
            new(Intelligence, 6), new(Power, 3), "Удары по отравленной цели похищают 20% урона."),
        Signature(Ascendancy.EclipseWeaver, UniqueId.DarkOrbit, "Чёрная орбита", ItemTypeEnum.Helmet,
            new(Power, 4), new(Mana, 2), "Удар хаосом по цели под шоком возвращает 2 маны один раз за приём."),
        Signature(Ascendancy.VoidCaller, UniqueId.NullShell, "Пустой панцирь", ItemTypeEnum.Armor,
            new(Life, 26), new(ChaosResistance, 15), "Если на цели уже есть хотя бы два разных состояния, вы восстанавливаете 7% здоровья один раз за приём."),
        Signature(Ascendancy.Breaker, UniqueId.Lockpick, "Костолом", ItemTypeEnum.Weapon,
            new(Strength, 6), new(Affliction, 25), "Удары по цели с изломом открывают кровотечение.", WeaponItemTypeEnum.OneHanded),
        Signature(Ascendancy.Corsair, UniqueId.BlackSail, "Чёрный парус", ItemTypeEnum.Armor,
            new(Dexterity, 6), new(HitDamage, 15), "Крит по кровоточащей цели похищает 24% урона."),
        Signature(Ascendancy.Swashbuckler, UniqueId.TwinStep, "Двойной шаг", ItemTypeEnum.Boots,
            new(CriticalChance, 7), new(Power, 4), "Смена ручной атаки по прежней цели даёт барьер в 10% здоровья."),
        Signature(Ascendancy.Pickpocket, UniqueId.Purse, "Пустой кошель", ItemTypeEnum.Belt,
            new(Dexterity, 6), new(HitDamage, 15), "Если после оплаты приёма осталось не больше половины маны, вы восстанавливаете 7% здоровья."),
        Signature(Ascendancy.Arsonist, UniqueId.Firefly, "Рукавицы углежога", ItemTypeEnum.Gloves,
            new(Affliction, 25), new(CriticalChance, 6), "Удары по горящей цели отравляют её. Если удар уже накладывает яд, второй дозы не будет."),
        Signature(Ascendancy.Acrobat, UniqueId.RedSilk, "Алый шёлк", ItemTypeEnum.Boots,
            new(CriticalChance, 8), new(Life, 18), "Первый крит за ход возвращает 2 маны."),
        Signature(Ascendancy.Templar, UniqueId.ShieldBell, "Набат храма", ItemTypeEnum.Weapon,
            new(Life, 28), new(Intelligence, 5), "Защита лечит на 8% здоровья, если барьер уже был в начале хода.", WeaponItemTypeEnum.Shield),
        Signature(Ascendancy.Justicar, UniqueId.Censer, "Кадило суда", ItemTypeEnum.Amulet,
            new(HitDamage, 16), new(Intelligence, 5), "Удары по горящей цели под шоком похищают 25% урона."),
        Signature(Ascendancy.Cantor, UniqueId.ChoirRing, "Кольцо запевалы", ItemTypeEnum.Ring,
            new(Mana, 2), new(Life, 20), "При активной ауре умения с реакцией стоят на 2 маны меньше, минимум 1."),
        Signature(Ascendancy.Marksman, UniqueId.Longbow, "Лук слепого оракула", ItemTypeEnum.Weapon,
            new(Dexterity, 6), new(CriticalChance, 7), "Если снова выбрать ту же цель для ручной атаки по одной цели, удары пробивают блок и наносят в 1,3 раза больше урона.", WeaponItemTypeEnum.TwoHanded),
        Signature(Ascendancy.Falconer, UniqueId.Talon, "Соколиный коготь", ItemTypeEnum.Gloves,
            new(Power, 4), new(Mana, 2), "При атаке по площади все цели, кроме выбранной, получают кровотечение."),
        Signature(Ascendancy.Trapper, UniqueId.Barbs, "Колючая петля", ItemTypeEnum.Belt,
            new(Affliction, 26), new(Dexterity, 6), "Если цель кровоточит и отравлена, урон от её ран ×1,35. Бонус действует и при мгновенном нанесении оставшегося урона.")
    }.ToDictionary(prize => prize.Item.Unique);

    private static readonly Dictionary<Ascendancy, Item> ByPath = Prizes.Values
        .Where(p => p.Path != Ascendancy.None).ToDictionary(p => p.Path, p => p.Item);

    public static Item For(Ascendancy path) => ByPath[path];
    public static Item Get(UniqueId id) => Prizes[id].Item;
    internal static Ascendancy RequiredPath(UniqueId id) => Prizes[id].Path;
    internal static string Name(UniqueId id) => Prizes[id].Name;
    internal static string Effect(UniqueId id) => Prizes[id] is { Path: not Ascendancy.None } prize
        ? $"Только {Talents.Describe(prize.Path).Name}: {prize.Effect}" : Prizes[id].Effect;
}
