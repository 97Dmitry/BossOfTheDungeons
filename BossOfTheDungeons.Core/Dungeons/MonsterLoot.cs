using static BossOfTheDungeons.Units.Ascendancy;

namespace BossOfTheDungeons.Dungeons;

public readonly record struct LootPool(ImmutableArray<Ascendancy> Paths, int PerThousand)
{
    // Equal, disjoint intervals; the rest of the roll yields no extra item.
    internal Item? At(int roll)
    {
        if (roll is < 0 or >= 1000) throw new ArgumentOutOfRangeException(nameof(roll));
        int index = roll / PerThousand;
        return index < Paths.Length ? Uniques.For(Paths[index]) : null;
    }
}

public static class MonsterLoot
{
    // Pool order is part of the replay format. Every path has one source in each group.
    private static readonly Dictionary<EnemyKind, ImmutableArray<Ascendancy>> Sources = new()
    {
        [EnemyKind.Guard] = [Guardian, Templar, Cantor],
        [EnemyKind.Hound] = [Raider, Swashbuckler, Necromancer],
        [EnemyKind.Viper] = [Trapper, Trickster, Alchemist],
        [EnemyKind.Chimera] = [Elementalist, Arsonist, Justicar],
        [EnemyKind.Revenant] = [Breaker, Inquisitor, VoidCaller],
        [EnemyKind.Oracle] = [Marksman, Assassin, Falconer],
        [EnemyKind.Leech] = [Occultist, Pickpocket, EclipseWeaver],
        [EnemyKind.Bear] = [Berserker, Acrobat, Corsair],

        [EnemyKind.Keeper] = [Guardian, Templar, Breaker, Raider, Inquisitor, Swashbuckler],
        [EnemyKind.Widow] = [Trapper, Trickster, Alchemist, Corsair, Assassin, Acrobat],
        [EnemyKind.Kiln] = [Elementalist, Arsonist, Justicar, Berserker, Falconer, Marksman],
        [EnemyKind.Ringer] = [Cantor, Necromancer, Occultist, EclipseWeaver, Pickpocket, VoidCaller],

        [EnemyKind.Smelter] = [Berserker, Guardian, Breaker, Templar, Arsonist, Raider],
        [EnemyKind.Gardener] = [Alchemist, Trapper, Trickster, Corsair, Occultist, Necromancer],
        [EnemyKind.Astronomer] = [Marksman, Falconer, Assassin, Elementalist, EclipseWeaver, Justicar],
        [EnemyKind.Namesake] = [Swashbuckler, Inquisitor, Acrobat, Pickpocket, VoidCaller, Cantor]
    };

    public static IEnumerable<EnemyKind> SourcesFor(Ascendancy path) =>
        Sources.Where(pair => pair.Value.Contains(path)).Select(pair => pair.Key);

    public static LootPool? For(Dungeon room, Enemy enemy)
    {
        if (room.Encounters != EncounterRules.Hunts || room.Depth < (enemy.Boss ? 4 : 5) ||
            !Sources.TryGetValue(enemy.Kind, out var paths)) return null;
        if (!enemy.Boss) return new(paths, enemy.Trait == Trait.None ? 6 : 12);
        return new(paths, room.Visit != null ? 70 : room.TwinGate ? 60 : 40);
    }

    internal static Rewards Include(RunRandom random, Dungeon room, Rewards prize)
    {
        if (room.Encounters != EncounterRules.Hunts) return prize;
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
