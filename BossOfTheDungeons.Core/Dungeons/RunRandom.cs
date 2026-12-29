namespace BossOfTheDungeons.Dungeons;

internal enum StreamId : byte
{
    Start = 0, Shop = 1, Passage = 2, Combat = 3, Loot = 4, Forge = 5, Twins = 6, Contract = 7, Grimoire = 8,
    AtlasRoom = 9, AtlasLoot = 10, AtlasCombat = 11, AtlasShop = 12, AtlasPage = 13,
    Hunt = 14, Aura = 15, AtlasAura = 16, MonsterLoot = 17, AtlasMonsterLoot = 18,
    Essence = 19, AtlasEssence = 20, EssenceForge = 21
}

// Each event has its own stream. Looking at a route, previewing an attack or
// reloading a save never advances a hidden generator or rerolls future drops.
internal readonly record struct RunRandom(int Seed)
{
    public Dice For(StreamId stream, int depth = 0, int step = 0)
    {
        ulong key = (ulong)(uint)Seed << 32 | (ulong)stream << 24 | (ulong)checked((byte)depth) << 16 |
            checked((ushort)step);
        return new Dice(key);
    }
}
