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
    Serration, Net, Snare, Toxic, VenomTrail, Antidote,
    ShieldRim, IronRim, ShieldHook,
    Intercept, StandFirm, Relief,
    Aftershock, LightningRod, Thunderclap
}

public sealed record DisciplineBranch(string Name, ImmutableArray<Discipline> Nodes, string Advice = "", bool HasFork = false);

public static class PathTalents
{
    public const int PointLimit = 4;
    public const int RefundPrice = 40;

    private sealed record Requirement(Ascendancy Path, Discipline Parent, Discipline Excludes);

    private static readonly Dictionary<Ascendancy, ImmutableArray<DisciplineBranch>> Trees =
        Enum.GetValues<Ascendancy>().ToDictionary(path => path, Build);
    private static readonly Dictionary<Ascendancy, ImmutableArray<Discipline>> Choices =
        Trees.ToDictionary(pair => pair.Key, pair => pair.Value.SelectMany(branch => branch.Nodes).ToImmutableArray());
    private static readonly Dictionary<Discipline, Requirement> Requirements = Index();

    public static ImmutableArray<DisciplineBranch> Branches(Ascendancy path) => Trees.GetValueOrDefault(path, []);
    public static ImmutableArray<Discipline> For(Ascendancy path) => Choices.GetValueOrDefault(path, []);

    private static Dictionary<Discipline, Requirement> Index()
    {
        var result = new Dictionary<Discipline, Requirement>();
        foreach (var (path, branches) in Trees)
            foreach (var branch in branches)
            {
                var nodes = branch.Nodes;
                for (int i = 0; i < nodes.Length; i++)
                {
                    bool final = branch.HasFork && i >= nodes.Length - 2;
                    var parent = i == 0 ? None : final ? nodes[^3] : nodes[i - 1];
                    var excluded = !final ? None : i == nodes.Length - 1 ? nodes[^2] : nodes[^1];
                    result.Add(nodes[i], new(path, parent, excluded));
                }
            }
        return result;
    }

    private static DisciplineBranch Pair(Discipline first, Discipline second) =>
        new(Describe(first).Name, [first, second]);

