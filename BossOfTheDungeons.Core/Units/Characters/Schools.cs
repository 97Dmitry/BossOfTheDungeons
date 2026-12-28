namespace BossOfTheDungeons.Units;

public enum Discipline
{
    None,
    BloodOath, Rend, Feast, LastWall,
    ShieldBash, Shelter, Counter, Mirror,
    Stigma, Judgment, Verdict, Penance,
    Incision, Clarity, Execute, Bounty,
    Weave, Cycle, Paired, Slipstream,
    Lingering, Erosion, VenomBlade, Shroud,
    Kindle, Thunder, Prism, Wildfire,
    Infection, Tithe, SoulDrain, Detonation,
    Blight, BlackFlame, Torment, Void,
    Solvent, Concentrate, Distillation, Panacea,
    Starlight, AstralBody, Absence, NightSun,
    DuskHarvest, NullBlade, RendVeil, GraveTide,
    Battering, IronTeeth, Pulse, Ruins,
    Plunder, Bloodguard, Broadside, SeaWolf,
    Razor, Backstep, Clinch, Feint,
    Scrape, Reserve, Escape, Fingers,
    SmokeBlast, Torch, Oil, Gleam,
    FanKnives, Balance, Tumble, Dance,
    ShieldVow, ArmorOfLight, Providence, Reprisal,
    Chains, Inquest, Exalt, Sentence,
    Choir, Refrain, Liturgy, Harmonize,
    EagleEye, FirstBlood, Heartshot, Bolt,
    Crosswind, Kite, Swift, Hunt,
    Serration, Snare, Toxic, Net
}

public static class Schools
{
    public const int SchoolFloor = 8;
    public const int MasteryFloor = 12;
    public const int RetrainPrice = 40;

    // The first pair and the second pair are independent choices within one specialization.
    public static ImmutableArray<Discipline> For(Ascendancy path) => path switch
    {
        Ascendancy.Berserker => [Discipline.BloodOath, Discipline.Rend, Discipline.Feast, Discipline.LastWall],
        Ascendancy.Guardian => [Discipline.ShieldBash, Discipline.Shelter, Discipline.Counter, Discipline.Mirror],
        Ascendancy.Inquisitor => [Discipline.Stigma, Discipline.Judgment, Discipline.Verdict, Discipline.Penance],
        Ascendancy.Assassin => [Discipline.Incision, Discipline.Clarity, Discipline.Execute, Discipline.Bounty],
        Ascendancy.Raider => [Discipline.Weave, Discipline.Cycle, Discipline.Paired, Discipline.Slipstream],
        Ascendancy.Trickster => [Discipline.Lingering, Discipline.Erosion, Discipline.VenomBlade, Discipline.Shroud],
        Ascendancy.Elementalist => [Discipline.Kindle, Discipline.Thunder, Discipline.Prism, Discipline.Wildfire],
        Ascendancy.Necromancer => [Discipline.Infection, Discipline.Tithe, Discipline.SoulDrain, Discipline.Detonation],
        Ascendancy.Occultist => [Discipline.Blight, Discipline.BlackFlame, Discipline.Torment, Discipline.Void],
        Ascendancy.Alchemist => [Discipline.Solvent, Discipline.Concentrate, Discipline.Distillation, Discipline.Panacea],
        Ascendancy.EclipseWeaver => [Discipline.Starlight, Discipline.AstralBody, Discipline.Absence, Discipline.NightSun],
        Ascendancy.VoidCaller => [Discipline.DuskHarvest, Discipline.NullBlade, Discipline.RendVeil, Discipline.GraveTide],
        Ascendancy.Breaker => [Discipline.Battering, Discipline.IronTeeth, Discipline.Pulse, Discipline.Ruins],
        Ascendancy.Corsair => [Discipline.Plunder, Discipline.Bloodguard, Discipline.Broadside, Discipline.SeaWolf],
        Ascendancy.Swashbuckler => [Discipline.Razor, Discipline.Backstep, Discipline.Clinch, Discipline.Feint],
        Ascendancy.Pickpocket => [Discipline.Scrape, Discipline.Reserve, Discipline.Escape, Discipline.Fingers],
        Ascendancy.Arsonist => [Discipline.SmokeBlast, Discipline.Torch, Discipline.Oil, Discipline.Gleam],
        Ascendancy.Acrobat => [Discipline.FanKnives, Discipline.Balance, Discipline.Tumble, Discipline.Dance],
        Ascendancy.Templar => [Discipline.ShieldVow, Discipline.ArmorOfLight, Discipline.Providence, Discipline.Reprisal],
        Ascendancy.Justicar => [Discipline.Chains, Discipline.Inquest, Discipline.Exalt, Discipline.Sentence],
        Ascendancy.Cantor => [Discipline.Choir, Discipline.Refrain, Discipline.Liturgy, Discipline.Harmonize],
        Ascendancy.Marksman => [Discipline.EagleEye, Discipline.FirstBlood, Discipline.Heartshot, Discipline.Bolt],
        Ascendancy.Falconer => [Discipline.Crosswind, Discipline.Kite, Discipline.Swift, Discipline.Hunt],
        Ascendancy.Trapper => [Discipline.Serration, Discipline.Snare, Discipline.Toxic, Discipline.Net],
        _ => []
    };

