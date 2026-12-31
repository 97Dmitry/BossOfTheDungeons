namespace BossOfTheDungeons.Domain.Randomness;

internal enum StreamId : byte
{
    Start = 0, Shop = 1, Passage = 2, Loot = 4, Forge = 5, Twins = 6, Contract = 7, Grimoire = 8,
    AtlasRoom = 9, AtlasLoot = 10, AtlasShop = 12, AtlasPage = 13,
    Hunt = 14, Aura = 15, AtlasAura = 16, MonsterLoot = 17, AtlasMonsterLoot = 18,
    Essence = 19, AtlasEssence = 20, EssenceForge = 21, Initiative = 22, Tactics = 23, HeroAction = 24,
    RescueShop = 25, AtlasRescueShop = 26, Rescue = 27, AtlasRescue = 28, Watch = 29, Cache = 30,
    Traveller = 31
}

// Each event has its own stream. Looking at a route, previewing an attack or
// reloading a save never advances a hidden generator or rerolls future drops.
internal readonly record struct RunRandom(int Seed)
{
    // Party members get independent shops and reward streams. Encounter
    // generation and combat continue to use the unmodified expedition seed.
    public RunRandom ForSeat(int seat) => new(unchecked(Seed ^ (int)(0x9E3779B9U * (uint)(seat + 1))));

    // A personal action or tie group is not an Atlas round. Mix each coordinate
    // independently so that neither deep encounters nor long fights wrap at 256.
    public Dice BattleEvent(StreamId stream, int encounter, int positionOrTime, int ordinal)
    {
        ulong key = (uint)Seed;
        foreach (int value in (ReadOnlySpan<int>)[(int)stream, encounter, positionOrTime, ordinal])
            key = unchecked((key ^ (uint)value) * 0x9E3779B97F4A7C15UL);
        return new Dice(key);
    }

    public Dice For(StreamId stream, int depth = 0, int step = 0)
    {
        ulong key = (ulong)(uint)Seed << 32 | (ulong)stream << 24 | (ulong)checked((byte)depth) << 16 |
            checked((ushort)step);
        return new Dice(key);
    }
}
