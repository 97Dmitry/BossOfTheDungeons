using BossOfTheDungeons.Dungeons;

namespace BossOfTheDungeons.Shopping;

public sealed partial class Shop
{
    private readonly HashSet<Prayer> _prayers = [];

    internal void RestockPrayers(Character hero, int depth)
    {
        _prayers.Clear();
        if (hero.Tactical && !hero.Rules.HasGoal && depth >= Prayers.UnlockDepth)
            _prayers.UnionWith(Prayers.All);
    }

    public bool Available(Prayer prayer) => _prayers.Contains(prayer);

    internal bool BuyPrayer(Character hero, Prayer prayer)
    {
        if (!hero.Alive || hero.Rules.HasGoal || !Available(prayer) || hero.Gold < Prayers.Price(prayer)) return false;
        _prayers.Remove(prayer);
        hero.Gold -= Prayers.Price(prayer);
        hero.AddPrayer(prayer, 1);
        return true;
    }
}
