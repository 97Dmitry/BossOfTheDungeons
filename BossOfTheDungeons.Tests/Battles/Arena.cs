namespace BossOfTheDungeons.Tests.Battles;

// Small, controlled encounters for checking individual rules independently of generation.
internal static class Arena
{
    public static Character Hero(CharacterClassEnum heroClass = CharacterClassEnum.Warrior) =>
        Character.Create("Дозор", heroClass, tactical: false);

    public static Enemy Foe(EnemyKind kind = EnemyKind.Guard, int life = 500, int strength = 10,
        int step = 0, Trait trait = Trait.None) => new()
        {
            Kind = kind,
            Health = life,
            MaxHealth = life,
            Strength = strength,
            Step = step,
            Defense = default,
            Trait = trait
        };

    public static Battle Fight(Character hero, params Enemy[] enemies) =>
        Battle.Begin(hero, new Dungeon(1, Route.Shelter, [], enemies));

    public static Forecast Play(Character hero, Battle state, Command command, int seed = 17)
    {
        var forecast = new Combat(hero, state, seed).Preview(command);
        Assert.NotNull(forecast);
        return forecast;
    }

    public static void Wear(Character hero, Relic relic)
    {
        var type = relic switch
        {
            Relic.Salt => ItemTypeEnum.Gloves,
            Relic.Rod => ItemTypeEnum.Amulet,
            Relic.Furnace => ItemTypeEnum.Armor,
            Relic.Ink => ItemTypeEnum.Belt,
            _ => ItemTypeEnum.Weapon
        };
        WeaponItemTypeEnum? weapon = type != ItemTypeEnum.Weapon ? null :
            relic == Relic.Bell ? WeaponItemTypeEnum.TwoHanded : WeaponItemTypeEnum.OneHanded;
        Wear(hero, new Item(type, weapon, 1, ItemRate.Legendary, [], relic));
    }

    public static void Wear(Character hero, Item item)
    {
        hero.Inventory.Backpack.Add(item);
        Assert.True(hero.Inventory.Equip(hero.Inventory.Bag.Count - 1, hero.Inventory.PreferredSlot(item)));
    }
}
