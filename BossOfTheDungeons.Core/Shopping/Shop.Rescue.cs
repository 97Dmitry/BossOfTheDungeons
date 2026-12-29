using BossOfTheDungeons.Dungeons;

namespace BossOfTheDungeons.Shopping;

public sealed partial class Shop
{
    public Rescue? RescueOffer { get; private set; }

    internal bool BuyRescue(Character hero, Rescue item)
    {
        if (!hero.InParty || RescueOffer != item || hero.Gold < Rescues.Price(item)) return false;
        hero.Gold -= Rescues.Price(item);
        hero.AddRescue(item, 1);
        RescueOffer = null;
        return true;
    }
}
