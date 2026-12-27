using static BossOfTheDungeons.Units.Move;

namespace BossOfTheDungeons.Units;

public static class Bestiary
{
    private static readonly Dictionary<EnemyKind, EnemyType> Types = new()
    {
        [EnemyKind.Guard] = new("Ржавый страж", 110, new(14, 0, 0), [Strike, Block, Slam]),
        [EnemyKind.Hound] = new("Костяной пёс", 88, new(3, 5, 0), [Bleed, Strike, Strike]),
        [EnemyKind.Viper] = new("Кровяная гадюка", 80, new(0, 0, 24), [Poison, Strike, Feed]),
        [EnemyKind.Chimera] = new("Огненная химера", 96, new(5, 28, 0), [Burn, Strike, Flare]),
        [EnemyKind.Revenant] = new("Латник", 120, new(24, 0, 0), [Fracture, Crush, Block]),
        [EnemyKind.Oracle] = new("Слепой оракул", 84, new(0, 20, 10), [Shock, Siphon, Burn]),
        [EnemyKind.Leech] = new("Вестник голода", 96, new(6, 8, 24), [Siphon, Poison, Toll]),
        [EnemyKind.Bear] = new("Пещерный медведь", 125, new(12, 0, 0), [Strike, Bleed, Slam, Block]),
        [EnemyKind.Keeper] = new("Ключник в цепях", 100, new(32, 0, 0),
            [Fracture, Crush, Strike, Block], [Slam, Bleed, Fracture, Crush],
            "Защита от Тисков или Молота раскалывает его броню на 2 хода. Вторая фаза начнётся с Молота.",
            Status.Fracture),
        [EnemyKind.Widow] = new("Вдова моста", 95, new(8, 0, 30),
            [Poison, Poison, Feed, Siphon], [Poison, Feed, Shock, Feed],
            "Яд усиливает Укус, а Вдова лечится на половину потерянной вами жизни. Очиститесь флягой до Укуса.",
            Status.Poison),
        [EnemyKind.Kiln] = new("Горн без сна", 105, new(20, 35, 5),
            [Burn, Flare, Block, Shock], [Shock, Burn, Flare, Flare],
            "Пока Горн горит, его удары сильнее на 40%. Пока горите вы, Вспышка бьёт вдвое сильнее.",
            Status.Burn),
        [EnemyKind.Ringer] = new("Звонарь пустоты", 125, new(28, 18, 18),
            [Shock, Fracture, Toll, Poison, Block], [Toll, Siphon, Burn, Shock, Toll],
            "Глушит половину урона ударов того же типа, что у предыдущего приёма. Защита сбивает резонанс. Каждое состояние на вас усиливает Набат.",
            Status.Shock)
    };

    public static EnemyType Get(EnemyKind kind) => Types[kind];

    public static Node TraitInfo(Trait trait) => trait switch
    {
        Trait.Plated => new("Бронированный", "+40 к броне."),
        Trait.Vampiric => new("Кровопийца", "Лечится на половину потерянного вами здоровья от ударов."),
        Trait.Insulated => new("Укрытый", "+20% защиты от магии и хаоса."),
        Trait.Savage => new("Свирепый", "+20% силы атак."),
        _ => new("", "")
    };
}
