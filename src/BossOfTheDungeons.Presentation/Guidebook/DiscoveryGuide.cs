namespace BossOfTheDungeons.Presentation.Guidebook;

internal static class DiscoveryGuide
{
    private static string Sources(IEnumerable<EnemyKind> kinds) =>
        string.Join(", ", kinds.Select(kind => Bestiary.Get(kind).Name));

    public static Node Rare(SkillId id)
    {
        if (!Grimoire.All.Contains(id)) throw new ArgumentOutOfRangeException(nameof(id));
        var skill = Skill.Get(id);
        return new(skill.Name, $"{skill.Description} Добавьте приём из книги в набор. Страница · {Sources(Grimoire.Sources(id))}.");
    }

    public static Node Unique(UniqueId id)
    {
        if (!Enum.IsDefined(id) || id == UniqueId.None) throw new ArgumentOutOfRangeException(nameof(id));
        var item = Uniques.Get(id);
        var source = id switch
        {
            UniqueId.Reprisal or UniqueId.Reaper => Hunter(EnemyKind.Bran, id == UniqueId.Reaper),
            UniqueId.AshSeal or UniqueId.Midnight => Hunter(EnemyKind.Iva, id == UniqueId.Midnight),
            UniqueId.Spindle or UniqueId.WindAsh => Hunter(EnemyKind.Roy, id == UniqueId.WindAsh),
            UniqueId.EmberRing => Sources([EnemyKind.Chimera, EnemyKind.Kiln, EnemyKind.Smelter]),
            UniqueId.TwinFangs => Sources([EnemyKind.Viper, EnemyKind.Widow, EnemyKind.Gardener]),
            _ => Sources(MonsterLoot.SourcesFor(item.RequiredPath))
        };
        return new(item.Name, $"{item.BaseName} · {string.Join(", ", item.Affixes)}. {item.Effect} Добыча · {source}.");
    }

    private static string Hunter(EnemyKind kind, bool echo) =>
        $"{Bestiary.Get(kind).Name}, Алтарь охоты " + (echo ? "в залах Эхо" : "в кампании");

