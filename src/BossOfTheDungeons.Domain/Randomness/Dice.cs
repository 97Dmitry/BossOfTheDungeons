namespace BossOfTheDungeons.Domain.Randomness;

// SplitMix64. Replays depend on the exact sequence, including the shuffle algorithm.
internal sealed class Dice(ulong seed)
{
    private ulong _state = seed;

    private uint NextWord()
    {
        unchecked
        {
            ulong z = _state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return (uint)((z ^ (z >> 31)) >> 32);
        }
    }

    public int Next(int maximum)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        uint bound = (uint)maximum;
        uint threshold = unchecked(0u - bound) % bound;
        uint value;
        do value = NextWord(); while (value < threshold);
        return (int)(value % bound);
    }

    public int Next(int minimum, int maximum) => minimum + Next(maximum - minimum);

    public void Shuffle<T>(T[] items)
    {
        for (int i = items.Length - 1; i > 0; i--)
        {
            int j = Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