    private static ImmutableArray<DisciplineBranch> Build(Ascendancy path) => path switch
    {
        Ascendancy.Berserker => [Pair(BloodOath, LastWall), Pair(Rend, Feast), Pair(Bloodlust, Frenzy)],
        Ascendancy.Guardian =>
        [
            new("Бой щитом", [ShieldBash, Counter, ShieldRim, IronRim, ShieldHook],
                "«Железная стена» тоже даёт излом. Талант «Вдребезги» усилит «Стальной удар» по цели с изломом. Щит «Гул бастиона» усиливает отражение.", HasFork: true),
            new("Перехват", [Shelter, Mirror, Intercept, StandFirm, Relief],
                "В отряде «Окрик» на ход отвлечёт врага без иммунитета к провокации. «Клёпаная сталь» добавит брони, а «Гул бастиона» превратит её в урон.", HasFork: true),
            new("Ответный удар", [ThunderGuard, Discharge, Aftershock, LightningRod, Thunderclap],
                "«Отбой» усиливает отражение вместе с «Гулом бастиона». После защиты ударьте «Кандалами».", HasFork: true)
        ],
        Ascendancy.Inquisitor => [Pair(Stigma, Penance), Pair(Judgment, Verdict), Pair(Indictment, Condemn)],
        Ascendancy.Assassin => [Pair(Incision, Bounty), Pair(Clarity, Execute), Pair(AmbushPoison, Retreat)],
        Ascendancy.Raider => [Pair(Weave, Paired), Pair(Cycle, Slipstream), Pair(LiveWire, Relentless)],
        Ascendancy.Trickster => [Pair(Lingering, VenomBlade), Pair(Erosion, Shroud), Pair(FalseTrail, Siphon)],
        Ascendancy.Elementalist => [Pair(Kindle, Prism), Pair(Thunder, Wildfire), Pair(HeatExchange, Plasma)],
        Ascendancy.Necromancer => [Pair(Infection, SoulDrain), Pair(Tithe, Detonation), Pair(Pestilence, BoneArmor)],
        Ascendancy.Occultist => [Pair(Blight, Torment), Pair(BlackFlame, Discipline.Void), Pair(Hex, BlackRite)],
        Ascendancy.Alchemist => [Pair(Solvent, Distillation), Pair(Concentrate, Panacea), Pair(Reagent, Caustic)],
        Ascendancy.EclipseWeaver => [Pair(Starlight, NightSun), Pair(AstralBody, Absence), Pair(Afterglow, Corona)],
        Ascendancy.VoidCaller => [Pair(DuskHarvest, RendVeil), Pair(NullBlade, GraveTide), Pair(Oblivion, DarkExchange)],
        Ascendancy.Breaker => [Pair(Battering, Pulse), Pair(IronTeeth, Ruins), Pair(Quake, Rampart)],
        Ascendancy.Corsair => [Pair(Plunder, SeaWolf), Pair(Bloodguard, Broadside), Pair(Boarding, BlackFlag)],
        Ascendancy.Swashbuckler => [Pair(Razor, Clinch), Pair(Backstep, Feint), Pair(Lunge, Flourish)],
        Ascendancy.Pickpocket => [Pair(Scrape, Fingers), Pair(Reserve, Escape), Pair(TaintedGold, EasyPrey)],
        Ascendancy.Arsonist => [Pair(SmokeBlast, Gleam), Pair(Torch, Oil), Pair(Fumes, AshMantle)],
        Ascendancy.Acrobat => [Pair(FanKnives, Dance), Pair(Balance, Tumble), Pair(Rebound, Grasp)],
        Ascendancy.Templar => [Pair(ShieldVow, Reprisal), Pair(ArmorOfLight, Providence), Pair(SacredSeal, Vigil)],
        Ascendancy.Justicar => [Pair(Chains, Exalt), Pair(Inquest, Sentence), Pair(Penalty, Fervor)],
        Ascendancy.Cantor => [Pair(Choir, Liturgy), Pair(Refrain, Harmonize), Pair(FireHymn, Chord)],
        Ascendancy.Marksman => [Pair(EagleEye, Bolt), Pair(FirstBlood, Heartshot), Pair(WeakSpot, ThroughShot)],
        Ascendancy.Falconer => [Pair(Crosswind, Swift), Pair(Kite, Discipline.Hunt), Pair(Talons, Roundup)],
        Ascendancy.Trapper => [Pair(Serration, Net), Pair(Snare, Toxic), Pair(VenomTrail, Antidote)],
        _ => []
    };

