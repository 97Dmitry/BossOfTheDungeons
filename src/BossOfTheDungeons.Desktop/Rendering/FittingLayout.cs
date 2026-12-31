using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Domain.Heroes;
using Microsoft.Xna.Framework;

namespace BossOfTheDungeons.Desktop.Rendering;

// Keep all hit regions in stage coordinates so a drag can cross a resize.
internal static class FittingLayout
{
    public static Rectangle Previous => new(710, 633, 105, 54);
    public static Rectangle Next => new(1279, 633, 115, 54);
    public static Rectangle Body => new(907, 76, 290, 274);
    public static readonly Slot[] Left = [Slot.Helmet, Slot.Armor, Slot.Gloves, Slot.Weapon1, Slot.Ring1];
    public static readonly Slot[] Right = [Slot.Amulet, Slot.Belt, Slot.Boots, Slot.Weapon2, Slot.Ring2];

    public static Rectangle Box(bool right, int row) => new(right ? 1201 : 700, 78 + 55 * row, 203, 51);

    public static Slot? Destination(Fitting fit, Point point)
    {
        bool right = point.X >= Body.Center.X;
        var available = Inventory.Slots(fit.Item);
        if (Body.Contains(point))
            return available.Length == 1 ? available[0] : available[right ? 1 : 0];
        var slots = right ? Right : Left;
        for (int i = 0; i < slots.Length; i++)
            if (Box(right, i).Contains(point) && available.Contains(slots[i])) return slots[i];
        return null;
    }
}