    public static Node Describe(Discipline choice) => choice switch
    {
        Discipline.BloodOath => new("Зарок крови", "Умения с Кровавой ценой: удары ×1,35."),
        Discipline.Rend => new("Рваная рана", "Любой физический удар открывает кровотечение."),
        Discipline.Feast => new("Пир", "Удары по кровоточащей цели похищают ещё 12% урона."),
        Discipline.LastWall => new("Последний рубеж", "При жизни до 50% Удар и защита дают барьер в 12% здоровья."),

        Discipline.ShieldBash => new("Удар щитом", "Со щитом защита накладывает излом на всех на 3 хода до реакции."),
        Discipline.Shelter => new("Часовой", "Защита даёт барьер в 10% здоровья до ответа врагов."),
        Discipline.Counter => new("Расплата", "Ручная атака сразу после защиты: удары ×1,45."),
        Discipline.Mirror => new("Зеркальный щит", "30% отражённого урона переходит в барьер."),

        Discipline.Stigma => new("Стигматы", "Магические удары открывают кровотечение."),
        Discipline.Judgment => new("Суд", "Физические удары накладывают шок."),
        Discipline.Verdict => new("Приговор", "Удары по цели с двумя разными состояниями или более ×1,25."),
        Discipline.Penance => new("Покаяние", "Вернуть 2 маны за приём, если до удара на одной из целей уже есть два разных состояния."),

        Discipline.Incision => new("Надрез", "Критический удар открывает кровотечение."),
        Discipline.Clarity => new("Хладнокровие", "Первый крит хода возвращает 1 ману до оплаты реакции."),
        Discipline.Execute => new("Последний штрих", "Атаки по одной цели получают Казнь: порог 18%, для боссов 8%."),
        Discipline.Bounty => new("Чёрная метка", "Критические удары по отравленным целям ×1,3."),

        Discipline.Weave => new("Перехват", "Смена ручной атаки после первой: удары ×1,22."),
        Discipline.Cycle => new("Круговорот", "Повтор последней ручной атаки возвращает 2 маны до реакции."),
        Discipline.Paired => new("Двойное лезвие", "С двумя клинками множитель крита выше на 45 процентных пунктов."),
        Discipline.Slipstream => new("Сквозняк", "Ручная атака под Миражом даёт барьер в 10% здоровья."),

        Discipline.Lingering => new("Послевкусие", "Состояния от ударов длятся на ход дольше."),
        Discipline.Erosion => new("Разъедание", "Удары хаосом накладывают излом."),
        Discipline.VenomBlade => new("Жало клинка", "Физические удары отравляют."),
        Discipline.Shroud => new("Под покровом", "Пока есть барьер, удары ×1,2."),

        Discipline.Kindle => new("Запал", "Магические удары поджигают цель."),
        Discipline.Thunder => new("Раскат", "Удары по цели под шоком ×1,28."),
        Discipline.Prism => new("Призма", "Приём ценой от 4 маны даёт барьер в 8% здоровья один раз за применение."),
        Discipline.Wildfire => new("Пожар", "Горящая цель при гибели переносит поджог с оставшимся сроком на остальных."),

        Discipline.Infection => new("Заражение", "Критические удары отравляют."),
        Discipline.Tithe => new("Могильная дань", "Смерть врага даёт 2 маны и барьер в 15% здоровья."),
        Discipline.SoulDrain => new("Ловец душ", "Если на цели хотя бы две раны, удары похищают ещё 14% урона. Считается каждая доза яда."),
        Discipline.Detonation => new("Костяная буря", "Гибель врага: взрыв хаосом на 12% его здоровья. Складывается с Могильным звоном."),

        Discipline.Blight => new("Скверна", "Удары, открывающие кровотечение, также отравляют."),
        Discipline.BlackFlame => new("Чёрное пламя", "Удары хаосом поджигают."),
        Discipline.Torment => new("Долгая мука", "Состояния от ударов длятся на 2 хода дольше. Удары ×0,9."),
        Discipline.Void => new("Пустота", "Если после оплаты атаки осталось 0 маны, её удары ×1,3."),
        _ => Advanced(choice)
    };