    public static Node Enemy(EnemyKind kind)
    {
        var type = Bestiary.Get(kind);
        string advice = kind switch
        {
            EnemyKind.Guard => "Провоцирует и прикрывается блоком. Поразите весь отряд, выбрав стража основной целью.",
            EnemyKind.Hound => "Кровотечение обходит броню. Защититесь от Рваной раны или снимите кровотечение.",
            EnemyKind.Viper => "Каждая доза яда усиливает Укус. Поднимите защиту от хаоса.",
            EnemyKind.Chimera => "Вспышка вдвое сильнее по горящему герою. Защита от удара Огнём предотвращает поджог.",
            EnemyKind.Revenant => "Тиски опаснее при изломе вашей брони. Защита от Раскола предотвращает излом.",
            EnemyKind.Oracle => "Шок усиливает получаемый вами урон. Защититесь от Разряда, чтобы избежать шока.",
            EnemyKind.Leech => "Сглаз отнимает до 2 маны. Защититесь или пополните ману Ударом.",
            EnemyKind.Bear => "Сильный физический удар Молота опасен для героя с низкой бронёй. Прикройтесь барьером.",
            EnemyKind.Keeper => "Защита от Тисков или Молота накладывает излом на Ключника. Бейте физическим уроном, пока его броня ослаблена.",
            EnemyKind.Widow => "Каждая доза яда усиливает Укус и позволяет Вдове лечиться от нанесённого урона. Снимите яд.",
            EnemyKind.Kiln => "Когда Горн горит, сила его атак растёт на 40%. Избегайте приёмов с поджогом.",
            EnemyKind.Cinderling => "Вспышка наносит двойной урон по горящей цели. Усильте защиту от магии.",
            EnemyKind.Briar => "Накладывает яд и кровотечение. Защита не даёт удару открыть новую рану.",
            EnemyKind.Wisp => "Каждое состояние на герое усиливает Набат. Снимите состояния или нарастите барьер.",
            EnemyKind.Gardener => $"{type.Warning} Снимите яд.",
            EnemyKind.Ringer or EnemyKind.Smelter or EnemyKind.Astronomer or EnemyKind.Namesake or
                EnemyKind.Bran or EnemyKind.Iva or EnemyKind.Roy => type.Warning!,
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
        EnemyKind.Keeper => "Врата 4-го этажа и залы Эхо",
        EnemyKind.Widow => "Врата 8-го этажа и залы Эхо",
        EnemyKind.Kiln => "Врата 12-го этажа и залы Эхо",
        EnemyKind.Ringer => "Врата 16-го этажа и залы Эхо",
        EnemyKind.Bran or EnemyKind.Iva or EnemyKind.Roy => "Алтарь охоты в кампании и залах Эхо",
        EnemyKind.Smelter or EnemyKind.Cinderling => Atlas.Describe(District.Foundry).Name,
        EnemyKind.Gardener or EnemyKind.Briar => Atlas.Describe(District.Gardens).Name,
        EnemyKind.Astronomer or EnemyKind.Wisp => Atlas.Describe(District.Observatory).Name,
        EnemyKind.Namesake => Atlas.Describe(District.Heart).Name,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static readonly Dictionary<EventKind, Node> Rules = new()
    {
        [EventKind.EnemyMove] = new("Энергия врага", $"Обычный Удар восстанавливает 2 энергии до предела {Domain.Enemies.Enemy.MaxEnergy}. Тяжёлый приём стоит 2 энергии. Сверяйте запас с готовностью врага."),
        [EventKind.Guard] = new("Защита", "Снижает урон ударов на 75% и предотвращает новые состояния от них. Нельзя защищаться два хода подряд."),
        [EventKind.Flask] = new("Фляга", "Глоток снимает состояния, замедления и провокацию без затраты времени. Используйте его перед действием, пока доступен заряд."),
        [EventKind.Recharge] = new("Пополнение фляги", "Когда фляга неполна, каждые три убийства дают заряд. Учитывайте, что Линза отключает пополнение от убийств."),
        [EventKind.Mana] = new("Восстановление маны", "Обычный Удар возвращает ману. Пополняйте её перед дорогими умениями, учитывая доплату за срыв."),
        [EventKind.Empowered] = new("Усиление класса", "Полная шкала даёт усиление на два хода, включая текущий. Выбирайте момент по бонусам своего класса."),
        [EventKind.Barrier] = new("Барьер", "Приёмы и экипировка дают щит, который принимает урон до потери здоровья. Нарастите его перед сильной атакой или волной."),
        [EventKind.Leech] = new("Лечение в бою", $"Похищение и другие боевые эффекты вместе возвращают до {Battle.HealingPercentPerTurn}% здоровья за такт. Если этого мало, фляга лечит сверх предела."),
        [EventKind.Reflection] = new("Отражение", $"Талант «{Talents.Describe(Talent.Retribution).Name}» позволяет отвечать на удары при защите. {Talents.Describe(Talent.Retribution).Effect}"),
        [EventKind.Reaction] = new("Реакция", "Дозор, Искра и Погоня автоматически применяют связанное умение. За ход возможна одна реакция. При убийстве критом приоритет у Погони."),
        [EventKind.ReactionMissed] = new("Пропуск реакции", "Если не хватает маны, связанное умение не сработает. Оставьте запас после оплаты основной атаки."),
        [EventKind.EnemyBlocked] = new("Блок врага", "Блок снижает урон ударов на 65% до следующего действия врага. Пробейте его поддержкой «Брешь» или наносите урон ранами."),
        [EventKind.Provoked] = new("Провокация", "Ржавый страж вынуждает выбрать его основной целью. Атаки по площади по-прежнему задевают остальных врагов."),
        [EventKind.Slowed] = new("Замедление", "Приёмы замедления снижают скорость набора готовности. Действует сильнейшее замедление. Следите за временем до его окончания."),
        [EventKind.AidPower] = new("Связь оракула", "Слепой оракул усиливает удар союзника на 25%. Защита отменяет бонус, а гибель оракула разрывает связь."),
        [EventKind.AidDrain] = new("Связь голода", "При потере здоровья от удара связанного врага Вестник голода отнимает до 2 маны. Покройте урон барьером или защититесь."),
        [EventKind.AllyCleanse] = new("Очищение союзника", "Слепой оракул снимает с союзника состояния и замедления. Устраните оракула или добивайте врагов прямыми ударами."),
        [EventKind.EnemyHeal] = new("Лечение врага", $"Враг может восстановить до {Battle.HealingPercentPerTurn}% здоровья за такт. Защититесь от Кровопийцы барьером или устраните лечащего оракула."),
        [EventKind.Afflicted] = new("Состояния врага", "Приёмы накладывают излом, шок и раны. При изломе используйте физические удары, при шоке на цели усиливается любой урон."),
        [EventKind.Ailment] = new("Урон ран", $"Кровотечение, поджог и яд наносят урон со временем. Накапливайте до {Effects.PoisonCap} доз яда на одной цели."),
        [EventKind.Wound] = new("Состояния героя", "Вражеские удары могут ослабить броню, наложить шок или нанести рану. Защититесь, чтобы предотвратить новое состояние."),
        [EventKind.WoundDamage] = new("Урон от ран героя", "Кровотечение, поджог и яд продолжают наносить урон даже после гибели их источника, пока идёт бой. Учитывайте таймер раны при выборе лечения."),
        [EventKind.Cleanse] = new("Очищение героя", "Фляга снимает все состояния. Для удаления яда без глотка используйте Прижигание."),
        [EventKind.Purge] = new("Аура Чистильщика", Bestiary.Aura(Catalyst.Purifier).Effect),
        [EventKind.Harvest] = new("Сбор ран", "Отсечение сразу наносит оставшийся урон ран цели и снимает их. Применяйте его, пока на цели много свежих ран."),
        [EventKind.Extend] = new("Продление ран", $"Ловчая сеть продлевает раны на такт, до {Infusions.ExtensionLimit}. Примените её до истечения последнего такта."),
        [EventKind.Extinguish] = new("Гашение поджога", "Горнило гасит старый поджог ради усиления удара. Настой «Пепел Горна» превращает остаток поджогов в барьер."),
        [EventKind.Antidote] = new("Противоядие", $"Талант подкласса «{Talents.Describe(Ascendancy.Trapper).Name}». {PathTalents.Describe(Discipline.Antidote).Effect}"),
        [EventKind.CopiedPoison] = new("Копирование яда", $"Наденьте амулет «{Uniques.Get(UniqueId.TwinFangs).Name}». {Uniques.Get(UniqueId.TwinFangs).Effect}"),
        [EventKind.WoundSpent] = new("Расход ран", "Пепельный заслон тратит часть поджога на барьер. Для возврата маны Перегоном яда накопите хотя бы две дозы на цели."),
        [EventKind.Explosion] = new("Взрыв при гибели", "Пороховой дым взрывает горящего врага при гибели. Поджигайте и добивайте цели, пока рядом есть другие враги."),
        [EventKind.Execution] = Skill.Describe(Support.Cull),
        [EventKind.Marked] = new("Метка срыва", $"Доплатите {Battle.InterruptCost} маны при атаке, чтобы поставить метку на одно действие хранителя. Заряд один на бой, даже у парных врат."),
        [EventKind.Interrupted] = new("Срыв", "Метка отменяет тяжёлый приём хранителя. Успешный срыв также останавливает волну Пролома в этом такте."),
        [EventKind.MissedInterrupt] = new("Промах срыва", "Любое действие хранителя снимает метку. Обычный приём проходит без помех. Перед тратой заряда проверьте, хватает ли врагу энергии на тяжёлый приём."),
        [EventKind.Enrage] = new("Вторая фаза", "При половине здоровья или ниже хранитель после своего действия получает +25% силы атак. Сохраните запас здоровья для второй фазы."),
        [EventKind.ThirdPhase] = new("Третья фаза", "При четверти здоровья или ниже Горн и Звонарь могут перейти из второй фазы в третью. Следите за усилением тяжёлых приёмов."),
        [EventKind.Boost] = new("Усиление хранителя", "В третьей фазе Горн и Звонарь могут усилить Вспышку и Набат на 25% на срок до двух тактов. Учтите таймер при выборе защиты."),
        [EventKind.Resonance] = new("Резонанс", "Звонарь пустоты вдвое ослабляет часть удара, совпавшую с основным типом предыдущего приёма. Чередуйте типы урона или сбросьте резонанс защитой."),
        [EventKind.Inherit] = new("Наследование", "У парных врат Эхо выживший хранитель добавляет к ударам состояние павшего. Защита предотвращает его наложение."),
        [EventKind.DrainMana] = new("Потеря маны", "Сглаз отнимает до 2 маны, Затмение — до 3. Защита предотвращает потерю маны."),
        [EventKind.Forget] = new("Забвение", "Именник сбрасывает накопленную шкалу класса. Защититесь или сорвите Забвение, чтобы сохранить заряд."),
        [EventKind.Wave] = new("Волна Пролома", $"Каждый третий такт в Проломе волна наносит урон в размере {Crossing.WavePercent}% максимального здоровья. Барьер поглощает урон."),
        [EventKind.WaveStopped] = new("Остановка волны", "От волны Пролома спасает действующая защита или успешный срыв в этот же такт. Одной метки срыва недостаточно."),
        [EventKind.TrialBarrier] = new("Испытание Литейной", "В испытании правителей Отливка или Забвение снимает половину барьера до удара. Наложите излом на врага или защититесь."),
        [EventKind.TrialFlask] = new("Испытание садов", "В испытании правителей Цветение или Забвение отнимает заряд фляги у отравленного героя. Снимите яд или защититесь."),
        [EventKind.TrialPower] = new("Испытание Обсерватории", "В испытании правителей Затмение или Забвение усиливается на 25%, если осталось меньше 3 маны. Учтите затраты на реакцию."),
        [EventKind.Prayer] = new("Молитва перед боем", "В обычном походе с пятого этажа молитвы продаются в лавке. При входе можно потратить одну на весь бой. Если условие не наступит, молитва пропадёт."),
        [EventKind.Revived] = new("Искра жизни", "Живой герой тратит Искру и свой ход, чтобы вернуть союзнику 25% жизни. Нужно согласие обоих. Один подъём на героя за бой."),
        [EventKind.Collapse] = new("Обвал", $"Если к концу {Battle.RoundLimit}-го такта бой продолжается, герой погибает. Следите за счётчиком тактов и берегите время на добивание.")
    };

    public static IReadOnlyList<EventKind> Mechanics { get; } = Array.AsReadOnly(Rules.Keys.ToArray());
    public static Node Mechanic(EventKind kind) => Rules[kind];
}