    public static Node Describe(Discipline choice) => choice switch
    {
        Discipline.BloodOath => new("Зарок крови", "Удары умений с «Кровной ценой» ×1,35."),
        Discipline.Rend => new("Рваная рана", "Любой физический удар открывает кровотечение."),
        Discipline.Feast => new("Пир", "Удары по кровоточащей цели похищают ещё 12% урона."),
        Discipline.LastWall => new("Кровавая стена", "Если у вас не больше половины здоровья, «Удар» и защита дают барьер на 12% здоровья."),
        Bloodlust => new("Жажда битвы", "Вне «Натиска» попадание по кровоточащей цели даёт +1 к ярости один раз за ход."),
        Frenzy => new("Неистовство", "Во время «Натиска» удары по кровоточащим целям ×1,28."),

        Discipline.ShieldBash => new("Удар щитом", "Если надет щит, при защите все враги получают излом на 3 такта. Срабатывает до реакции."),
        Discipline.Shelter => new("Часовой", "Защита даёт барьер в 10% здоровья до ответа врагов."),
        Discipline.Counter => new("Расплата", "Сразу после защиты удары ручной атаки ×1,45."),
        Discipline.Mirror => new("Зеркальный щит", "30% отражённого урона переходит в барьер."),
        ShieldRim => new("Под ободом", "При защите со щитом урон каждого вражеского удара снижается ещё на 20%."),
        IronRim => new("Стальная оковка", "При защите со щитом к отражению прибавляется 25% брони."),
        ShieldHook => new("Зацеп", "При защите со щитом вы снимаете блок со всех врагов до реакции."),
        Intercept => new("Подставить плечо", "При защите первый удар по вам или незащищённому союзнику принимаете вы. Урон снижен ещё на 25%."),
        StandFirm => new("Устоять", "Перехват снижает урон первого удара на 50% вместо 25%."),
        Relief => new("Передышка", "Перехват возвращает вам 2 маны, если вы пережили удар."),
        Aftershock => new("Раскат", "При защите от врага под шоком к отражению прибавляется ещё 20% силы его удара."),
        LightningRod => new("Громоотвод", "Каждый отражённый удар врага под шоком возвращает вам 2 маны."),
        Thunderclap => new("Долгий гром", "«Громовой щит» накладывает шок на 4 такта вместо 2."),
        ThunderGuard => new("Громовой щит", "При защите все враги получают шок на 2 такта. Срабатывает до реакции."),
        Discharge => new("Ответный разряд", "Если враг под шоком, вы отражаете дополнительно 25% исходной силы его атаки."),

        Discipline.Stigma => new("Стигматы", "Удары с магией, огнём или святым уроном открывают кровотечение."),
        Discipline.Judgment => new("Суд", "Физические удары накладывают шок."),
        Discipline.Verdict => new("Две улики", "Если на цели хотя бы два разных состояния, удары ×1,25."),
        Discipline.Penance => new("Покаяние", "Если до удара на одной из целей уже есть хотя бы два разных состояния, приём возвращает 2 маны."),
        Indictment => new("Обвинение", "Удары по целям под шоком накладывают излом."),
        Condemn => new("Осуждение", "Шок вместе с изломом позволяет пробить блок цели."),

        Discipline.Incision => new("Надрез", "Критический удар открывает кровотечение."),
        Discipline.Clarity => new("Хладнокровие", "Первый крит за ход возвращает 1 ману до оплаты реакции."),
        Discipline.Execute => new("Последний штрих", "Атаки по одной цели добивают врага, если осталось не больше 18% здоровья. Для хранителя порог 8%."),
        Discipline.Bounty => new("Чёрная метка", "Критические удары по отравленным целям ×1,3."),
        AmbushPoison => new("Скрытый яд", "Критический удар по невредимой цели отравляет её."),
        Retreat => new("Путь отхода", "Если первый крит за ход пришёлся по цели с полным здоровьем, вы получаете барьер на 10% здоровья."),

        Discipline.Weave => new("Перехват", "Если вы сменили ручную атаку, её удары ×1,22."),
        Discipline.Cycle => new("Круговорот", "Повтор последней ручной атаки возвращает 2 маны до реакции."),
        Discipline.Paired => new("Двойное лезвие", "С двумя клинками +45 п. п. к множителю критического удара."),
        Discipline.Slipstream => new("Сквозняк", "Во время «Миража» ручная атака даёт барьер на 10% здоровья."),
        LiveWire => new("Разряд в ране", "В серии ударов попадания по отравленной цели накладывают шок."),
        Relentless => new("Преследование", "Второй и следующие удары серии по цели под шоком ×1,3."),

        Discipline.Lingering => new("Послевкусие", "Состояния от ударов длятся на такт дольше."),
        Discipline.Erosion => new("Разъедание", "Удары хаосом накладывают излом."),
        Discipline.VenomBlade => new("Жало клинка", "Физические удары отравляют."),
        Discipline.Shroud => new("Под покровом", "Пока есть барьер, удары ×1,2."),
        FalseTrail => new("Ложный след", "Пока есть барьер, приём против отравленной цели возвращает 1 ману."),
        Siphon => new("Кража сил", "Пока есть барьер, удары по отравленной цели похищают 10% урона."),

        Discipline.Kindle => new("Запал", "Удары с магией, огнём или святым уроном поджигают цель."),
        Discipline.Thunder => new("Раскат", "Удары по цели под шоком ×1,28."),
        Discipline.Prism => new("Призма", "Приём ценой от 4 маны даёт барьер в 8% здоровья один раз за применение."),
        Discipline.Wildfire => new("Пожар", "При гибели горящего врага поджог переходит на остальных. Оставшийся срок сохраняется."),
        HeatExchange => new("Теплообмен", "Приём по уже горящей цели возвращает 1 ману за применение."),
        Plasma => new("Плазма", "Если цель горит и находится под шоком, огненная и магическая части удара обходят её сопротивление."),

        Discipline.Infection => new("Трупный яд", "Критические удары отравляют."),
        Discipline.Tithe => new("Могильная дань", "Смерть врага даёт 2 маны и барьер в 15% здоровья."),
        Discipline.SoulDrain => new("Ловец душ", "Если на цели хотя бы две раны, удары похищают ещё 14% урона. Считается каждая доза яда."),
        Discipline.Detonation => new("Костяная буря", "При гибели врага взрыв наносит остальным урон хаосом в размере 12% его здоровья. Складывается с «Могильным звоном»."),
        Pestilence => new("Моровая язва", "Удары по горящей цели отравляют её."),
        BoneArmor => new("Костяной доспех", "Если на цели хотя бы две раны, приём даёт барьер на 7% здоровья. Дозы яда считаются отдельно."),

        Discipline.Blight => new("Скверна", "Удары, открывающие кровотечение, также отравляют."),
        Discipline.BlackFlame => new("Чёрное пламя", "Удары хаосом поджигают."),
        Discipline.Torment => new("Долгая мука", "Состояния от ударов длятся на 2 такта дольше. Удары ×0,9."),
        Discipline.Void => new("Пустота", "Если на атаку ушла последняя мана, её удары ×1,3."),
        Hex => new("Проклятие яда", "Удары по отравленной цели накладывают шок."),
        BlackRite => new("Чёрный обряд", "Раны врага под шоком лечат вас на 8% нанесённого ими урона."),
        _ => Advanced(choice)
    };

