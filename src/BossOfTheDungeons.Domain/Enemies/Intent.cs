using static BossOfTheDungeons.Domain.Abilities.DamageType;

namespace BossOfTheDungeons.Domain.Enemies;

public readonly record struct Intent(Move Kind, DamageType Type, int Power, Status? Effect = null)
{
    public string Name => NameOf(Kind);
    public static bool IsHeavy(Move move) => move is Move.Slam or Move.Crush or Move.Feed or Move.Flare or Move.Toll
        or Move.Cast or Move.Bloom or Move.Eclipse or Move.Oblivion or Move.Collect;

    // Future moves have names but no reliable damage until the preceding turns resolve.
    public static string NameOf(Move move) => move switch
    {
        Move.Strike => "Удар",
        Move.Slam => "Молот",
        Move.Bleed => "Рваная рана",
        Move.Fracture => "Раскол",
        Move.Burn => "Огонь",
        Move.Shock => "Разряд",
        Move.Poison => "Жало",
        Move.Siphon => "Сглаз −2 маны",
        Move.Block => "Блок 65%",
        Move.Crush => "Тиски",
        Move.Feed => "Укус",
        Move.Flare => "Вспышка",
        Move.Toll => "Набат",
        Move.Cast => "Отливка",
        Move.Bloom => "Цветение",
        Move.Eclipse => "Затмение",
        Move.Oblivion => "Забвение",
        Move.Sentence => "Приговор",
        Move.Exile => "Отлучение",
        Move.GlassHail => "Град стекла",
        Move.Collect => "Взыскание",
        Move.Taunt => "Провокация",
        Move.Aid => "Связь",
        Move.Restore => "Лечение союзника",
        Move.Cleanse => "Очищение союзника",
        Move.Slow => "Замедление",
        _ => throw new ArgumentOutOfRangeException(nameof(move))
    };

    internal static Intent Read(Enemy enemy, Effects wounds, Move move, double multiplier = 1)
    {
        double power = enemy.Strength * (enemy.Enraged ? 1.25 : 1) * (enemy.Stoked ? 1.4 : 1);
        int Scale(double factor) => DamageCalculation.Round(power * factor * multiplier);
        return move switch
        {
            Move.Strike => new(move, PhysicalDamage, Scale(1)),
            Move.Slam => new(move, PhysicalDamage, Scale(2.35)),
            Move.Bleed => new(move, PhysicalDamage, Scale(.85), Status.Bleed),
            Move.Fracture => new(move, PhysicalDamage, Scale(.85), Status.Fracture),
            Move.Burn => new(move, MagicalDamage, Scale(.8), Status.Burn),
            Move.Shock => new(move, MagicalDamage, Scale(.8), Status.Shock),
            Move.Poison => new(move, ChaosDamage, Scale(.7), Status.Poison),
            Move.Siphon => new(move, ChaosDamage, Scale(.9)),
            Move.Block => new(move, PhysicalDamage, 0),
            Move.Crush => new(move, PhysicalDamage, Scale(wounds.Has(Status.Fracture) ? 2.5 : 1.4)),
            Move.Feed => new(move, ChaosDamage, Scale(1.2 + .55 * wounds.Active.Count(e => e.Kind == Status.Poison))),
            Move.Flare => new(move, MagicalDamage, Scale(wounds.Has(Status.Burn) ? 2.6 : 1.3)),
            Move.Toll => new(move, ChaosDamage, Scale(1.35 + .38 * wounds.Active.Count)),
            Move.Cast => new(move, PhysicalDamage, Scale(1.35 + (wounds.Has(Status.Burn) ? .9 : 0)
                + (wounds.Has(Status.Fracture) ? .45 : 0))),
            Move.Bloom => new(move, ChaosDamage, Scale(1.25 + .7 * wounds.Active.Count(e => e.Kind == Status.Poison))),
            Move.Eclipse => new(move, MagicalDamage, Scale(wounds.Has(Status.Shock) ? 2.5 : 1.25)),
            Move.Oblivion => new(move, ChaosDamage, Scale(1.2 + .6 * wounds.Active.Select(e => e.Kind).Distinct().Count())),
            Move.Sentence => new(move, PhysicalDamage, Scale(enemy.Effects.Has(Status.Fracture) ? 1.2 : 2.4)),
            Move.Exile => new(move, ChaosDamage, Scale(enemy.Effects.Has(Status.Shock) ? 1 : 2)),
            Move.GlassHail => new(move, MagicalDamage, Scale(enemy.Effects.Has(Status.Bleed) ? 1.1 : 2.2)),
            Move.Collect => new(move, ChaosDamage, Scale(wounds.Has(Status.Bleed) ? 2.3 : 1.35)),
            _ => throw new ArgumentOutOfRangeException(nameof(enemy))
        };
    }

    public int Damage(Defense defense, Effects wounds, bool guard = false)
    {
        var damage = DamageCalculation.Dealt(Power, Type, defense, wounds);
        return guard && damage > 0 ? DamageCalculation.Round(damage * .25) : damage;
    }
}
