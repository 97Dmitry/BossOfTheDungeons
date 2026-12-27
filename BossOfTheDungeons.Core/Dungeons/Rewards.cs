namespace BossOfTheDungeons.Dungeons;

public sealed record Rewards(int Gold, int Experience, int Shards, int HealPercent, ImmutableArray<Item> Drops)
{
    internal static Rewards Roll(Dice random, Dungeon room)
    {
        int level = room.Depth;
        int gold = 13 + level * 2;
        int xp = 42 + level * 7;
        Item Drop(ItemRate? rate = null) => ItemGenerator.Generate(random, level, rate);
        return room.Route switch
        {
            Route.Shelter => new(gold, xp, 0, 40, [Drop()]),
            Route.Treasury => new(gold * 3 / 2, xp * 5 / 4, 0, 15, [Drop(), Drop()]),
            Route.Altar => new(gold, xp * 3 / 2, 3, 15,
                [Drop(random.Next(5) == 0 ? ItemRate.Legendary : ItemRate.Rare)]),
            Route.Boss => new(gold * 2, xp * 2, 4, 100, [Drop(ItemRate.Legendary), Drop(ItemRate.Rare)]),
            _ => throw new ArgumentOutOfRangeException(nameof(room))
        };
    }

    internal void Grant(Character hero)
    {
        hero.Gold += Gold;
        hero.Shards += Shards;
        hero.Inventory.Backpack.AddRange(Drops);
        hero.GainExperience(Experience);
        int max = hero.Stats().Life;
        hero.ChangeHealth(max * HealPercent / 100, max);
        if (HealPercent == 100)
        {
            hero.Flasks = Character.MaxFlasks;
            hero.KillsToCharge = 3;
        }
    }
}
