using BossOfTheDungeons.Dungeons;

namespace BossOfTheDungeons.Units;

public sealed partial class Character
{
    private readonly int[] _prayers = new int[Prayers.All.Length + 1];

    public int Count(Prayer prayer) => Prayers.All.Contains(prayer) ? _prayers[(int)prayer] : 0;
    internal void AddPrayer(Prayer prayer, int amount) => _prayers[(int)prayer] += amount;
    internal void RestoreLife(decimal fraction) => LifeFraction = fraction;
}
