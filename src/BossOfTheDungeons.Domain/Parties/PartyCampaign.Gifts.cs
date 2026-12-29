namespace BossOfTheDungeons.Domain.Parties;

public sealed partial class PartyCampaign
{
    private readonly Dictionary<Item, (int Owner, int Number)> _giftIds = new(ReferenceEqualityComparer.Instance);
    private int _nextGiftId;

    private Rewards RegisterDrops(int seat, Rewards rewards)
    {
        // Unique loot can come from shared immutable templates. Every actual
        // copy needs a distinct identity even if all its properties coincide.
        var drops = rewards.Drops.Select(item => item with { }).ToImmutableArray();
        foreach (var item in drops) _giftIds.Add(item, (seat, ++_nextGiftId));
        return rewards with { Drops = drops };
    }

    public int? GiftId(int seat, int index)
    {
        if (seat < 0 || seat >= Heroes.Count) return null;
        var bag = Heroes[seat].Inventory.Bag;
        return index >= 0 && index < bag.Count && _giftIds.TryGetValue(bag[index], out var id) ? id.Number : null;
    }

    public Item? Gift(int seat, int itemId) => seat < 0 || seat >= Heroes.Count ? null :
        Heroes[seat].Inventory.Bag.FirstOrDefault(item => _giftIds.TryGetValue(item, out var id) && id.Number == itemId);

    private void RemoveUsedItems(int seat)
    {
        // Equipping removes the original from the bag. Crafting replaces it.
        // Neither unequipping later nor rolling the same affixes restores the ID.
        var remaining = Heroes[seat].Inventory.Bag.ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var (item, id) in _giftIds)
            if (id.Owner == seat && !remaining.Contains(item)) _giftIds.Remove(item);
    }

    private void TransferGift(PartyDecision.OfferGift gift)
    {
        var item = Gift(gift.Seat, gift.ItemId)!;
        var bag = Heroes[gift.Seat].Inventory.Backpack;
        bag.RemoveAt(bag.FindIndex(i => ReferenceEquals(i, item)));
        _giftIds.Remove(item);
        Heroes[gift.To].Inventory.Backpack.Add(item);
    }
}
