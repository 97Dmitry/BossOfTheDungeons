using static BossOfTheDungeons.Skills.Enums.DamageType;

namespace BossOfTheDungeons.Units;

public readonly record struct Intent(string Name, DamageType Type, int Power, Status? Effect = null)
{
    public static Intent Read(Enemy enemy, Effects wounds)
    {
        double power = enemy.Strength * (enemy.Enraged ? 1.25 : 1) * (enemy.Stoked ? 1.4 : 1);
        int Scale(double factor) => DamageCalculation.Round(power * factor);
        return enemy.Intent switch
        {
            Move.Strike => new("Удар", PhysicalDamage, Scale(1)),
            Move.Slam => new("Молот", PhysicalDamage, Scale(2.35)),
            Move.Bleed => new("Рваная рана", PhysicalDamage, Scale(.85), Status.Bleed),
            Move.Fracture => new("Раскол", PhysicalDamage, Scale(.85), Status.Fracture),
            Move.Burn => new("Огонь", MagicalDamage, Scale(.8), Status.Burn),
            Move.Shock => new("Разряд", MagicalDamage, Scale(.8), Status.Shock),
            Move.Poison => new("Жало", ChaosDamage, Scale(.7), Status.Poison),
            Move.Siphon => new("Сглаз −2 фок.", ChaosDamage, Scale(.9)),
            Move.Block => new("Блок 65%", PhysicalDamage, 0),
            Move.Crush => new("Тиски", PhysicalDamage, Scale(wounds.Has(Status.Fracture) ? 2.5 : 1.4)),
            Move.Feed => new("Укус", ChaosDamage, Scale(1.2 + .55 * wounds.Active.Count(e => e.Kind == Status.Poison))),
            Move.Flare => new("Вспышка", MagicalDamage, Scale(wounds.Has(Status.Burn) ? 2.6 : 1.3)),
            Move.Toll => new("Набат", ChaosDamage, Scale(1.35 + .38 * wounds.Active.Count)),
            _ => throw new ArgumentOutOfRangeException(nameof(enemy))
        };
    }

    public int Damage(Defense defense, Effects wounds, bool guard = false)
    {
        var damage = DamageCalculation.Dealt(Power, Type, defense, wounds);
        return guard && damage > 0 ? DamageCalculation.Round(damage * .25) : damage;
    }
}
