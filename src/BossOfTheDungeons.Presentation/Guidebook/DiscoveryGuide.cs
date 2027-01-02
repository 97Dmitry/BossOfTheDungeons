namespace BossOfTheDungeons.Presentation.Guidebook;

public static partial class DiscoveryGuide
{
    private static string Sources(IEnumerable<EnemyKind> kinds) =>
        string.Join(", ", kinds.Select(kind => Bestiary.Get(kind).Name));

    public static Node Rare(SkillId id) => Rare(id, Grimoire.Sources(id));

    private static Node Rare(SkillId id, IEnumerable<EnemyKind> sources)
    {
        if (!Grimoire.All.Contains(id)) throw new ArgumentOutOfRangeException(nameof(id));
        var skill = Skill.Get(id);
        var names = Sources(sources);
        var source = names.Length == 0 ? "" : $" Страницу могут оставить · {names}.";
        return new(skill.Name, $"{skill.Description} Добавьте приём из книги в набор.{source}");
    }

    private static IEnumerable<EnemyKind> SourcesFor(UniqueId id)
    {
        if (!Enum.IsDefined(id) || id == UniqueId.None) throw new ArgumentOutOfRangeException(nameof(id));
        return id switch
        {
            UniqueId.Reprisal or UniqueId.Reaper => [EnemyKind.Bran],
            UniqueId.AshSeal or UniqueId.Midnight => [EnemyKind.Iva],
            UniqueId.Spindle or UniqueId.WindAsh => [EnemyKind.Roy],
            UniqueId.EmberRing => [EnemyKind.Chimera, EnemyKind.Kiln, EnemyKind.Smelter],
            UniqueId.TwinFangs => [EnemyKind.Viper, EnemyKind.Widow, EnemyKind.Gardener],
            _ => MonsterLoot.SourcesFor(Uniques.Get(id).RequiredPath)
        };
    }

    public static Node Unique(UniqueId id) => Unique(id, SourcesFor(id));

    private static Node Unique(UniqueId id, IEnumerable<EnemyKind> sources)
    {
        var item = Uniques.Get(id);
        var description = $"{item.BaseName} · {string.Join(", ", item.Affixes)}. {item.Effect}";
        var names = Sources(sources);
        if (names.Length == 0) return new(item.Name, description);
        var condition = id switch
        {
            UniqueId.Reprisal or UniqueId.AshSeal or UniqueId.Spindle => ", Алтарь охоты в кампании.",
            UniqueId.Reaper or UniqueId.Midnight or UniqueId.WindAsh => ", Алтарь охоты в режиме «Эхо».",
            _ => ". Рядовые враги могут оставить вещь с 5-го этажа."
        };
        return new(item.Name, $"{description} Добыча · {names}{condition}");
    }

