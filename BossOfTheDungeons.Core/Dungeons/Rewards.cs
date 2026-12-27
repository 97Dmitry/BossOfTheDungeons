namespace BossOfTheDungeons.Dungeons;

public sealed record Rewards(int Gold, int Experience, int Shards, int HealPercent, ImmutableArray<Item> Drops)
{
    public ImmutableArray<SkillId> Trophies { get; init; } = [];

    // Scouting only needs fixed amounts. Item rolls stay on the victory path.
    public static (int Gold, int Experience, int Shards, int HealPercent) Guaranteed(Dungeon room)
    {
        int gold = 13 + room.Depth * 2;
        int xp = 42 + room.Depth * 7;
        return room.Route switch
        {
            Route.Shelter => (gold, xp, 0, 40),
            Route.Treasury => (gold * 3 / 2, xp * 5 / 4, 0, 15),
            Route.Altar => (gold, xp * 3 / 2, 3, 15),
            Route.Boss => (gold * 2, xp * 2, 4, 100),
            _ => throw new ArgumentOutOfRangeException(nameof(room))
        };
    }

    internal static Rewards Roll(Dice random, Dungeon room)
    {
        var (gold, xp, shards, heal) = Guaranteed(room);
        Item Drop(ItemRate? rate = null) => ItemGenerator.Generate(random, room.Depth, rate);
        ImmutableArray<Item> drops = room.Route switch
        {
            Route.Shelter => [Drop()],
            Route.Treasury => [Drop(), Drop()],
            Route.Altar => [Drop(random.Next(5) == 0 ? ItemRate.Legendary : ItemRate.Rare)],
            Route.Boss => [Drop(ItemRate.Legendary), Drop(ItemRate.Rare)],
            _ => throw new ArgumentOutOfRangeException(nameof(room))
        };
        return new Rewards(gold, xp, shards, heal, drops);
    }

    internal void Grant(Character hero)
    {
        hero.Gold += Gold;
        hero.Shards += Shards;
        hero.Inventory.Backpack.AddRange(Drops);
        foreach (var skill in Trophies) hero.Study(skill);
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
