using static BossOfTheDungeons.Domain.Abilities.DamageType;

namespace BossOfTheDungeons.Domain.Abilities;

public readonly record struct DamageParts(int Physical, int Magic, int Chaos, int Fire, int Holy)
{
    public static readonly ImmutableArray<DamageType> Types =
        [PhysicalDamage, MagicalDamage, FireDamage, HolyDamage, ChaosDamage];

    public int Total => Physical + Magic + Chaos + Fire + Holy;
    public int this[DamageType type] => type switch
    {
        PhysicalDamage => Physical,
        MagicalDamage => Magic,
        ChaosDamage => Chaos,
        FireDamage => Fire,
        HolyDamage => Holy,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    // Keep the original attribute scaling. Each source receives the sum of bonuses
    // along its conversion path; group by final type before rounding or mitigation.
    internal static DamageParts Build(HeroStats stats, DamageType source, double scale, bool ignite, bool magicToFire,
        bool convertFire, double fireMultiplier)
    {
        int Raw(DamageType type) => stats.Added[type] + (source == type ? stats.BaseDamage(type) : 0);
        var bonus = stats.Increased;
        int chaos = convertFire ? bonus.Chaos : 0;
        int fireBonus = bonus.Fire + chaos;
        double physical = Raw(PhysicalDamage) * (100 + bonus.Physical + (ignite ? fireBonus : 0));
        double magic = Raw(MagicalDamage) * (100 + bonus.Magic + (magicToFire ? fireBonus : 0));
        double fire = (Raw(FireDamage) * (100 + fireBonus) + (ignite ? physical : 0)
            + (magicToFire ? magic : 0)) * fireMultiplier;
        int Part(double amount) => amount > 0 ? DamageCalculation.Round(amount * scale / 100) : 0;
        return new(
            ignite ? 0 : Part(physical),
            magicToFire ? 0 : Part(magic),
            Part(Raw(ChaosDamage) * (100 + bonus.Chaos) + (convertFire ? fire : 0)),
            convertFire ? 0 : Part(fire),
            Part(Raw(HolyDamage) * (100 + bonus.Holy)));
    }
}
