using BossOfTheDungeons.Dungeons;

namespace BossOfTheDungeons.Shopping;

public sealed partial class Shop
{
    public const int SkillPrice = 30;
    private readonly List<Item> _products = [];
    public IReadOnlyList<Item> Products { get; }

    internal Shop() => Products = _products.AsReadOnly();

    internal void Refresh(Dice random, int level, bool tactical = false, Dice? rescue = null)
    {
        RescueOffer = rescue == null ? null : Rescues.ShopOffer(rescue);
        _products.Clear();
        _products.Add(ItemGenerator.Generate(random, level, ItemRate.Magical, ItemTypeEnum.Weapon, tactical));
        _products.Add(ItemGenerator.Generate(random, level, ItemRate.Magical, ItemTypeEnum.Armor, tactical));
        for (int i = 0; i < 4; i++) _products.Add(ItemGenerator.Generate(random, level, tactical: tactical));
    }

    internal bool Buy(Character hero, int index)
    {
        if (index < 0 || index >= Products.Count || hero.Gold < Products[index].Price) return false;
        var item = Products[index];
        hero.Gold -= item.Price;
        hero.Inventory.Backpack.Add(item);
        _products.RemoveAt(index);
        return true;
    }

    internal static bool BuySkill(Character hero, SkillId id)
    {
        if (hero.Gold < SkillPrice || hero.Knows(id) || !Skill.OrdinaryFor(hero).Contains(id)) return false;
        hero.Study(id);
        hero.Gold -= SkillPrice;
        return true;
    }

    internal static bool Trade(Character hero, int index, bool salvage)
    {
        var bag = hero.Inventory.Backpack;
        if (index < 0 || index >= bag.Count) return false;
        if (salvage) hero.Shards += bag[index].Salvage;
        else hero.Gold += bag[index].SellPrice;
        bag.RemoveAt(index);
        return true;
    }
}
