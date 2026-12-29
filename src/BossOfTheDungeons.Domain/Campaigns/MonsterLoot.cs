using static BossOfTheDungeons.Domain.Heroes.Ascendancy;

namespace BossOfTheDungeons.Domain.Campaigns;

public readonly record struct LootPool(ImmutableArray<Item> Items, int PerThousand)
{
    // Equal, disjoint intervals; the rest of the roll yields no extra item.
    internal Item? At(int roll)
    {
        if (roll is < 0 or >= 1000) throw new ArgumentOutOfRangeException(nameof(roll));
        int index = roll / PerThousand;
        return index < Items.Length ? Items[index] : null;
    }
}

public static class MonsterLoot
{
    // Pool order is part of the replay format. Every path has one source in each group.
    private static readonly Dictionary<EnemyKind, ImmutableArray<Item>> Sources = new()
    {
        [EnemyKind.Guard] = Pool([Guardian, Templar, Cantor]),
        [EnemyKind.Hound] = Pool([Raider, Swashbuckler, Necromancer]),
        [EnemyKind.Viper] = Pool([Trapper, Trickster, Alchemist], UniqueId.TwinFangs),
        [EnemyKind.Chimera] = Pool([Elementalist, Arsonist, Justicar], UniqueId.EmberRing),
        [EnemyKind.Revenant] = Pool([Breaker, Inquisitor, VoidCaller]),
        [EnemyKind.Oracle] = Pool([Marksman, Assassin, Falconer]),
        [EnemyKind.Leech] = Pool([Occultist, Pickpocket, EclipseWeaver]),
        [EnemyKind.Bear] = Pool([Berserker, Acrobat, Corsair]),

        [EnemyKind.Keeper] = Pool([Guardian, Templar, Breaker, Raider, Inquisitor, Swashbuckler]),
        [EnemyKind.Widow] = Pool([Trapper, Trickster, Alchemist, Corsair, Assassin, Acrobat], UniqueId.TwinFangs),
        [EnemyKind.Kiln] = Pool([Elementalist, Arsonist, Justicar, Berserker, Falconer, Marksman], UniqueId.EmberRing),
        [EnemyKind.Ringer] = Pool([Cantor, Necromancer, Occultist, EclipseWeaver, Pickpocket, VoidCaller]),

        [EnemyKind.Smelter] = Pool([Berserker, Guardian, Breaker, Templar, Arsonist, Raider], UniqueId.EmberRing),
        [EnemyKind.Gardener] = Pool([Alchemist, Trapper, Trickster, Corsair, Occultist, Necromancer], UniqueId.TwinFangs),
        [EnemyKind.Astronomer] = Pool([Marksman, Falconer, Assassin, Elementalist, EclipseWeaver, Justicar]),
        [EnemyKind.Namesake] = Pool([Swashbuckler, Inquisitor, Acrobat, Pickpocket, VoidCaller, Cantor])
    };

    private static ImmutableArray<Item> Pool(Ascendancy[] paths, UniqueId extra = UniqueId.None)
    {
        ImmutableArray<Item> items = [.. paths.Select(Uniques.For)];
        return extra == UniqueId.None ? items : items.Add(Uniques.Get(extra));
    }

    public static IEnumerable<EnemyKind> SourcesFor(Ascendancy path) =>
        Sources.Where(pair => path != None && pair.Value.Any(item => item.RequiredPath == path)).Select(pair => pair.Key);

    public static LootPool? For(Dungeon room, Enemy enemy)
    {
        if (room.Visit is { Trial: true, Final: false } || room.Depth < (enemy.Boss ? 4 : 5) ||
            !Sources.TryGetValue(enemy.Kind, out var items)) return null;
        if (!enemy.Boss) return new(items, enemy.Trait == Trait.None ? 6 : 12);
        return new(items, room.Visit != null ? 70 : room.TwinGate ? 60 : 40);
    }

    internal static Rewards Include(RunRandom random, Dungeon room, Rewards prize)
    {
        var dice = room.Visit is { } visit
            ? random.For(StreamId.AtlasMonsterLoot, (int)visit.District, room.Depth - Dungeon.FinalDepth)
            : random.For(StreamId.MonsterLoot, room.Depth, (int)room.Route);
        // Draw by roster position, even for ineligible enemies. Death order is irrelevant.
        foreach (var enemy in room.Enemies)
        {
            int roll = dice.Next(1000);
            if (For(room, enemy)?.At(roll) is { } item)
                prize = prize with { Drops = prize.Drops.Add(item) };
        }
        return prize;
    }
}