    private static Node Advanced(Discipline choice) => choice switch
    {
        Discipline.Solvent => new("Растворитель", "Отравляющие удары также накладывают излом."),
        Discipline.Concentrate => new("Концентрат", "Сила ран от ударов хаосом ×1,35."),
        Discipline.Distillation => new("Перегонка", "Урон от ран по отравленному врагу возвращает 1 ману за цель."),
        Discipline.Panacea => new("Панацея", "12% урона от ран врагов восстанавливают ваше здоровье."),
        Reagent => new("Реагент", "Удары по цели с изломом отравляют её."),
        Caustic => new("Едкая смесь", "Если цель отравлена и под изломом, урон от её ран ×1,2."),

        Discipline.Starlight => new("Звёздный след", "Во время «Затмения» все удары ×1,35."),
        Discipline.AstralBody => new("Астральное тело", "В начале боя +22% здоровья в виде барьера."),
        Discipline.Absence => new("Исчезновение", "Атаки по площади стоят на 1 ману меньше."),
        Discipline.NightSun => new("Ночное солнце", "Удар, наложивший шок, поджигает цель."),
        Afterglow => new("Послесвечение", "Вне «Затмения» попадание по цели под шоком даёт +1 к сумраку один раз за ход."),
        Corona => new("Корона затмения", "Во время «Затмения» приём по цели под шоком возвращает 2 маны."),

        Discipline.DuskHarvest => new("Старые раны", "Урон от ран по цели с двумя разными состояниями ×1,3."),
        Discipline.NullBlade => new("Обратный замах", "После защиты удары следующей ручной атаки ×1,42."),
        Discipline.RendVeil => new("Разрыв завесы", "Два разных состояния на цели позволяют обойти её броню и сопротивления."),
        Discipline.GraveTide => new("Отлив", "При гибели врага с раной взрыв наносит остальным урон хаосом в размере 16% его здоровья."),
        Oblivion => new("Горючий яд", "Удары по отравленной цели поджигают её."),
        DarkExchange => new("Залог", "Пока есть барьер, приём по цели с двумя разными состояниями возвращает 2 маны."),

        Discipline.Battering => new("Стенобой", "Удары по блокирующим целям ×1,6."),
        Discipline.IronTeeth => new("Зубцы", "Удар по кровоточащей цели накладывает излом."),
        Discipline.Pulse => new("Сотрясение", "При защите все враги получают излом на 3 такта. Срабатывает до реакции."),
        Discipline.Ruins => new("Руины", "Удары по цели с изломом и кровотечением ×1,35."),
        Quake => new("Дрожь земли", "Физические удары по цели с изломом накладывают шок."),
        Rampart => new("Вал обломков", "Приём по цели с изломом и шоком даёт барьер в 9% здоровья."),

        Discipline.Plunder => new("Добыча", "Каждая смерть врага возвращает 3 маны."),
        Discipline.Bloodguard => new("Кровавый выкуп", "Удары по кровоточащей цели похищают ещё 12% урона."),
        Discipline.Broadside => new("Бортовой залп", "Удары по площади ×1,22."),
        Discipline.SeaWolf => new("Морской волк", "Гибель врага восстанавливает 15% вашего здоровья."),
        Boarding => new("Абордаж", "Критические удары по площади открывают кровотечение."),
        BlackFlag => new("Чёрный флаг", "Если первый крит за ход пришёлся по кровоточащей цели, вы получаете 2 маны."),

        Discipline.Razor => new("Бритва", "Критические физические удары ×1,4."),
        Discipline.Backstep => new("Шаг назад", "Если вы сменили ручную атаку, вы получаете барьер на 9% здоровья."),
        Discipline.Clinch => new("Клинч", "Если перед атакой жив только один враг, удары ×1,32."),
        Discipline.Feint => new("Финт", "«Удар» возвращает ещё 2 маны до реакции."),
        Lunge => new("Обманный выпад", "Смена ручной атаки по прежней цели пробивает её блок."),
        Flourish => new("Росчерк", "Смена ручной атаки по прежней цели лечит на 7% здоровья."),

        Discipline.Scrape => new("Срез кошеля", "Первый крит за ход возвращает 2 маны."),
        Discipline.Reserve => new("Тайник", "Максимум маны +3."),
        Discipline.Escape => new("Побег", "Если после оплаты не осталось маны, вы получаете барьер на 15% здоровья."),
        Discipline.Fingers => new("Ловкость рук", "Приём ценой от 4 маны получает ещё один удар. Сила каждого удара и раны ×0,7."),
        TaintedGold => new("Отравленная монета", "Критический удар по цели с состоянием отравляет её."),
        EasyPrey => new("Лёгкая добыча", "Если после оплаты осталось не больше половины маны, приём по отравленной цели возвращает 2 маны."),

        Discipline.SmokeBlast => new("Пороховой дым", "При гибели горящего врага взрыв наносит остальным урон хаосом в размере 18% его здоровья."),
        Discipline.Torch => new("Факел", "Удары по горящей цели ×1,25."),
        Discipline.Oil => new("Горючее масло", "Сила поджога ×1,5."),
        Discipline.Gleam => new("Отблеск", "Если перед атакой хотя бы одна цель горит, приём возвращает 2 маны."),
        Fumes => new("Едкая копоть", "Удары по горящей цели отравляют её."),
        AshMantle => new("Пепельный плащ", "Урон от ран горящей и отравленной цели даёт барьер в 6% здоровья."),

        Discipline.FanKnives => new("Веер ножей", "В атаках по площади +20 п. п. к шансу крита, если крит возможен."),
        Discipline.Balance => new("Точка опоры", "Защита возвращает ещё 2 маны."),
        Discipline.Tumble => new("Кувырок", "Сразу после защиты ручная атака наносит критические удары, если крит возможен."),
        Discipline.Dance => new("Танец лезвий", "Удары реакций ×1,5."),
        Rebound => new("Отскок", "Вне «Подмены» сработавшая реакция даёт +1 к хитрости."),
        Grasp => new("Захват", "Пока есть барьер, удары реакций похищают 18% урона."),

        Discipline.ShieldVow => new("Железный обет", "+55 брони."),
        Discipline.ArmorOfLight => new("Доспех света", "Пока есть барьер, магическая и святая части ударов ×1,32."),
        Discipline.Providence => new("Провидение", "Удары сразу после защиты похищают ещё 20% урона, включая реакцию на защиту. Также защищает от провокации."),
        Discipline.Reprisal => new("Воздаяние", "Защита отражает 55% исходной силы атак чистым уроном."),
        SacredSeal => new("Святая печать", "Удары со святым уроном накладывают шок."),
        Vigil => new("Бдение", "Пока есть барьер, приём по цели под шоком возвращает 2 маны."),

        Discipline.Chains => new("Цепи", "Удары по цели под шоком обходят её броню и сопротивления."),
        Discipline.Inquest => new("Дознание", "Удары по цели под шоком похищают ещё 12% урона."),
        Discipline.Exalt => new("Вознесение", "Удары по горящей цели под шоком ×1,4."),
        Discipline.Sentence => new("Приговор света", "Если в ударе есть магический или святой урон, он добивает цель с 18% здоровья или меньше. Для хранителя порог 8%."),
        Penalty => new("Раскалённое клеймо", "Святые удары по горящей цели накладывают излом."),
        Fervor => new("Рвение", "Вне «Обета» попадание по горящей цели даёт +1 к вере один раз за ход."),

        Discipline.Choir => new("Хор", "С активной аурой в начале боя +18% здоровья в виде барьера."),
        Discipline.Refrain => new("Припев", "С активной аурой состояния от ударов длятся на 2 такта дольше."),
        Discipline.Liturgy => new("Литургия", "С активной аурой приём с реакцией стоит на 2 маны меньше."),
        Discipline.Harmonize => new("Второй голос", "Вне «Обета» защита даёт ещё +1 к вере, если аура активна."),
        FireHymn => new("Гимн огня", "С активной аурой +4 урона огнём ко всем атакам."),
        Chord => new("Пламенный аккорд", "С активной аурой удары, сочетающие святой урон и огонь, поджигают цель."),

        Discipline.EagleEye => new("Стрела за стрелой", "Если снова выбрать ту же цель для ручной атаки, удары по ней ×1,22."),
        Discipline.FirstBlood => new("Первая кровь", "Удар по невредимой цели ×1,5."),
        Discipline.Heartshot => new("В сердце", "Критические удары в атаках по одной цели ×1,5."),
        Discipline.Bolt => new("Возврат стрелы", "При повторном выборе цели ручная атака возвращает 1 ману до реакции."),
        WeakSpot => new("Слабое место", "Критические удары по одной цели накладывают излом."),
        ThroughShot => new("Навылет", "Повторный выбор цели с изломом пробивает её блок."),

        Discipline.Crosswind => new("Боковой ветер", "В атаках по площади удары по второстепенным целям ×1,4."),
        Discipline.Kite => new("Коршун", "Атака по площади против группы возвращает 2 маны за приём."),
        Discipline.Swift => new("Пикирование", "Вне «Засады» выбор новой цели, включая первую, даёт ещё +1 к прицелу."),
        Discipline.Hunt => new("Соколиная охота", "Гибель врага даёт барьер в 13% здоровья."),
        Talons => new("Когти сокола", "Попадания по второстепенным целям открывают кровотечение."),
        Roundup => new("Облава", "Если хотя бы одна цель кровоточит, атака по площади даёт барьер на 7% здоровья."),

        Discipline.Serration => new("Зазубрины", "Сила кровотечения ×1,45."),
        Discipline.Snare => new("Силки", "Удар по отравленной цели накладывает шок."),
        Discipline.Toxic => new("Жёлчь", "Сила яда ×1,45."),
        Discipline.Net => new("Тенёта", "Урон от ран по кровоточащим целям даёт барьер в 7% здоровья за цель."),
        VenomTrail => new("Ядовитый след", "При гибели цели яд переходит к первому живому врагу. Срок увеличивается на такт, максимум до 5 тактов."),
        Antidote => new("Противоядие", "Если остался один враг, защита до реакции снимает с него до двух слабейших доз яда. За каждую дозу вы получаете барьер на 8% здоровья."),
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };

    public static Discipline Parent(Ascendancy path, Discipline choice) =>
        Requirements.TryGetValue(choice, out var rule) && rule.Path == path ? rule.Parent : None;

    public static Discipline Excludes(Discipline choice) => Requirements.GetValueOrDefault(choice)?.Excludes ?? None;

    public static string? Blocked(Character hero, Discipline choice)
    {
        if (!For(hero.Path).Contains(choice)) return "Это талант другого подкласса.";
        if (hero.Has(choice)) return "Уже изучено.";
        var excluded = Excludes(choice);
        if (excluded != None && hero.Has(excluded)) return $"Уже выбрано «{Describe(excluded).Name}».";
        var parent = Parent(hero.Path, choice);
        if (parent != None && !hero.Has(parent)) return $"Сначала: {Describe(parent).Name}.";
        if (hero.PathPoints > 0) return null;
        return hero.GuardiansDefeated < PointLimit
            ? $"Следующее очко: этаж {(hero.GuardiansDefeated + 1) * Domain.Campaigns.Dungeon.BossInterval}."
            : "Все очки вложены. Сбросьте таланты подкласса, чтобы выбрать другие.";
    }
}
