namespace BossOfTheDungeons.Tests.Progression;

internal static class ForgeItems
{
    internal static readonly Item Blade = new(ItemTypeEnum.Weapon, WeaponItemTypeEnum.OneHanded, 15, ItemRate.Rare,
        [new(ItemPropertyType.AddedFire, 9, 1), new(ItemPropertyType.Armor, 14, 3), new(ItemPropertyType.Mana, 1, 4)]);
    internal static readonly Item Ring = new(ItemTypeEnum.Ring, null, 24, ItemRate.Rare,
        [new(ItemPropertyType.Power, 5, 1, true), new(ItemPropertyType.FireDamage, 46, 1),
            new(ItemPropertyType.Dexterity, 4, 3)], Sigil: Sigil.Marrow);
}
