namespace BossOfTheDungeons.Domain.Equipment;

// A single named rune is engraved on an item. A loadout combines the active bits once.
[Flags]
public enum Sigil
{
    None = 0, Unarmed = 1, Anvil = 2, Twins = 4, Bastion = 8,
    Flame = 16, Cistern = 32, Marrow = 64, Chorus = 128
}

public static class Sigils
{
    public const int UnlockFloor = 8;
    public const int Cost = 4;
    public static ImmutableArray<Sigil> All { get; } =
        [Sigil.Unarmed, Sigil.Anvil, Sigil.Twins, Sigil.Bastion, Sigil.Flame, Sigil.Cistern, Sigil.Marrow, Sigil.Chorus];

    public static bool Accepts(Item item) => !item.Sealed &&
        item.Type is ItemTypeEnum.Ring or ItemTypeEnum.Amulet or ItemTypeEnum.Belt;

    public static (string Name, string Condition, string Bonus) Describe(Sigil rune) => rune switch
    {
        Sigil.Unarmed => ("Пустые руки", "Обе руки свободны", "Сила умений +10 и ещё +1 за каждый уровень. Начальный барьер на 18% здоровья."),
        Sigil.Anvil => ("Наковальня", "В руках двуручное оружие", "+18% урона ударами. Физические удары накладывают излом."),
        Sigil.Twins => ("Близнецы", "Два клинка", "+15 п. п. к шансу критического удара."),
        Sigil.Bastion => ("Крепость", "Надет щит", "+12 п. п. к сопротивлению магии. Начальный барьер на 50% брони."),
        Sigil.Flame => ("Фитиль", "В наборе есть аура", "Критические удары поджигают."),
        Sigil.Cistern => ("Колодец", "В наборе нет ауры", "+3 к запасу маны и +12% урона ударами."),
        Sigil.Marrow => ("Сердцевина", "На этой вещи закреплено свойство", "+40% к урону от состояний."),
        Sigil.Chorus => ("Хор", "Надеты два кольца", "Умения с реакцией стоят на 1 ману меньше, минимум 1."),
        _ => throw new ArgumentOutOfRangeException(nameof(rune))
    };

    internal static Sigil Active(Item[] items, Aura aura)
    {
        var active = Sigil.None;
        foreach (var item in items)
        {
            bool met = item.Sigil switch
            {
                Sigil.Unarmed => !items.Any(i => i.Type == ItemTypeEnum.Weapon),
                Sigil.Anvil => items.Any(i => i.Weapon == WeaponItemTypeEnum.TwoHanded),
                Sigil.Twins => items.Count(i => i.Weapon == WeaponItemTypeEnum.OneHanded) == 2,
                Sigil.Bastion => items.Any(i => i.Weapon == WeaponItemTypeEnum.Shield),
                Sigil.Flame => aura != Aura.None,
                Sigil.Cistern => aura == Aura.None,
                Sigil.Marrow => item.Affixes.Any(m => m.Bound),
                Sigil.Chorus => items.Count(i => i.Type == ItemTypeEnum.Ring) == 2,
                _ => false
            };
            if (met) active |= item.Sigil;
        }
        return active;
    }
}
