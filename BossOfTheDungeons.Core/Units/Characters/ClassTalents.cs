using static BossOfTheDungeons.Units.Talent;

namespace BossOfTheDungeons.Units;

// Static changes to a cast are compiled into its plan. Conditional effects are
// checked by the resolver at their actual trigger (hit, tick or death).
internal struct SkillTraining
{
    public int Hit, Wounds, Critical, Barrier, Leech, Discount, Duration;
    private int _marks;
    public readonly bool Adds(Status status) => (_marks & (1 << (int)status)) != 0;
    public void Add(Status status) => _marks |= 1 << (int)status;
    public void Merge(SkillTraining change)
    {
        Hit += change.Hit;
        Wounds += change.Wounds;
        Critical += change.Critical;
        Barrier += change.Barrier;
        Leech += change.Leech;
        Discount += change.Discount;
        Duration += change.Duration;
        _marks |= change._marks;
    }
}

internal static class ClassTalents
{
    private sealed record Entry(Talent Id, string Name, string Effect, SkillTraining Changes = default);
    private static readonly Dictionary<Talent, Entry> Entries = [];
    private static readonly Dictionary<CharacterClassEnum, ImmutableArray<TalentBranch>> Trees = new()
    {
        [CharacterClassEnum.Warrior] =
        [
            Branch(SkillId.SteelStrike,
                Hit(Temper, "Закалённое лезвие", 16), Wounds(SawEdge, "Зазубрины", 35),
                Cheap(SteelGrip, "Хват"), Drain(DeepBite, "До кости", 14),
                new(HalfSword, "Полумеч", "Игнорирует защиту цели."),
                new(GreatCut, "Рассечение", "Удары по кровоточащей цели ×1,25, с двуручным оружием ×1,65.")),
            Branch(SkillId.Sunder,
                Hit(Fault, "Разлом плит", 15), Longer(LongFault, "Глубокая трещина"),
                Mark(Quake, "Сотрясение", Status.Shock, "Накладывает шок."),
                Shield(DustWall, "Стена пыли", 9),
                Mark(RivenEarth, "Осколки камня", Status.Bleed, "Открывает кровотечение."),
                new(Chasm, "Провал", "Удары по выбранной цели ×1,55.")),
            Style("Ярость",
                new(IronFrame, "Мускулы", "+4 к силе."), new(Rivets, "Заклёпки", "+20 к броне."),
                new(ShieldLine, "Строй", "Защита даёт барьер в 9% здоровья. Со щитом добавляет 20% брони к барьеру."),
                new(FieldRation, "Передышка", "Обычный Удар похищает 25% урона."),
                new(WarDrum, "Барабан", "+1 ярости за атаку не базовым приёмом."),
                new(SecondWind, "Второе дыхание", "Во время Натиска каждая ручная атака лечит на 9% здоровья."))
        ],
        [CharacterClassEnum.Shadow] =
        [
            Branch(SkillId.DoubleStrike,
                Hit(PairedFangs, "Клыки", 12), Wounds(ConcentrateVenom, "Вытяжка", 28),
                Longer(Silk, "Липкий яд"), Cheap(QuickCut, "На бегу"),
                new(ThirdFang, "Третий клык", "Ещё один удар. Сила каждого удара и его ран ×0,82."),
                Mark(RedFangs, "Рваный след", Status.Bleed, "Заодно открывает кровотечение.")),
            Branch(SkillId.Harvest,
                Hit(CrossCut, "Накрест", 16), Drain(VeinTap, "Вскрытие", 12),
                Cheap(SilentCut, "Тихий взмах"), Crit(LastCut, "Слабое место", 22),
                new(BlackReap, "Чёрная жатва", "Собранный остаток урона ран ×1,4."),
                new(Aftertaste, "Послевкусие", "Получаете весь остаток урона и сохраняете раны цели на один тик.")),
            Style("Темп",
                new(Nimble, "Ловкие пальцы", "+4 к ловкости."), new(DeadAngle, "Мёртвый угол", "+8 п. п. шанса крита."),
                new(CatStep, "Кошачий шаг", "Первый крит за ход возвращает 2 маны."),
                new(Counterbeat, "Затакт", "+1 темпа при смене ручной атаки."),
                new(BlackSap, "Чёрный сок", "Яд всех умений сильнее на 30%."),
                new(Syncopation, "Синкопа", "При смене ручной атаки её удары ×1,25."))
        ],
        [CharacterClassEnum.Mage] =
        [
            Branch(SkillId.FireBall,
                Hit(Spark, "Всполох", 16), Wounds(HotCore, "Жар ядра", 35),
                new(FireTrail, "Огненный след", "Состояния длятся на ход дольше. У Оккультиста удар становится хаосом и наносит ×0,8 урона.",
                    new() { Duration = 1 }), Cheap(FireWick, "Фитиль"),
                new(FireLance, "Огненное копьё", "Шар бьёт только выбранную цель. Удары ×1,65."),
                new(Pyre, "Погребальный костёр", "Смерть под поджогом Шара наносит всем остальным 16% здоровья павшего хаосом.")),
            Branch(SkillId.Storm,
                Hit(Arc, "Вольтова дуга", 18), Longer(LongArc, "Поляризация"),
                Cheap(Capacitor, "Накопитель"), Shield(StormShield, "Грозовой купол", 8),
                Mark(Cloudburst, "Шаровая молния", Status.Burn, "Поджигает все цели."),
                new(ChainBolt, "Повторный разряд", "Удары по целям уже под шоком ×1,6.")),
            Style("Прилив",
                new(DeepWell, "Колодец маны", "+2 к мане."), new(Scholar, "Книжник", "+4 к интеллекту."),
                new(GlassShell, "Стеклянный панцирь", "Барьер в 8% здоровья за каждый приём ценой от 3 маны."),
                new(Ionize, "Ионизация", "+1 заряд за ход, если приёмы потратили ману."),
                new(HighTide, "Девятый вал", "Во время Прилива все удары ×1,35."),
                new(Grounding, "Заземление", "Приём по цели уже под шоком возвращает 2 маны один раз за применение."))
        ],
        [CharacterClassEnum.ShadowMage] =
        [
            Branch(SkillId.Hex,
                Wounds(DarkInk, "Тёмные чернила", 30), Hit(Saturation, "Пропитка", 14),
                Longer(LastingHex, "Долгое проклятье"), Cheap(Whisper, "Шёпот"),
                new(Twinsign, "Двойной знак", "Накладывает вторую дозу яда с каждым отравляющим ударом."),
                Shield(SoulSeal, "Печать души", 14)),
            Branch(SkillId.Nightfall,
                Hit(Dimming, "Угасание", 16), Shield(NightWard, "Полог ночи", 6),
                Cheap(QuietNight, "Тишина"), Crit(Starfall, "Звездопад", 20),
                Mark(EndlessNight, "Вечная ночь", Status.Poison, "Отравляет всех врагов."),
                new(Solstice, "Солнцестояние", "Удары по целям с двумя разными состояниями ×1,5.")),
            Style("Сумрак",
                new(Nocturne, "Ноктюрн", "+5 к интеллекту."), new(Spores, "Мицелий", "+18% к урону ранами."),
                new(BlackVeil, "Чёрная вуаль", "Каждая цель, получившая урон от тика ран или Отсечения, даёт барьер в 5% здоровья."),
                new(Meditation, "Медитация", "+1 сумрака за защиту."),
                new(HollowMoon, "Полая луна", "Удары хаосом по отравленным ×1,35."),
                new(DarkSustenance, "Ночная трапеза", "Тики ран и Отсечение лечат на 18% нанесённого ими урона."))
        ],
        [CharacterClassEnum.Rogue] =
        [
            Branch(SkillId.Hook,
                Hit(Barb, "Остриё", 15), Longer(Reel, "Натянутая цепь"),
                Mark(Rust, "Ржавчина", Status.Poison, "Отравляет цель."), Crit(Harpoon, "Гарпун", 20),
                new(Board, "Абордаж", "Удары по целям в блоке или с изломом ×1,45."),
                Shield(Tow, "Буксир", 14)),
            Branch(SkillId.Sweep,
                Hit(Cutlass, "Тесак", 16), Wounds(SaltWound, "Соль на рану", 35),
                Cheap(CheapSweep, "Малый замах"), Shield(BroadGuard, "Широкая стойка", 8),
                Mark(BloodyDeck, "Кровавая палуба", Status.Fracture, "Накладывает излом."),
                new(BoardingAxe, "Топор боцмана", "Удары по выбранной цели ×1,55.")),
            Style("Напор",
                new(SeaLegs, "Крепкие ноги", "+4 к силе."), new(Rigging, "Такелаж", "+5 к ловкости."),
                new(Scavenger, "Мародёр", "+25 п. п. шанса крита по цели с изломом."),
                new(Taunt, "Провокация", "+2 напора за защиту."),
                new(Knuckles, "Кастет", "Обычный Удар ×1,65 и пробивает блок."),
                new(PowderKeg, "Пороховая бочка", "Смерть кровоточащей цели наносит остальным 16% её здоровья хаосом."))
        ],
        [CharacterClassEnum.Thief] =
        [
            Branch(SkillId.Filch,
                Hit(Cutpurse, "Срезать кошель", 16), Crit(Sleight, "Ловкость рук", 12),
                Mark(Swipe, "Порез", Status.Bleed, "Открывает кровотечение."), Drain(BloodPurse, "Доля", 15),
                new(Ransack, "Обыск", "Удары по цели с состоянием ×1,45."),
                new(QuickHands, "Быстрые руки", "Ещё один удар. Сила каждого удара и его ран ×0,7.")),
            Branch(SkillId.Smoke,
                Wounds(Incense, "Благовония", 35), Hit(Choke, "Удушье", 14),
                Cheap(CheapSmoke, "Щепоть"), Shield(DenseSmoke, "Густая завеса", 8),
                Mark(Tar, "Смоляная смесь", Status.Burn, "Поджигает все цели."),
                new(Suffocate, "Без воздуха", "Удары по уже отравленным ×1,55.")),
            Style("Хитрость",
                new(Feather, "Пёрышко", "+4 к ловкости."), new(Pockets, "Тайники", "+2 к мане."),
                new(Scoundrel, "Плутовство", "+1 хитрости за крит, один раз за ход."),
                new(Bread, "Чужой паёк", "Ручная атака лечит на 6% здоровья, если после оплаты осталось не больше половины маны."),
                new(Stiletto, "Стилет", "Критические удары накладывают кровотечение."),
                new(Smokescreen, "Исчезновение", "Барьер в 12% здоровья за приём, после оплаты которого осталось не больше половины маны."))
        ],
        [CharacterClassEnum.Paladin] =
        [
            Branch(SkillId.Smite,
                Hit(Decree, "Указ", 16), Longer(LongSentence, "Долгий приговор"),
                Cheap(Prayer, "Короткая молитва"), Drain(GoldenEdge, "Золотая кромка", 14),
                Mark(JudgmentDay, "Судный день", Status.Burn, "Поджигает цель."),
                new(SunHammer, "Молот солнца", "При барьере удары ×1,4.")),
            Branch(SkillId.Sanctuary,
                Hit(Hallow, "Ореол", 16), Shield(SacredGround, "Святая земля", 6),
                Cheap(QuietHymn, "Тихий гимн"), Crit(SanctuaryLight, "Сияние", 18),
                Mark(Purification, "Очищение", Status.Shock, "Накладывает шок на все цели."),
                new(SilverDawn, "Серебряный рассвет", "Удары после защиты ×1,65.")),
            Style("Вера",
                new(Resolve, "Решимость", "+16 к здоровью."), new(Halo, "Нимб", "Начинаете бой с барьером в 12% здоровья."),
                new(Mercy, "Милость", "Удары по целям под шоком похищают 12% урона."),
                new(Pilgrim, "Паломник", "+1 веры за защиту."),
                new(Retribution, "Воздаяние", "Защита отражает ещё 45% силы каждого удара."),
                new(Beacon, "Маяк", "Удары при барьере ×1,22."))
        ],
        [CharacterClassEnum.Ranger] =
        [
            Branch(SkillId.Pin,
                Hit(Bodkin, "Шило", 16), Wounds(Broadhead, "Лунный наконечник", 35),
                Cheap(Economy, "Запас стрел"), Crit(Tension, "Тугая тетива", 20),
                new(TwinShot, "Раздвоенная стрела", "Ещё один удар. Сила каждого удара и его ран ×0,7."),
                new(Sniper, "Снайпер", "При повторном выборе цели удары игнорируют её защиту.")),
            Branch(SkillId.Volley,
                Hit(Gust, "Порыв", 16), Shield(ArrowWall, "Стена стрел", 6),
                Cheap(LightQuiver, "Лёгкий колчан"), Crit(Hail, "Град", 20),
                Mark(RazorRain, "Режущий дождь", Status.Bleed, "Открывает кровотечение у всех врагов."),
                new(WindTunnel, "Коридор ветра", "Удары по остальным целям ×1,6.")),
            Style("Прицел",
                new(Archer, "Лучник", "+5 к ловкости."), new(Hawkeye, "Зоркий глаз", "+35 п. п. множителя крита."),
                new(SteadyAim, "Пристрелка", "+1 прицела при повторном выборе цели."),
                new(Camouflage, "Маскировка", "Смена цели даёт барьер в 10% здоровья."),
                new(KillZone, "Зона поражения", "Удары по повторно выбранной цели ×1,25."),
                new(FirstArrow, "Первая стрела", "Удары по целям с полным здоровьем накладывают яд."))
        ]
    };

