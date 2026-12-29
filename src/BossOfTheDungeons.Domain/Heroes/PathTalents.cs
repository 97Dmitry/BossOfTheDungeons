using static BossOfTheDungeons.Domain.Heroes.Discipline;

namespace BossOfTheDungeons.Domain.Heroes;

public enum Discipline
{
    None,
    BloodOath, LastWall, Rend, Feast, Bloodlust, Frenzy,
    ShieldBash, Counter, Shelter, Mirror, ThunderGuard, Discharge,
    Stigma, Penance, Judgment, Verdict, Indictment, Condemn,
    Incision, Bounty, Clarity, Execute, AmbushPoison, Retreat,
    Weave, Paired, Cycle, Slipstream, LiveWire, Relentless,
    Lingering, VenomBlade, Erosion, Shroud, FalseTrail, Siphon,
    Kindle, Prism, Thunder, Wildfire, HeatExchange, Plasma,
    Infection, SoulDrain, Tithe, Detonation, Pestilence, BoneArmor,
    Blight, Torment, BlackFlame, Void, Hex, BlackRite,
    Solvent, Distillation, Concentrate, Panacea, Reagent, Caustic,
    Starlight, NightSun, AstralBody, Absence, Afterglow, Corona,
    DuskHarvest, RendVeil, NullBlade, GraveTide, Oblivion, DarkExchange,
    Battering, Pulse, IronTeeth, Ruins, Quake, Rampart,
    Plunder, SeaWolf, Bloodguard, Broadside, Boarding, BlackFlag,
    Razor, Clinch, Backstep, Feint, Lunge, Flourish,
    Scrape, Fingers, Reserve, Escape, TaintedGold, EasyPrey,
    SmokeBlast, Gleam, Torch, Oil, Fumes, AshMantle,
    FanKnives, Dance, Balance, Tumble, Rebound, Grasp,
    ShieldVow, Reprisal, ArmorOfLight, Providence, SacredSeal, Vigil,
    Chains, Exalt, Inquest, Sentence, Penalty, Fervor,
    Choir, Liturgy, Refrain, Harmonize, FireHymn, Chord,
    EagleEye, Bolt, FirstBlood, Heartshot, WeakSpot, ThroughShot,
    Crosswind, Swift, Kite, Hunt, Talons, Roundup,
    Serration, Net, Snare, Toxic, VenomTrail, Antidote
}

public static class PathTalents
{
    public const int PointLimit = 4;
    public const int RefundPrice = 40;

    // Each adjacent pair is an independent branch: learn the root before its upgrade.
    public static ImmutableArray<Discipline> For(Ascendancy path) => path switch
    {
        Ascendancy.Berserker => [BloodOath, LastWall, Rend, Feast, Bloodlust, Frenzy],
        Ascendancy.Guardian => [ShieldBash, Counter, Shelter, Mirror, ThunderGuard, Discharge],
        Ascendancy.Inquisitor => [Stigma, Penance, Judgment, Verdict, Indictment, Condemn],
        Ascendancy.Assassin => [Incision, Bounty, Clarity, Execute, AmbushPoison, Retreat],
        Ascendancy.Raider => [Weave, Paired, Cycle, Slipstream, LiveWire, Relentless],
        Ascendancy.Trickster => [Lingering, VenomBlade, Erosion, Shroud, FalseTrail, Siphon],
        Ascendancy.Elementalist => [Kindle, Prism, Thunder, Wildfire, HeatExchange, Plasma],
        Ascendancy.Necromancer => [Infection, SoulDrain, Tithe, Detonation, Pestilence, BoneArmor],
        Ascendancy.Occultist => [Blight, Torment, BlackFlame, Discipline.Void, Hex, BlackRite],
        Ascendancy.Alchemist => [Solvent, Distillation, Concentrate, Panacea, Reagent, Caustic],
        Ascendancy.EclipseWeaver => [Starlight, NightSun, AstralBody, Absence, Afterglow, Corona],
        Ascendancy.VoidCaller => [DuskHarvest, RendVeil, NullBlade, GraveTide, Oblivion, DarkExchange],
        Ascendancy.Breaker => [Battering, Pulse, IronTeeth, Ruins, Quake, Rampart],
        Ascendancy.Corsair => [Plunder, SeaWolf, Bloodguard, Broadside, Boarding, BlackFlag],
        Ascendancy.Swashbuckler => [Razor, Clinch, Backstep, Feint, Lunge, Flourish],
        Ascendancy.Pickpocket => [Scrape, Fingers, Reserve, Escape, TaintedGold, EasyPrey],
        Ascendancy.Arsonist => [SmokeBlast, Gleam, Torch, Oil, Fumes, AshMantle],
        Ascendancy.Acrobat => [FanKnives, Dance, Balance, Tumble, Rebound, Grasp],
        Ascendancy.Templar => [ShieldVow, Reprisal, ArmorOfLight, Providence, SacredSeal, Vigil],
        Ascendancy.Justicar => [Chains, Exalt, Inquest, Sentence, Penalty, Fervor],
        Ascendancy.Cantor => [Choir, Liturgy, Refrain, Harmonize, FireHymn, Chord],
        Ascendancy.Marksman => [EagleEye, Bolt, FirstBlood, Heartshot, WeakSpot, ThroughShot],
        Ascendancy.Falconer => [Crosswind, Swift, Kite, Discipline.Hunt, Talons, Roundup],
        Ascendancy.Trapper => [Serration, Net, Snare, Toxic, VenomTrail, Antidote],
        _ => []
    };

