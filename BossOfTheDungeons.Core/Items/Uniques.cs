using static BossOfTheDungeons.Items.Enums.ItemPropertyType;

namespace BossOfTheDungeons.Items;

// Each prize carries one bit. The combined mask belongs to the evaluated loadout.
[Flags]
public enum UniqueId
{
    None = 0, Reprisal = 1, AshSeal = 2, Spindle = 4, Reaper = 8, Midnight = 16, WindAsh = 32
}

public static class Uniques
{
    private sealed record Prize(Item Item, string Name, string Effect);

    // Immutable, level-independent rolls. Looking at an altar consumes no loot rolls.
    private static readonly Dictionary<UniqueId, Prize> Prizes = new Prize[]
    {
        new(new(ItemTypeEnum.Weapon, WeaponItemTypeEnum.Shield, 9, ItemRate.Unique,
            [new(Life, 22), new(HitDamage, -15)], Unique: UniqueId.Reprisal),
            "Щит отплаты", "При защите атакующие получают шок на 2 хода."),
        new(new(ItemTypeEnum.Amulet, null, 9, ItemRate.Unique,
            [new(Intelligence, 5), new(MagicResistance, -18)], Unique: UniqueId.AshSeal),
            "Печать пепла", "Весь ваш огонь наносит урон хаосом: Огненный шар, Горнило, Прижигание, Огниво и любые поджоги."),
        new(new(ItemTypeEnum.Gloves, null, 9, ItemRate.Unique,
            [new(CriticalChance, 6), new(Affliction, -25)], Unique: UniqueId.Spindle),
            "Веретено охоты", "Попадание по невредимой цели открывает кровотечение и накладывает излом."),
        new(new(ItemTypeEnum.Weapon, WeaponItemTypeEnum.TwoHanded, 21, ItemRate.Unique,
            [new(Affliction, 35), new(Strength, 6)], Unique: UniqueId.Reaper),
            "Секира жнеца", "Удар собирает весь остаток прежнего кровотечения. Восстанавливает на 1 ману меньше."),
        new(new(ItemTypeEnum.Belt, null, 21, ItemRate.Unique,
            [new(Power, 6), new(Mana, -3)], Unique: UniqueId.Midnight),
            "Полночный узел", "Приём, потративший последнюю ману, возвращает 3 маны. Доплата за срыв не считается."),
        new(new(ItemTypeEnum.Ring, null, 21, ItemRate.Unique,
            [new(HitDamage, 20), new(ChaosResistance, -20)], Unique: UniqueId.WindAsh),
            "Зола ветров", "Смерть под шоком накладывает шок на остальных врагов на 2 хода.")
    }.ToDictionary(prize => prize.Item.Unique);

    public static Item Get(UniqueId id) => Prizes[id].Item;
    internal static string Name(UniqueId id) => Prizes[id].Name;
    internal static string Effect(UniqueId id) => Prizes[id].Effect;
}