    public static Node Enemy(EnemyKind kind)
    {
        var type = Bestiary.Get(kind);
        string advice = kind switch
        {
            EnemyKind.Guard => "Провокация вынуждает целиться в стража. Выберите атаку по площади, чтобы задеть и других врагов.",
            EnemyKind.Hound => "Кровотечение обходит броню. Защититесь от «Рваной раны». Если уже истекаете кровью, выпейте из фляги.",
            EnemyKind.Viper => "Каждая доза яда на вас усиливает «Укус». Повысьте сопротивление хаосу.",
            EnemyKind.Chimera => "Если вы горите, «Вспышка» наносит двойной урон. Защититесь от приёма «Огонь», чтобы избежать поджога.",
            EnemyKind.Revenant => "При изломе «Тиски» бьют сильнее. Защититесь от «Раскола», чтобы сохранить броню.",
            EnemyKind.Oracle => "Под шоком вы получаете больше урона. Защититесь от «Разряда», чтобы избежать шока.",
            EnemyKind.Leech => "«Сглаз» отнимает до 2 маны. Защититесь или верните ману «Ударом».",
            EnemyKind.Bear => "«Молот» наносит физический урон. Если у вас мало брони, прикройтесь барьером.",
            EnemyKind.Keeper => "Защититесь от «Тисков» или «Молота», чтобы наложить излом на Ключника. Пока его броня ослаблена, атакуйте физическими приёмами.",
            EnemyKind.Widow => "Каждая доза яда на вас усиливает «Укус». Пока вы отравлены, Вдова лечится за счёт жизни, которую отнимает «Укус». Снимите яд.",
            EnemyKind.Kiln => "Когда Горн горит, сила его атак растёт на 40%. Избегайте приёмов с поджогом.",
            EnemyKind.Cinderling => "Вспышка наносит двойной урон по горящей цели. Усильте защиту от магии.",
            EnemyKind.Briar => "Накладывает яд и кровотечение. Защита не даёт удару открыть новую рану.",
            EnemyKind.Wisp => "Каждое состояние на герое усиливает «Набат». Снимите состояния или нарастите барьер.",
            EnemyKind.Gardener => $"{type.Warning} Снимите яд.",
            EnemyKind.Ringer or EnemyKind.Smelter or EnemyKind.Astronomer or EnemyKind.Namesake or
                EnemyKind.Bran or EnemyKind.Iva or EnemyKind.Roy or EnemyKind.Tollkeeper => type.Warning!,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return new(type.Name, $"{Habitat(kind)}. {advice}");
    }

    private static string Habitat(EnemyKind kind) => kind switch
    {
        EnemyKind.Guard or EnemyKind.Hound or EnemyKind.Viper or EnemyKind.Chimera => "Подземелье с 1-го этажа",
        EnemyKind.Revenant => "Подземелье со 2-го этажа",
        EnemyKind.Oracle => "Подземелье с 3-го этажа",
        EnemyKind.Leech or EnemyKind.Bear => "Подземелье с 5-го этажа",
        EnemyKind.Keeper => "Врата 4-го этажа и залы «Эхо»",
        EnemyKind.Tollkeeper => $"Затопленный склеп, этаж {Dungeon.SecretDepth}. Схему можно получить у колодца или при обмене с путником",
        EnemyKind.Widow => "Врата 8-го этажа и залы «Эхо»",
        EnemyKind.Kiln => "Врата 12-го этажа и залы «Эхо»",
        EnemyKind.Ringer => "Врата 16-го этажа и залы «Эхо»",
        EnemyKind.Bran or EnemyKind.Iva or EnemyKind.Roy => "Алтарь охоты в кампании и в режиме «Эхо»",
        EnemyKind.Smelter or EnemyKind.Cinderling => Atlas.Describe(District.Foundry).Name,
        EnemyKind.Gardener or EnemyKind.Briar => Atlas.Describe(District.Gardens).Name,
        EnemyKind.Astronomer or EnemyKind.Wisp => Atlas.Describe(District.Observatory).Name,
        EnemyKind.Namesake => Atlas.Describe(District.Heart).Name,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static readonly Dictionary<EventKind, Node> Rules = new()
    {
        [EventKind.EnemyMove] = new("Энергия врага", $"«Удар» возвращает врагу 2 энергии. Предел — {Domain.Enemies.Enemy.MaxEnergy}. Тяжёлый приём стоит 2 энергии. Сверяйте запас с готовностью врага."),
        [EventKind.Guard] = new("Защита", "Снижает урон ударов на 75% и предотвращает новые состояния от них. Нельзя защищаться два хода подряд."),
        [EventKind.Flask] = new("Фляга", "Глоток из фляги не тратит ход. Пить можно раз за ход. Глоток снимает состояния, замедления и провокацию."),
        [EventKind.Recharge] = new("Пополнение фляги", "Пока фляга не полна, каждые три убийства дают заряд. С оберегом «Линза» убийства не дают зарядов."),
        [EventKind.Mana] = new("Восстановление маны", "«Удар» возвращает ману. Перед дорогим приёмом оставьте и запас на срыв."),
        [EventKind.Empowered] = new("Усиление класса", "Когда шкала заполнится, выберите момент и нажмите F перед атакой. Усиление действует на этом ходу и на следующем."),
        [EventKind.Barrier] = new("Барьер", "Пока есть барьер, урон сначала тратит его. Пополните барьер перед тяжёлым ударом или волной Пролома."),
        [EventKind.Braced] = new("Щит к щиту", $"После согласия каждый платит {BracePlan.ManaCost} м. и получает барьер до {BracePlan.BarrierPercent}% максимума жизни. Ход тратит только инициатор."),
        [EventKind.Leech] = new("Лечение в бою", $"Похищение и другие боевые эффекты вместе возвращают до {Battle.HealingPercentPerTurn}% здоровья за такт. Если этого мало, фляга лечит сверх предела."),
        [EventKind.PathEffect] = new("Таланты подкласса", "В журнале рядом с названием таланта видно, что он изменил. Например, «Устоять · урон −5» означает, что Страж избежал 5 урона. В итоге удара это уже учтено."),
        [EventKind.Reflection] = new("Отражение", $"Талант «{Talents.Describe(Talent.Retribution).Name}» позволяет отвечать на удары при защите. {Talents.Describe(Talent.Retribution).Effect}"),
        [EventKind.Reaction] = new("Реакция", "«Дозор», «Искра» и «Погоня» сами запускают связанное умение. За ход возможна одна реакция. Если критический удар убил врага, сработает «Погоня»."),
        [EventKind.ReactionMissed] = new("Пропуск реакции", "Если не хватает маны, связанное умение не сработает. Оставьте запас после оплаты основной атаки."),
        [EventKind.EnemyBlocked] = new("Блок врага", "Блок снижает урон ударов на 65% до следующего действия врага. Пробейте его поддержкой «Брешь» или наносите урон ранами."),
        [EventKind.Provoked] = new("Провокация", "Ржавый страж вынуждает выбрать его основной целью. Атаки по площади по-прежнему задевают остальных врагов."),
        [EventKind.Slowed] = new("Замедление", "При замедлении шкала готовности заполняется медленнее. Из нескольких замедлений действует самое сильное. Следите, когда оно закончится."),
        [EventKind.AidPower] = new("Связь оракула", "Слепой оракул усиливает удар союзника на 25%. Защита отменяет прибавку. Если оракул погибнет, связь оборвётся."),
        [EventKind.AidDrain] = new("Связь голода", "Если удар связанного с Вестником врага отнимает жизнь, Вестник голода забирает до 2 маны. Защититесь или поглотите весь удар барьером."),
        [EventKind.AllyCleanse] = new("Очищение союзника", "Слепой оракул снимает с союзника состояния и замедления. Устраните оракула или добивайте врагов прямыми ударами."),
        [EventKind.EnemyHeal] = new("Лечение врага", $"За такт враг может восстановить до {Battle.HealingPercentPerTurn}% здоровья. Прикройтесь барьером от Кровопийцы или убейте оракула, который лечит союзников."),
        [EventKind.Afflicted] = new("Состояния врага", "Приёмы накладывают излом, шок и раны. Излом ослабляет броню, а шок усиливает урон от ударов и ран на 30%."),
        [EventKind.Ailment] = new("Урон ран", $"Кровотечение, поджог и яд наносят урон со временем. Накапливайте до {Effects.PoisonCap} доз яда на одной цели."),
        [EventKind.Wound] = new("Состояния героя", "Вражеские удары могут ослабить броню, наложить шок или нанести рану. Защититесь, чтобы предотвратить новое состояние."),
        [EventKind.WoundDamage] = new("Урон от ран героя", "Даже если враг погиб, его яд, поджог и кровотечение могут отнять жизнь до конца боя. Проверьте, когда рана снова нанесёт урон."),
        [EventKind.Cleanse] = new("Очищение героя", "Фляга снимает все состояния. Чтобы снять яд без фляги, выберите «Прижигание»."),
        [EventKind.Purge] = new("Аура Чистильщика", Bestiary.Aura(Catalyst.Purifier).Effect),
        [EventKind.Harvest] = new("Сбор ран", "«Отсечение» снимает с цели раны и сразу наносит весь их оставшийся урон. Чем свежее раны, тем больше урона вы нанесёте."),
        [EventKind.Extend] = new("Продление ран", $"«Ловчая сеть» продлевает раны на один такт. Предел длительности — {Infusions.ExtensionLimit} т."),
        [EventKind.Extinguish] = new("Гашение поджога", "«Горнило» бьёт сильнее, если цель уже горит, и гасит поджог. Настой «Пепел Горна» превращает остаток поджогов в барьер."),
        [EventKind.Antidote] = new("Противоядие", $"Талант подкласса «{Talents.Describe(Ascendancy.Trapper).Name}». {PathTalents.Describe(Discipline.Antidote).Effect}"),
        [EventKind.CopiedPoison] = new("Копирование яда", $"Наденьте амулет «{Uniques.Get(UniqueId.TwinFangs).Name}». {Uniques.Get(UniqueId.TwinFangs).Effect}"),
        [EventKind.WoundSpent] = new("Расход ран", "«Пепельный заслон» тратит одно срабатывание поджога на барьер. Чтобы вернуть ману «Перегоном яда», накопите на цели хотя бы две дозы и оплатите приём маной."),
        [EventKind.Discharge] = new("Урон за снятую рану", "После попаданий по выбранному врагу «Взрыв» гасит поджог, «Вскрыть рану» снимает кровотечение, а «Выжать яд» тратит одну дозу яда. Враг сразу получает урон за оставшиеся такты, но не больше чем за два."),
        [EventKind.Explosion] = new("Взрыв при гибели", "С талантом «Пороховой дым» горящий враг при гибели взрывается. Добейте его, пока рядом есть другие враги."),
        [EventKind.Execution] = Skill.Describe(Support.Cull),
        [EventKind.Marked] = new("Метка срыва", $"Доплатите {Battle.InterruptCost} маны при атаке, чтобы поставить метку на одно действие хранителя. Заряд один на бой, даже у парных врат."),
        [EventKind.Interrupted] = new("Срыв", "Метка отменяет тяжёлый приём хранителя. Успешный срыв также останавливает волну Пролома в этом такте."),
        [EventKind.MissedInterrupt] = new("Промах срыва", "Любое действие хранителя снимает метку. Обычный приём проходит без помех. Перед тратой заряда проверьте, хватает ли врагу энергии на тяжёлый приём."),
        [EventKind.Enrage] = new("Вторая фаза", "Хранитель переходит во вторую фазу, если в конце своего хода у него осталось не больше половины здоровья. Его атаки становятся на 25% сильнее."),
        [EventKind.ThirdPhase] = new("Третья фаза", "При четверти здоровья или ниже Горн и Звонарь могут перейти из второй фазы в третью. Следите за усилением тяжёлых приёмов."),
        [EventKind.Boost] = new("Усиление хранителя", "В третьей фазе Горн может усилить «Вспышку», а Звонарь — «Набат». Прибавка в 25% действует до двух тактов. Следите за сроком, чтобы вовремя защититься."),
        [EventKind.Resonance] = new("Резонанс", "Звонарь пустоты вдвое ослабляет часть удара, совпавшую с основным типом предыдущего приёма. Чередуйте типы урона или сбросьте резонанс защитой."),
        [EventKind.Inherit] = new("Наследование", "У парных врат в Эхе выживший хранитель накладывает состояние павшего при каждом ударе. Защита предотвращает его наложение."),
        [EventKind.DrainMana] = new("Потеря маны", "«Сглаз» и «Взыскание» отнимают до 2 маны, «Затмение» — до 3. Защититесь, чтобы сохранить ману."),
        [EventKind.Forget] = new("Забвение", "Именник опустошает шкалу класса. Защититесь или сорвите «Забвение», чтобы сохранить заряд."),
        [EventKind.Wave] = new("Волна Пролома", $"Каждый третий такт в Проломе волна наносит урон в размере {Crossing.WavePercent}% максимального здоровья. Барьер поглощает урон."),
        [EventKind.WaveStopped] = new("Остановка волны", "От волны Пролома спасает действующая защита или успешный срыв в этот же такт. Одной метки срыва недостаточно."),
        [EventKind.TrialBarrier] = new("Испытание Литейной", "В испытании правителей «Отливка» и «Забвение» снимают половину барьера до удара. Наложите излом на врага или защититесь."),
        [EventKind.TrialFlask] = new("Испытание садов", "В испытании правителей «Цветение» и «Забвение» отнимают заряд фляги у отравленного героя. Снимите яд или защититесь."),
        [EventKind.TrialPower] = new("Испытание Обсерватории", "В испытании правителей «Затмение» и «Забвение» бьют на 25% сильнее, если осталось меньше 3 маны. Учтите затраты на реакцию."),
        [EventKind.Prayer] = new("Молитва перед боем", "С пятого этажа в обычном походе можно купить молитвы в лавке. Перед боем выберите одну. Молитва расходуется при входе в бой, даже если она не сработает."),
        [EventKind.Revived] = new("Искра жизни", "Чтобы воскресить союзника с 25% жизни, потратьте Искру и свой ход. Оба героя должны согласиться. Каждого можно воскресить так один раз за бой."),
        [EventKind.Collapse] = new("Обвал", $"Если к концу {Battle.RoundLimit}-го такта бой продолжается, герой погибает. Следите за счётчиком тактов и берегите время на добивание.")
    };

    public static IReadOnlyList<EventKind> Mechanics { get; } = Array.AsReadOnly(Rules.Keys.ToArray());
    public static Node Mechanic(EventKind kind) => Rules[kind];
}