    public static Node Describe(Discipline choice) => choice switch
    {
        Discipline.BloodOath => new("Зарок крови", "Умения с Кровавой ценой: удары ×1,35."),
        Discipline.Rend => new("Рваная рана", "Любой физический удар открывает кровотечение."),
        Discipline.Feast => new("Пир", "Удары по кровоточащей цели похищают ещё 12% урона."),
        Discipline.LastWall => new("Кровавая стена", "При жизни до 50% Удар и защита дают барьер в 12% здоровья."),
        Bloodlust => new("Жажда битвы", "Попадание по кровоточащей цели даёт 1 ярость за ход вне Натиска."),
        Frenzy => new("Неистовство", "Под Натиском удары по кровоточащим целям ×1,28."),

        Discipline.ShieldBash => new("Удар щитом", "Со щитом защита накладывает излом на всех на 3 хода до реакции."),
        Discipline.Shelter => new("Часовой", "Защита даёт барьер в 10% здоровья до ответа врагов."),
        Discipline.Counter => new("Расплата", "Ручная атака сразу после защиты: удары ×1,45."),
        Discipline.Mirror => new("Зеркальный щит", "30% отражённого урона переходит в барьер."),
        ThunderGuard => new("Громовой щит", "Защита накладывает шок на всех на 2 хода до реакции."),
        Discharge => new("Ответный разряд", "Отражение против врага под шоком сильнее на 25% исходной силы его атаки."),

        Discipline.Stigma => new("Стигматы", "Удары с магией, огнём или святым уроном открывают кровотечение."),
        Discipline.Judgment => new("Суд", "Физические удары накладывают шок."),
        Discipline.Verdict => new("Приговор", "Удары по цели с двумя разными состояниями или более ×1,25."),
        Discipline.Penance => new("Покаяние", "Вернуть 2 маны за приём, если до удара на одной из целей уже есть два разных состояния."),
        Indictment => new("Обвинение", "Удары по целям под шоком накладывают излом."),
        Condemn => new("Осуждение", "Шок вместе с изломом позволяет пробить блок цели."),

        Discipline.Incision => new("Надрез", "Критический удар открывает кровотечение."),
        Discipline.Clarity => new("Хладнокровие", "Первый крит хода возвращает 1 ману до оплаты реакции."),
        Discipline.Execute => new("Последний штрих", "Атаки по одной цели получают Казнь: порог 18%, для боссов 8%."),
        Discipline.Bounty => new("Чёрная метка", "Критические удары по отравленным целям ×1,3."),
        AmbushPoison => new("Скрытый яд", "Критический удар по невредимой цели отравляет её."),
        Retreat => new("Путь отхода", "Первый крит хода по невредимой цели даёт барьер в 10% здоровья."),

        Discipline.Weave => new("Перехват", "Смена ручной атаки после первой: удары ×1,22."),
        Discipline.Cycle => new("Круговорот", "Повтор последней ручной атаки возвращает 2 маны до реакции."),
        Discipline.Paired => new("Двойное лезвие", "С двумя клинками множитель крита выше на 45 процентных пунктов."),
        Discipline.Slipstream => new("Сквозняк", "Ручная атака под Миражом даёт барьер в 10% здоровья."),
        LiveWire => new("Разряд в ране", "В серии ударов попадания по отравленной цели накладывают шок."),
        Relentless => new("Преследование", "Второй и следующие удары серии по цели под шоком ×1,3."),

        Discipline.Lingering => new("Послевкусие", "Состояния от ударов длятся на ход дольше."),
        Discipline.Erosion => new("Разъедание", "Удары хаосом накладывают излом."),
        Discipline.VenomBlade => new("Жало клинка", "Физические удары отравляют."),
        Discipline.Shroud => new("Под покровом", "Пока есть барьер, удары ×1,2."),
        FalseTrail => new("Ложный след", "Пока есть барьер, приём против отравленной цели возвращает 1 ману."),
        Siphon => new("Кража сил", "Пока есть барьер, удары по отравленной цели похищают 10% урона."),

        Discipline.Kindle => new("Запал", "Удары с магией, огнём или святым уроном поджигают цель."),
        Discipline.Thunder => new("Раскат", "Удары по цели под шоком ×1,28."),
        Discipline.Prism => new("Призма", "Приём ценой от 4 маны даёт барьер в 8% здоровья один раз за применение."),
        Discipline.Wildfire => new("Пожар", "Горящая цель при гибели переносит поджог с оставшимся сроком на остальных."),
        HeatExchange => new("Теплообмен", "Приём по уже горящей цели возвращает 1 ману за применение."),
        Plasma => new("Плазма", "Если цель горит и под шоком, огонь и магия ударов обходят сопротивление."),

        Discipline.Infection => new("Заражение", "Критические удары отравляют."),
        Discipline.Tithe => new("Могильная дань", "Смерть врага даёт 2 маны и барьер в 15% здоровья."),
        Discipline.SoulDrain => new("Ловец душ", "Если на цели хотя бы две раны, удары похищают ещё 14% урона. Считается каждая доза яда."),
        Discipline.Detonation => new("Костяная буря", "Гибель врага: взрыв хаосом на 12% его здоровья. Складывается с Могильным звоном."),
        Pestilence => new("Моровая язва", "Удары по горящей цели отравляют её."),
        BoneArmor => new("Костяной доспех", "Приём по цели с двумя ранами даёт барьер в 7% здоровья. Дозы считаются отдельно."),

        Discipline.Blight => new("Скверна", "Удары, открывающие кровотечение, также отравляют."),
        Discipline.BlackFlame => new("Чёрное пламя", "Удары хаосом поджигают."),
        Discipline.Torment => new("Долгая мука", "Состояния от ударов длятся на 2 хода дольше. Удары ×0,9."),
        Discipline.Void => new("Пустота", "Если после оплаты атаки осталось 0 маны, её удары ×1,3."),
        Hex => new("Проклятие яда", "Удары по отравленной цели накладывают шок."),
        BlackRite => new("Чёрный обряд", "Раны врага под шоком лечат вас на 8% нанесённого ими урона."),
        _ => Advanced(choice)
    };

