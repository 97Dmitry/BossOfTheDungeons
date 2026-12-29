using BossOfTheDungeons.Domain.Battles.Resolution;
using BossOfTheDungeons.Domain.Randomness;

namespace BossOfTheDungeons.Tests.Battles;

// Small, controlled encounters for checking individual rules independently of generation.
internal static class Arena
{
    public static Character Hero(CharacterClassEnum heroClass = CharacterClassEnum.Warrior) =>
        Character.Create("Дозор", heroClass);

    public static Enemy Foe(EnemyKind kind = EnemyKind.Guard, int life = 500, int strength = 10,
        bool blocking = false, Trait trait = Trait.None) => new()
        {
            Kind = kind,
            Health = life,
            MaxHealth = life,
            Strength = strength,
            Blocking = blocking,
            Defense = default,
            Trait = trait
        };

    public static Battle Opening(Character hero, params Enemy[] enemies) =>
        Battle.Begin(hero, new Dungeon(1, Route.Shelter, [], enemies));

    public static Battle Fight(Character hero, params Enemy[] enemies) =>
        Opening(hero, enemies) with { HeroReadiness = Initiative.Threshold };

    public static Forecast Preview(Character hero, Battle state, Command command, int seed = 17)
    {
        var forecast = new Combat(hero, state, seed).Preview(command);
        Assert.NotNull(forecast);
        return forecast;
    }

    // Isolate a specific legal enemy choice on the initiative clock.
    public static Forecast Face(Character hero, Battle state, Command command, params Move[] responses)
    {
        var action = Preview(hero, state, command);
        var next = action.Next;
        for (int i = 0; i < responses.Length; i++)
            next.Enemies[i].Readiness = Math.Max(next.Enemies[i].Readiness, Initiative.Threshold / 3);
        var random = new RunRandom(17);
        var resolver = new TurnResolver(hero, hero.Stats(), next,
            random.BattleEvent(StreamId.HeroAction, next.Room.Depth, 0, state.HeroActions));
        var elapsed = resolver.Advance(random, (battle, i, _) =>
            EnemyAction.Legal(hero, battle, i).Single(a => a.Kind == responses[i]));
        return new Forecast(elapsed.Next, [.. action.Events, .. elapsed.Events]);
    }

    public static Forecast Play(Character hero, Battle state, Command command, int seed = 17)
    {
        var forecast = new Combat(hero, state, seed).Commit(command);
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
