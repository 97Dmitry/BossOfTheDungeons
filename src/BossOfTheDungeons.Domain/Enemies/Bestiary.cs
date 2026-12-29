using static BossOfTheDungeons.Domain.Enemies.Move;

namespace BossOfTheDungeons.Domain.Enemies;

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
            "Вдвое ослабляет часть удара, совпавшую с основным типом предыдущего приёма. Защита сбивает резонанс. Каждое состояние на вас усиливает Набат.",
            Status.Shock),
        [EnemyKind.Cinderling] = new("Угольник", 110, new(20, 25, 0), [Burn, Fracture, Flare, Block]),
        [EnemyKind.Briar] = new("Терновник", 105, new(8, 8, 28), [Poison, Bleed, Feed, Poison]),
        [EnemyKind.Wisp] = new("Блуждающая звезда", 92, new(4, 32, 16), [Shock, Siphon, Toll, Block]),
        [EnemyKind.Smelter] = new("Медный литейщик", 108, new(32, 22, 0),
            [Burn, Cast, Fracture, Block, Cast], [Cast, Burn, Fracture, Cast],
            "Отливка сильнее при поджоге и изломе. При защите от Отливки сам литейщик загорается на 3 хода."),
        [EnemyKind.Gardener] = new("Садовница", 98, new(8, 0, 32),
            [Poison, Bleed, Bloom, Block], [Bloom, Poison, Poison, Bloom],
            "Цветение бьёт сильнее за каждую дозу яда и лечит Садовницу на половину потерянной вами жизни, если вы отравлены."),
        [EnemyKind.Astronomer] = new("Звездочёт", 100, new(16, 26, 16),
            [Shock, Eclipse, Siphon, Block], [Eclipse, Siphon, Shock, Eclipse],
            "Затмение при шоке вдвое сильнее и сжигает до 3 маны. Защита предотвращает потерю маны."),
        [EnemyKind.Namesake] = new("Именник", 100, new(28, 20, 20),
            [Burn, Poison, Oblivion, Block, Siphon], [Oblivion, Fracture, Shock, Oblivion, Bleed],
            "Забвение усиливается за каждый вид состояния на вас. Без защиты или срыва оно сбрасывает накопленную шкалу класса."),
        [EnemyKind.Bran] = new("Бран, литой судья", 142, new(28, 0, 6),
            [Fracture, Sentence, Block, Strike], Warning: "Приговор вдвое слабее, если при ответе на Бране есть излом."),
        [EnemyKind.Iva] = new("Ива, белая жрица", 110, new(6, 12, 20),
            [Poison, Exile, Siphon, Strike], Warning: "Отлучение вдвое слабее, если при ответе Ива под шоком."),
        [EnemyKind.Roy] = new("Рой, стеклянный ловчий", 117, new(8, 20, 0),
            [Bleed, GlassHail, Strike, Block], Warning: "Град стекла вдвое слабее, если при ответе Рой истекает кровью.")
    };

    public static EnemyType Get(EnemyKind kind) => Types[kind];

    public static Node Aura(Catalyst catalyst) => catalyst switch
    {
        Catalyst.Bulwark => new("Оплот", "Физические удары по отряду −35%. Излом или пробитие защиты обходят ауру."),
        Catalyst.Purifier => new("Чистильщик", "После тика снимает раны отряда. Наложите шок на носителя или убейте его."),
        Catalyst.Veil => new("Завеса", "Удары по площади по остальным врагам −40%. Выберите носителя основной целью."),
        _ => throw new ArgumentOutOfRangeException(nameof(catalyst))
    };

    public static Node TraitInfo(Trait trait) => trait switch
    {
        Trait.Plated => new("Бронированный", "+40 к броне."),
        Trait.Vampiric => new("Кровопийца", "Лечится на половину потерянного вами здоровья от ударов."),
        Trait.Insulated => new("Укрытый", "+20% защиты от магии и хаоса."),
        Trait.Savage => new("Свирепый", "+20% силы атак."),
        _ => new("", "")
    };
}