    private static Node Advanced(Discipline choice) => choice switch
    {
        Discipline.Solvent => new("Растворитель", "Удар, наложивший яд, также ломает броню."),
        Discipline.Concentrate => new("Концентрат", "Сила ран от ударов хаосом ×1,35."),
        Discipline.Distillation => new("Перегонка", "Урон от ран по отравленному врагу возвращает 1 ману за цель."),
        Discipline.Panacea => new("Панацея", "Раны на врагах лечат на 12% нанесённого ими урона."),
        Reagent => new("Реагент", "Удары по цели с изломом отравляют её."),
        Caustic => new("Едкая смесь", "Если цель отравлена и под изломом, урон от её ран ×1,2."),

        Discipline.Starlight => new("Звёздный след", "Во время Затмения все удары ×1,35."),
        Discipline.AstralBody => new("Астральное тело", "В начале боя +22% здоровья в виде барьера."),
        Discipline.Absence => new("Исчезновение", "Атаки по площади стоят на 1 ману меньше."),
        Discipline.NightSun => new("Ночное солнце", "Удар, наложивший шок, поджигает цель."),
        Afterglow => new("Послесвечение", "Попадание по цели под шоком даёт 1 сумрак за ход вне Затмения."),
        Corona => new("Корона затмения", "Во время Затмения приём по цели под шоком возвращает 2 маны."),

        Discipline.DuskHarvest => new("Жатва сумерек", "Урон от ран по цели с двумя разными состояниями ×1,3."),
        Discipline.NullBlade => new("Клинок бездны", "Атака сразу после защиты: удары ×1,42."),
        Discipline.RendVeil => new("Разрыв завесы", "Два разных состояния на цели позволяют обойти её броню и сопротивления."),
        Discipline.GraveTide => new("Отлив", "Враг с раной при смерти взрывается хаосом на 16% своего здоровья."),
        Oblivion => new("Пламя бездны", "Удары по отравленной цели поджигают её."),
        DarkExchange => new("Тёмный обмен", "При наличии барьера приём по цели с двумя разными состояниями возвращает 2 маны."),

        Discipline.Battering => new("Стенобой", "Удары по блокирующим целям ×1,6."),
        Discipline.IronTeeth => new("Зубцы", "Удар по кровоточащей цели накладывает излом."),
        Discipline.Pulse => new("Сотрясение", "При защите все враги получают излом на 3 хода до реакции."),
        Discipline.Ruins => new("Руины", "Удары по цели с изломом и кровотечением ×1,35."),
        Quake => new("Дрожь земли", "Физические удары по цели с изломом накладывают шок."),
        Rampart => new("Вал обломков", "Приём по цели с изломом и шоком даёт барьер в 9% здоровья."),

        Discipline.Plunder => new("Добыча", "Каждая смерть врага возвращает 3 маны."),
        Discipline.Bloodguard => new("Кровавый выкуп", "Удары по кровоточащей цели похищают ещё 12% урона."),
        Discipline.Broadside => new("Бортовой залп", "Удары по площади ×1,22."),
        Discipline.SeaWolf => new("Морской волк", "Гибель врага восстанавливает 15% вашего здоровья."),
        Boarding => new("Абордаж", "Критические удары по площади открывают кровотечение."),
        BlackFlag => new("Чёрный флаг", "Если первый крит хода пришёлся по кровоточащей цели, вернуть 2 маны."),

        Discipline.Razor => new("Бритва", "Критические физические удары ×1,4."),
        Discipline.Backstep => new("Шаг назад", "Смена ручной атаки после первой даёт барьер в 9% здоровья."),
        Discipline.Clinch => new("Клинч", "Если перед атакой жив только один враг, удары ×1,32."),
        Discipline.Feint => new("Финт", "Базовая атака возвращает ещё 2 маны до реакции."),
        Lunge => new("Обманный выпад", "Смена ручной атаки по прежней цели пробивает её блок."),
        Flourish => new("Росчерк", "Смена ручной атаки по прежней цели лечит на 7% здоровья."),

        Discipline.Scrape => new("Срез кошеля", "Первый крит за ход возвращает 2 маны."),
        Discipline.Reserve => new("Тайник", "Максимум маны +3."),
        Discipline.Escape => new("Побег", "Если после оплаты не осталось маны, получить барьер в 15% здоровья."),
        Discipline.Fingers => new("Ловкость рук", "Приём ценой от 4 маны получает ещё один удар. Сила каждого удара и раны ×0,7."),
        TaintedGold => new("Отравленная монета", "Критический удар по цели с состоянием отравляет её."),
        EasyPrey => new("Лёгкая добыча", "При запасе маны до половины после оплаты приём по отравленной цели возвращает 2 маны."),

        Discipline.SmokeBlast => new("Пороховой дым", "Горящий враг при смерти взрывается хаосом на 18% своего здоровья."),
        Discipline.Torch => new("Факел", "Удары по горящей цели ×1,25."),
        Discipline.Oil => new("Горючее масло", "Сила поджога ×1,5."),
        Discipline.Gleam => new("Отблеск", "Если хотя бы одна цель горит до атаки, вернуть 2 маны за приём."),
        Fumes => new("Ядовитый дым", "Удары по горящей цели отравляют её."),
        AshMantle => new("Пепельный плащ", "Урон от ран горящей и отравленной цели даёт барьер в 6% здоровья."),

        Discipline.FanKnives => new("Веер ножей", "В атаках по площади +20 п. п. к шансу крита, если крит возможен."),
        Discipline.Balance => new("Равновесие", "Защита возвращает ещё 2 маны."),
        Discipline.Tumble => new("Кувырок", "Сразу после защиты ручная атака наносит критические удары, если крит возможен."),
        Discipline.Dance => new("Танец лезвий", "Удары реакций ×1,5."),
        Rebound => new("Отскок", "Оплаченная реакция даёт 1 хитрость вне Подмены."),
        Grasp => new("Захват", "Пока есть барьер, удары реакций похищают 18% урона."),

        Discipline.ShieldVow => new("Железный обет", "+55 брони."),
        Discipline.ArmorOfLight => new("Доспех света", "Пока есть барьер, магическая и святая части ударов ×1,32."),
        Discipline.Providence => new("Провидение", "Удары сразу после защиты похищают ещё 20% урона, включая реакцию на защиту. В тактическом режиме также защищает от провокации."),
        Discipline.Reprisal => new("Воздаяние", "При защите отражать 55% исходной силы атак чистым уроном."),
        SacredSeal => new("Святая печать", "Удары со святым уроном накладывают шок."),
        Vigil => new("Бдение", "Пока есть барьер, приём по цели под шоком возвращает 2 маны."),

        Discipline.Chains => new("Цепи", "Удары по цели под шоком обходят её броню и сопротивления."),
        Discipline.Inquest => new("Дознание", "Удары по цели под шоком похищают ещё 12% урона."),
        Discipline.Exalt => new("Вознесение", "Если враг горит и под шоком, удары ×1,4."),
        Discipline.Sentence => new("Приговор света", "Удары с магией или святым уроном добивают врагов при 18% здоровья, боссов при 8%."),
        Penalty => new("Взыскание", "Святые удары по горящей цели накладывают излом."),
        Fervor => new("Рвение", "Попадание по горящей цели даёт 1 веру за ход вне Обета."),

        Discipline.Choir => new("Хор", "С активной аурой в начале боя +18% здоровья в виде барьера."),
        Discipline.Refrain => new("Припев", "С активной аурой состояния от ударов длятся ещё 2 хода."),
        Discipline.Liturgy => new("Литургия", "С активной аурой приём с реакцией стоит на 2 маны меньше."),
        Discipline.Harmonize => new("Созвучие", "С активной аурой защита приносит ещё 1 веру вне Обета."),
        FireHymn => new("Гимн огня", "С активной аурой +4 урона огнём ко всем атакам."),
        Chord => new("Пламенный аккорд", "С активной аурой удары, сочетающие святой урон и огонь, поджигают цель."),

        Discipline.EagleEye => new("Орлиный глаз", "При повторном выборе цели ручные удары по ней ×1,22."),
        Discipline.FirstBlood => new("Первая кровь", "Удар по невредимой цели ×1,5."),
        Discipline.Heartshot => new("В сердце", "Критические удары в атаках по одной цели ×1,5."),
        Discipline.Bolt => new("Возврат стрелы", "При повторном выборе цели ручная атака возвращает 1 ману до реакции."),
        WeakSpot => new("Слабое место", "Критические удары по одной цели накладывают излом."),
        ThroughShot => new("Навылет", "Повторный выбор цели с изломом пробивает её блок."),

        Discipline.Crosswind => new("Боковой ветер", "В атаках по площади удары по второстепенным целям ×1,4."),
        Discipline.Kite => new("Коршун", "Атака по площади против группы возвращает 2 маны за приём."),
        Discipline.Swift => new("Пикирование", "Выбор новой цели, включая первую, даёт ещё 1 прицел вне Засады."),
        Discipline.Hunt => new("Соколиная охота", "Гибель врага даёт барьер в 13% здоровья."),
        Talons => new("Когти сокола", "Попадания по второстепенным целям открывают кровотечение."),
        Roundup => new("Облава", "Атака по площади с кровоточащей целью даёт барьер в 7% здоровья."),

        Discipline.Serration => new("Зазубрины", "Сила кровотечения ×1,45."),
        Discipline.Snare => new("Силки", "Удар по отравленной цели накладывает шок."),
        Discipline.Toxic => new("Жёлчь", "Сила яда ×1,45."),
        Discipline.Net => new("Тенёта", "Урон от ран по кровоточащим целям даёт барьер в 7% здоровья за цель."),
        VenomTrail => new("Ядовитый след", "При смерти цели оставшийся яд переходит к первому живому врагу и длится на ход дольше (до 5)."),
        Antidote => new("Противоядие", "Против одного врага защита до реакции тратит до двух слабейших доз яда на барьер по 8% здоровья."),
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };

    public static Discipline Parent(Ascendancy path, Discipline choice)
    {
        var choices = For(path);
        int index = choices.IndexOf(choice);
        return index % 2 == 1 ? choices[index - 1] : None;
    }

    public static string? Blocked(Character hero, Discipline choice)
    {
        if (!For(hero.Path).Contains(choice)) return "Другой подкласс.";
        if (hero.Has(choice)) return "Уже изучено.";
        var parent = Parent(hero.Path, choice);
        if (parent != None && !hero.Has(parent)) return $"Сначала: {Describe(parent).Name}.";
        if (hero.PathPoints > 0) return null;
        return hero.GuardiansDefeated < PointLimit
            ? $"Следующее очко: этаж {(hero.GuardiansDefeated + 1) * Domain.Campaigns.Dungeon.BossInterval}."
            : "Все очки вложены. Доступен сброс.";
    }
}
