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
            "Если вы защититесь от «Тисков» или «Молота», Ключник получит излом на 2 такта.",
            Status.Fracture),
        [EnemyKind.Widow] = new("Вдова моста", 95, new(8, 0, 30),
            [Poison, Poison, Feed, Siphon], [Poison, Feed, Shock, Feed],
            "Каждая доза яда на вас усиливает «Укус». Если вы отравлены, «Укус» лечит Вдову на половину потерянной вами жизни. Снимите яд флягой.",
            Status.Poison),
        [EnemyKind.Kiln] = new("Горн без сна", 105, new(20, 35, 5),
            [Burn, Flare, Block, Shock], [Shock, Burn, Flare, Flare],
            "Поджог на Горне усиливает его удары на 40%. Поджог на вас удваивает силу «Вспышки».",
            Status.Burn),
        [EnemyKind.Ringer] = new("Звонарь пустоты", 125, new(28, 18, 18),
            [Shock, Fracture, Toll, Poison, Block], [Toll, Siphon, Burn, Shock, Toll],
            "Звонарь запоминает основной тип урона вашего последнего приёма. Удары этого типа наносят ему вдвое меньше урона. Защита сбрасывает резонанс. Каждое состояние на вас усиливает «Набат».",
            Status.Shock),
        [EnemyKind.Cinderling] = new("Угольник", 110, new(20, 25, 0), [Burn, Fracture, Flare, Block]),
        [EnemyKind.Briar] = new("Терновник", 105, new(8, 8, 28), [Poison, Bleed, Feed, Poison]),
        [EnemyKind.Wisp] = new("Блуждающая звезда", 92, new(4, 32, 16), [Shock, Siphon, Toll, Block]),
        [EnemyKind.Smelter] = new("Медный литейщик", 108, new(32, 22, 0),
            [Burn, Cast, Fracture, Block, Cast], [Cast, Burn, Fracture, Cast],
            "Поджог и излом на вас усиливают «Отливку». Если вы защититесь от неё, Литейщик загорится на 3 такта."),
        [EnemyKind.Gardener] = new("Садовница", 98, new(8, 0, 32),
            [Poison, Bleed, Bloom, Block], [Bloom, Poison, Poison, Bloom],
            "Каждая доза яда на вас усиливает «Цветение». Если вы отравлены, Садовница восстанавливает половину жизни, которую вы потеряли от «Цветения»."),
        [EnemyKind.Astronomer] = new("Звездочёт", 100, new(16, 26, 16),
            [Shock, Eclipse, Siphon, Block], [Eclipse, Siphon, Shock, Eclipse],
            "«Затмение» отнимает до 3 маны. Если на вас шок, приём бьёт вдвое сильнее. Защита предотвращает потерю маны."),
        [EnemyKind.Namesake] = new("Именник", 100, new(28, 20, 20),
            [Burn, Poison, Oblivion, Block, Siphon], [Oblivion, Fracture, Shock, Oblivion, Bleed],
            "Чем больше разных состояний на вас, тем сильнее «Забвение». Защититесь или сорвите приём, чтобы не потерять весь заряд шкалы класса."),
        [EnemyKind.Bran] = new("Бран, литой судья", 142, new(28, 0, 6),
            [Fracture, Sentence, Block, Strike], Warning: "Излом на Бране вдвое ослабляет «Приговор»."),
        [EnemyKind.Iva] = new("Ива, белая жрица", 110, new(6, 12, 20),
            [Poison, Exile, Siphon, Strike], Warning: "Пока Ива под шоком, «Отлучение» вдвое слабее."),
        [EnemyKind.Roy] = new("Рой, стеклянный ловчий", 117, new(8, 20, 0),
            [Bleed, GlassHail, Strike, Block], Warning: "Пока Рой истекает кровью, «Град стекла» вдвое слабее."),
        [EnemyKind.Tollkeeper] = new("Сборщик долгов", 100, new(18, 12, 8),
            [Bleed, Collect, Strike, Block], [Shock, Bleed, Collect, Strike],
            "«Взыскание» отнимает до 2 маны и бьёт сильнее при кровотечении. Защититесь, чтобы сохранить ману и наложить шок на Сборщика на 3 такта.")
    };

    public static EnemyType Get(EnemyKind kind) => Types[kind];

    public static Node Aura(Catalyst catalyst) => catalyst switch
    {
        Catalyst.Bulwark => new("Оплот", "Враги получают на 35% меньше физического урона от ударов. Ауру можно обойти изломом или пробитием защиты."),
        Catalyst.Purifier => new("Чистильщик", "После урона от ран снимает раны со всех врагов. Наложите шок на носителя ауры или убейте его."),
        Catalyst.Veil => new("Завеса", "Удары по площади на 40% слабее по всем врагам, кроме основной цели. Цельтесь в носителя ауры."),
        _ => throw new ArgumentOutOfRangeException(nameof(catalyst))
    };

    public static Node TraitInfo(Trait trait) => trait switch
    {
        Trait.Plated => new("Бронированный", "+40 к броне."),
        Trait.Vampiric => new("Кровопийца", "После удара лечится на половину потерянной вами жизни."),
        Trait.Insulated => new("Укрытый", "+20 п. п. к сопротивлениям магии и хаосу."),
        Trait.Savage => new("Свирепый", "+20% силы атак."),
        _ => new("", "")
    };
}