    private static Node Advanced(Discipline choice) => choice switch
    {
        Discipline.Solvent => new("Растворитель", "Удар, наложивший яд, также ломает броню."),
        Discipline.Concentrate => new("Концентрат", "Сила ран от ударов хаосом ×1,35."),
        Discipline.Distillation => new("Перегонка", "Урон от ран по отравленному врагу возвращает 1 ману за цель."),
        Discipline.Panacea => new("Панацея", "Раны на врагах лечат на 12% нанесённого ими урона."),

        Discipline.Starlight => new("Звёздный след", "Во время Затмения все удары ×1,35."),
        Discipline.AstralBody => new("Астральное тело", "В начале боя +22% здоровья в виде барьера."),
        Discipline.Absence => new("Исчезновение", "Атаки по площади стоят на 1 ману меньше."),
        Discipline.NightSun => new("Ночное солнце", "Удар, наложивший шок, поджигает цель."),

        Discipline.DuskHarvest => new("Жатва сумерек", "Урон от ран по цели с двумя разными состояниями ×1,3."),
        Discipline.NullBlade => new("Клинок бездны", "Атака сразу после защиты: удары ×1,42."),
        Discipline.RendVeil => new("Разрыв завесы", "Два разных состояния на цели позволяют обойти её броню и сопротивления."),
        Discipline.GraveTide => new("Отлив", "Враг с раной при смерти взрывается хаосом на 16% своего здоровья."),

        Discipline.Battering => new("Стенобой", "Удары по блокирующим целям ×1,6."),
        Discipline.IronTeeth => new("Зубцы", "Удар по кровоточащей цели накладывает излом."),
        Discipline.Pulse => new("Сотрясение", "При защите все враги получают излом на 3 хода до реакции."),
        Discipline.Ruins => new("Руины", "Удары по цели с изломом и кровотечением ×1,35."),

        Discipline.Plunder => new("Добыча", "Каждая смерть врага возвращает 3 маны."),
        Discipline.Bloodguard => new("Кровавый выкуп", "Удары по кровоточащей цели похищают ещё 12% урона."),
        Discipline.Broadside => new("Бортовой залп", "Удары по площади ×1,22."),
        Discipline.SeaWolf => new("Морской волк", "Гибель врага восстанавливает 15% вашего здоровья."),

        Discipline.Razor => new("Бритва", "Критические физические удары ×1,4."),
        Discipline.Backstep => new("Шаг назад", "Смена ручной атаки после первой даёт барьер в 9% здоровья."),
        Discipline.Clinch => new("Клинч", "Если перед атакой жив только один враг, удары ×1,32."),
        Discipline.Feint => new("Финт", "Базовая атака возвращает ещё 2 маны до реакции."),

        Discipline.Scrape => new("Срез кошеля", "Первый крит за ход возвращает 2 маны."),
        Discipline.Reserve => new("Тайник", "Максимум маны +3."),
        Discipline.Escape => new("Побег", "Если после оплаты не осталось маны, получить барьер в 15% здоровья."),
        Discipline.Fingers => new("Ловкость рук", "Приём ценой от 4 маны получает ещё один удар. Сила каждого удара и раны ×0,7."),

        Discipline.SmokeBlast => new("Пороховой дым", "Горящий враг при смерти взрывается хаосом на 18% своего здоровья."),
        Discipline.Torch => new("Факел", "Удары по горящей цели ×1,25."),
        Discipline.Oil => new("Горючее масло", "Сила поджога ×1,5."),
        Discipline.Gleam => new("Отблеск", "Если хотя бы одна цель горит до атаки, вернуть 2 маны за приём."),

        Discipline.FanKnives => new("Веер ножей", "В атаках по площади +20 п. п. к шансу крита, если крит возможен."),
        Discipline.Balance => new("Равновесие", "Защита возвращает ещё 2 маны."),
        Discipline.Tumble => new("Кувырок", "Сразу после защиты ручная атака наносит критические удары, если крит возможен."),
        Discipline.Dance => new("Танец лезвий", "Удары реакций ×1,5."),

        Discipline.ShieldVow => new("Железный обет", "+55 брони."),
        Discipline.ArmorOfLight => new("Доспех света", "Пока есть барьер, магические удары ×1,32."),
        Discipline.Providence => new("Провидение", "Удары сразу после защиты похищают ещё 20% урона, включая реакцию на защиту."),
        Discipline.Reprisal => new("Воздаяние", "При защите отражать 55% исходной силы атак чистым уроном."),

        Discipline.Chains => new("Цепи", "Удары по цели под шоком обходят её броню и сопротивления."),
        Discipline.Inquest => new("Дознание", "Удары по цели под шоком похищают ещё 12% урона."),
        Discipline.Exalt => new("Вознесение", "Если враг горит и под шоком, удары ×1,4."),
        Discipline.Sentence => new("Приговор света", "Магические удары добивают врагов при 18% здоровья, боссов при 8%."),

        Discipline.Choir => new("Хор", "С активной аурой в начале боя +18% здоровья в виде барьера."),
        Discipline.Refrain => new("Припев", "С активной аурой состояния от ударов длятся ещё 2 хода."),
        Discipline.Liturgy => new("Литургия", "С активной аурой приём с реакцией стоит на 2 маны меньше."),
        Discipline.Harmonize => new("Созвучие", "С активной аурой защита приносит ещё 1 веру вне Обета."),

        Discipline.EagleEye => new("Орлиный глаз", "При повторном выборе цели ручные удары по ней ×1,22."),
        Discipline.FirstBlood => new("Первая кровь", "Удар по невредимой цели ×1,5."),
        Discipline.Heartshot => new("В сердце", "Критические удары в атаках по одной цели ×1,5."),
        Discipline.Bolt => new("Возврат стрелы", "При повторном выборе цели ручная атака возвращает 1 ману до реакции."),

        Discipline.Crosswind => new("Боковой ветер", "В атаках по площади удары по второстепенным целям ×1,4."),
        Discipline.Kite => new("Коршун", "Атака по площади против группы возвращает 2 маны за приём."),
        Discipline.Swift => new("Пикирование", "Выбор новой цели, включая первую, даёт ещё 1 прицел вне Засады."),
        Discipline.Hunt => new("Соколиная охота", "Гибель врага даёт барьер в 13% здоровья."),

        Discipline.Serration => new("Зазубрины", "Сила кровотечения ×1,45."),
        Discipline.Snare => new("Силки", "Удар по отравленной цели накладывает шок."),
        Discipline.Toxic => new("Жёлчь", "Сила яда ×1,45."),
        Discipline.Net => new("Тенёта", "Урон от ран по кровоточащим целям даёт барьер в 7% здоровья за цель."),
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };

    public static bool Mastery(Ascendancy path, Discipline choice) => For(path).IndexOf(choice) >= 2;

    public static Discipline Current(Character hero, Discipline choice) =>
        Mastery(hero.Path, choice) ? hero.Mastery : hero.School;

    public static int Price(Character hero, Discipline choice)
    {
        var current = Current(hero, choice);
        return current != Discipline.None && current != choice ? RetrainPrice : 0;
    }

    public static string? Blocked(Character hero, Discipline choice, int cleared)
    {
        int index = For(hero.Path).IndexOf(choice);
        if (index < 0) return "Другая специализация.";
        int required = index < 2 ? SchoolFloor : MasteryFloor;
        if (cleared < required) return $"Победите хранителя на этаже {required}.";
        if (index >= 2 && hero.School == Discipline.None) return "Сначала выберите школу.";
        if (Current(hero, choice) == choice) return "Уже изучено.";
        return hero.Gold < Price(hero, choice) ? "Не хватает золота." : null;
    }
}
