namespace BossOfTheDungeons.Presentation.Workshop;

// The journal count invalidates a preview on any new decision. A bag can also
// be reordered without a decision, so compare the actual instance at the index.
public readonly record struct GearSelection(int Revision, int Index, Item Item, Slot Slot)
{
    public bool IsCurrent(Campaign run, IReadOnlyList<Item> items) =>
        run.History.Count == Revision && (uint)Index < items.Count &&
        ReferenceEquals(items[Index], Item) && Inventory.Slots(Item).Contains(Slot);

    internal bool Verify(Session session, bool shopping = false)
    {
        if (IsCurrent(session.Run, shopping ? session.Run.Shop.Products : session.Hero.Inventory.Bag))
            return true;
        session.Menu.Show(shopping ? "Лавка изменилась" : "Сумка изменилась",
            new Panel { "Выберите вещь заново. Оплата отменена." });
        return false;
    }
}