    public static ImmutableArray<TalentBranch> For(CharacterClassEnum kind) => Trees[kind];
    public static Node Describe(Talent id) => Entries.TryGetValue(id, out var entry)
        ? new(entry.Name, entry.Effect) : throw new ArgumentOutOfRangeException(nameof(id));

    public static SkillTraining Training(Character hero, SkillId skill, Talent? next)
    {
        if (!hero.Profile.StartsWith(skill)) return default;
        var branch = Trees[hero.Class][hero.Profile.First == skill ? 0 : 1];
        SkillTraining result = default;
        foreach (var id in branch.Nodes)
        {
            if (id != next && !hero.Has(id)) continue;
            result.Merge(Entries[id].Changes);
        }
        return result;
    }

    private static TalentBranch Branch(SkillId id, Entry root, Entry junction, Entry a, Entry b, Entry c, Entry d) =>
        Register(Skill.Get(id).Name, id, root, junction, a, b, c, d);

    private static TalentBranch Style(string name, Entry root, Entry junction, Entry a, Entry b, Entry c, Entry d) =>
        Register(name, null, root, junction, a, b, c, d);

    private static TalentBranch Register(string name, SkillId? skill, Entry root, Entry junction, Entry a, Entry b,
        Entry c, Entry d)
    {
        foreach (var entry in new[] { root, junction, a, b, c, d }) Entries.Add(entry.Id, entry);
        return new(name, root.Id, junction.Id, a.Id, b.Id, c.Id, d.Id, skill);
    }

    private static Entry Hit(Talent id, string name, int percent) =>
        new(id, name, $"Сила ударов +{percent}%.", new() { Hit = percent });
    private static Entry Wounds(Talent id, string name, int percent) =>
        new(id, name, $"Урон от наложенных приёмом ран +{percent}%.", new() { Wounds = percent });
    private static Entry Longer(Talent id, string name) =>
        new(id, name, "Состояния длятся на ход дольше.", new() { Duration = 1 });
    private static Entry Cheap(Talent id, string name) =>
        new(id, name, "Стоимость −1 маны, минимум 1.", new() { Discount = 1 });
    private static Entry Drain(Talent id, string name, int percent) =>
        new(id, name, $"Похищает {percent}% урона ударов.", new() { Leech = percent });
    private static Entry Crit(Talent id, string name, int percent) =>
        new(id, name, $"+{percent} п. п. шанса критического удара.", new() { Critical = percent });
    private static Entry Shield(Talent id, string name, int percent) =>
        new(id, name, $"Барьер в {percent}% здоровья один раз за применение.", new() { Barrier = percent });
    private static Entry Mark(Talent id, string name, Status status, string effect)
    {
        SkillTraining changes = default;
        changes.Add(status);
        return new(id, name, effect, changes);
    }
}
