namespace BossOfTheDungeons.Dungeons;

public sealed record Rewards(int Gold, int Experience, int Shards, int HealPercent, ImmutableArray<Item> Drops)
{
    public ImmutableArray<SkillId> Trophies { get; init; } = [];

    internal static ImmutableArray<SkillId> GuardianPages(RunRandom random, Dungeon room, IReadOnlySet<SkillId> known)
    {
        var drops = new List<SkillId>();
        foreach (var guardian in room.Enemies.Where(enemy => enemy.Boss))
        {
            var dice = random.For(StreamId.Grimoire, room.Depth, (int)guardian.Kind);
            if (Grimoire.Roll(guardian.Kind, known, dice) is { } skill) drops.Add(skill);
        }
        return [.. drops];
    }

    // In the Atlas the entire stake is known before entry, including the exact item.
    public static (int Gold, int Experience, int Shards, int HealPercent) Guaranteed(Dungeon room)
    {
        if (room.Visit is { Prize: var prize })
            return (prize.Gold, prize.Experience, prize.Shards, prize.HealPercent);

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
        if (room.Visit is { Prize: var prize }) return prize;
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
        if (room.Hunt != null) drops = drops.Add(room.Hunt.Prize);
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
