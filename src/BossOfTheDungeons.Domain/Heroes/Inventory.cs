namespace BossOfTheDungeons.Domain.Heroes;

public enum Slot { Helmet, Gloves, Boots, Armor, Belt, Ring1, Ring2, Amulet, Weapon1, Weapon2 }

public sealed class Inventory
{
    internal List<Item> Backpack { get; } = [];
    private readonly Dictionary<Slot, Item> _gear = [];
    public IReadOnlyList<Item> Bag { get; }
    public IReadOnlyDictionary<Slot, Item> Equipped { get; }

    internal Inventory()
    {
        Bag = Backpack.AsReadOnly();
        Equipped = new ReadOnlyDictionary<Slot, Item>(_gear);
    }

    public static Slot[] Slots(Item item) => item.Type switch
    {
        ItemTypeEnum.Helmet => [Slot.Helmet],
        ItemTypeEnum.Gloves => [Slot.Gloves],
        ItemTypeEnum.Boots => [Slot.Boots],
        ItemTypeEnum.Armor => [Slot.Armor],
        ItemTypeEnum.Belt => [Slot.Belt],
        ItemTypeEnum.Ring => [Slot.Ring1, Slot.Ring2],
        ItemTypeEnum.Amulet => [Slot.Amulet],
        ItemTypeEnum.Weapon when item.Weapon == WeaponItemTypeEnum.TwoHanded => [Slot.Weapon1],
        ItemTypeEnum.Weapon when item.Weapon == WeaponItemTypeEnum.Shield => [Slot.Weapon2],
        ItemTypeEnum.Weapon => [Slot.Weapon1, Slot.Weapon2],
        _ => throw new ArgumentOutOfRangeException(nameof(item))
    };

    public Slot PreferredSlot(Item item)
    {
        var choices = Slots(item);
        return choices.FirstOrDefault(s => !Equipped.ContainsKey(s), choices[0]);
    }

    public Slot[] Displaced(Item item, Slot slot)
    {
        if (!Slots(item).Contains(slot)) throw new ArgumentException("Эту вещь нельзя надеть в выбранную ячейку.", nameof(slot));
        if (item.Weapon == WeaponItemTypeEnum.TwoHanded ||
            slot == Slot.Weapon2 && Equipped.GetValueOrDefault(Slot.Weapon1)?.Weapon == WeaponItemTypeEnum.TwoHanded)
            return [Slot.Weapon1, Slot.Weapon2];
        return [slot];
    }

    public IEnumerable<Item> Preview(Item item, Slot slot)
    {
        var removed = Displaced(item, slot);
        return Equipped.Where(p => !removed.Contains(p.Key)).Select(p => p.Value).Append(item);
    }

    internal bool Equip(int index, Slot slot)
    {
        if (index < 0 || index >= Bag.Count || !Slots(Bag[index]).Contains(slot)) return false;
        var item = Bag[index];
        var removed = Displaced(item, slot);
        Backpack.RemoveAt(index);
        foreach (var old in removed) Unequip(old);
        _gear.Add(slot, item);
        return true;
    }

    internal bool Unequip(Slot slot)
    {
        if (!_gear.Remove(slot, out var item)) return false;
        Backpack.Add(item);
        return true;
    }
}
