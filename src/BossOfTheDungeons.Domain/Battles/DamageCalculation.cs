namespace BossOfTheDungeons.Domain.Battles;

public static class DamageCalculation
{
    public static int Dealt(int raw, DamageType type, Defense defense, Effects effects,
        bool periodic = false, bool pierce = false)
    {
        if (raw <= 0) return 0;
        int armor = effects.Has(Status.Fracture) ? defense.Armor / 3 : defense.Armor;
        double reduction = pierce ? 0 : type switch
        {
            DamageType.PhysicalDamage when periodic => 0,
            DamageType.PhysicalDamage => Math.Min(.8, armor / (armor + 4.0 * raw)),
            DamageType.MagicalDamage or DamageType.FireDamage or DamageType.HolyDamage =>
                Math.Min(75, defense.Magic) / 100.0,
            DamageType.ChaosDamage => Math.Min(75, defense.Chaos) / 100.0,
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        return Round(raw * (1 - reduction) * (effects.Has(Status.Shock) ? 1.3 : 1));
    }

    public static int Round(double value) => Math.Max(1, (int)Math.Round(value, MidpointRounding.AwayFromZero));
}
