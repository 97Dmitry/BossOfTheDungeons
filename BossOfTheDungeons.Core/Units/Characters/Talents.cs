namespace BossOfTheDungeons.Units;

public enum Talent
{
    Vigor, Plates, Shelter, Bastion,
    Might, Edge, Crusher, Meteor,
    Agility, Precision, Ambush, Needle,
    Blight, Venom, Duration, Distill,
    Insight, Reservoir, Storm, Conduit,
    Blood, Alchemy, Harvest, Pact,
    Shieldcraft, Riposte, Heavy, Shatter, TwinBlades, Duelist,
    Corrosion, Outbreak, Conductivity, Overload, Thirst, Transfusion,

    Temper, SawEdge, SteelGrip, DeepBite, HalfSword, GreatCut,
    Fault, LongFault, Quake, DustWall, RivenEarth, Chasm,
    IronFrame, Rivets, ShieldLine, FieldRation, WarDrum, SecondWind,

    PairedFangs, ConcentrateVenom, Silk, QuickCut, ThirdFang, RedFangs,
    CrossCut, VeinTap, SilentCut, LastCut, BlackReap, Aftertaste,
    Nimble, DeadAngle, CatStep, Counterbeat, BlackSap, Syncopation,

    Spark, HotCore, FireTrail, FireWick, FireLance, Pyre,
    Arc, LongArc, Capacitor, StormShield, Cloudburst, ChainBolt,
    DeepWell, Scholar, GlassShell, Ionize, HighTide, Grounding,

    DarkInk, Saturation, LastingHex, Whisper, Twinsign, SoulSeal,
    Dimming, NightWard, QuietNight, Starfall, EndlessNight, Solstice,
    Nocturne, Spores, BlackVeil, Meditation, HollowMoon, DarkSustenance,

    Barb, Reel, Rust, Harpoon, Board, Tow,
    Cutlass, SaltWound, CheapSweep, BroadGuard, BloodyDeck, BoardingAxe,
    SeaLegs, Rigging, Scavenger, Taunt, Knuckles, PowderKeg,

    Cutpurse, Sleight, Swipe, BloodPurse, Ransack, QuickHands,
    Incense, Choke, CheapSmoke, DenseSmoke, Tar, Suffocate,
    Feather, Pockets, Scoundrel, Bread, Stiletto, Smokescreen,

    Decree, LongSentence, Prayer, GoldenEdge, JudgmentDay, SunHammer,
    Hallow, SacredGround, QuietHymn, SanctuaryLight, Purification, SilverDawn,
    Resolve, Halo, Mercy, Pilgrim, Retribution, Beacon,

    Bodkin, Broadhead, Economy, Tension, TwinShot, Sniper,
    Gust, ArrowWall, LightQuiver, Hail, RazorRain, WindTunnel,
    Archer, Hawkeye, SteadyAim, Camouflage, KillZone, FirstArrow
}

public enum Ascendancy
{
    None, Berserker, Guardian, Inquisitor,
    Assassin, Raider, Trickster,
    Elementalist, Necromancer, Occultist,
    Alchemist, EclipseWeaver, VoidCaller,
    Breaker, Corsair, Swashbuckler,
    Pickpocket, Arsonist, Acrobat,
    Templar, Justicar, Cantor,
    Marksman, Falconer, Trapper
}

public sealed record Node(string Name, string Effect);

// Either of the third-tier choices unlocks both keystones. The choices in each pair are exclusive.
public sealed record TalentBranch(string Name, Talent Root, Talent Junction,
    Talent Focus, Talent OtherFocus, Talent Keystone, Talent OtherKeystone, SkillId? Skill = null)
{
    public ImmutableArray<Talent> Nodes { get; } = [Root, Junction, Focus, OtherFocus, Keystone, OtherKeystone];
}

public sealed record TalentRule(ImmutableArray<Talent> Parents, Talent? Excludes = null,
    bool Keystone = false, CharacterClassEnum? Owner = null);

public static class Talents
{
    public const int PointsPerBranch = 4;
    public static ImmutableArray<TalentBranch> Personal(CharacterClassEnum kind) => ClassTalents.For(kind);
    public static ImmutableArray<TalentBranch> Branches { get; } =
    [
        new("Крепость", Talent.Vigor, Talent.Plates, Talent.Shelter, Talent.Shieldcraft, Talent.Bastion, Talent.Riposte),
        new("Кузня", Talent.Might, Talent.Edge, Talent.Crusher, Talent.Heavy, Talent.Meteor, Talent.Shatter),
        new("Охота", Talent.Agility, Talent.Precision, Talent.Ambush, Talent.TwinBlades, Talent.Needle, Talent.Duelist),
        new("Мор", Talent.Blight, Talent.Venom, Talent.Duration, Talent.Corrosion, Talent.Distill, Talent.Outbreak),
        new("Гроза", Talent.Insight, Talent.Reservoir, Talent.Storm, Talent.Conductivity, Talent.Conduit, Talent.Overload),
        new("Кровь", Talent.Blood, Talent.Alchemy, Talent.Harvest, Talent.Thirst, Talent.Pact, Talent.Transfusion)
    ];
    private static readonly Dictionary<Talent, TalentRule> Rules = BuildGraph();

    private static Dictionary<Talent, TalentRule> BuildGraph()
    {
        var rules = new Dictionary<Talent, TalentRule>();
        for (int i = 0; i < Branches.Length; i++)
        {
            var b = Branches[i];
            var previous = Branches[(i + Branches.Length - 1) % Branches.Length];
            var next = Branches[(i + 1) % Branches.Length];
            Register(b, [b.Root, previous.Junction, next.Junction], null);
        }
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var b in Personal(kind))
                Register(b, [b.Root], kind);
        return rules;

        void Register(TalentBranch b, ImmutableArray<Talent> parents, CharacterClassEnum? owner)
        {
            rules.Add(b.Root, new([], Owner: owner));
            rules.Add(b.Junction, new(parents, Owner: owner));
            rules.Add(b.Focus, new([b.Junction], b.OtherFocus, Owner: owner));
            rules.Add(b.OtherFocus, new([b.Junction], b.Focus, Owner: owner));
            rules.Add(b.Keystone, new([b.Focus, b.OtherFocus], b.OtherKeystone, true, owner));
            rules.Add(b.OtherKeystone, new([b.Focus, b.OtherFocus], b.Keystone, true, owner));
        }
    }

    public static TalentRule Rule(Talent talent) => Rules[talent];

    public static bool CanReach(Talent talent, IReadOnlySet<Talent> learned) =>
        Rules.TryGetValue(talent, out var rule) && !learned.Contains(talent) &&
        !(rule.Excludes is { } other && learned.Contains(other)) &&
        (rule.Parents.IsEmpty || rule.Parents.Any(learned.Contains));

    // Every edge costs one point. Search backwards to the first node we can learn now.
    public static ImmutableArray<Talent> ShortestPath(Talent goal, IReadOnlySet<Talent> learned)
    {
        var next = new Dictionary<Talent, Talent?> { [goal] = null };
        var queue = new Queue<Talent>();
        queue.Enqueue(goal);
        while (queue.TryDequeue(out var node))
        {
            if (!Rules.TryGetValue(node, out var rule) || learned.Contains(node) ||
                rule.Excludes is { } other && learned.Contains(other)) continue;
            if (CanReach(node, learned))
            {
                var path = new List<Talent>();
                for (Talent? step = node; step is { } id; step = next[id])
                    path.Add(id);
                return [.. path];
            }
            foreach (var parent in rule.Parents)
                if (next.TryAdd(parent, node)) queue.Enqueue(parent);
        }
        return [];
    }

    public static Node Describe(Talent talent) => talent switch
    {
        Talent.Vigor => new("Закалка", "+20 к здоровью."),
        Talent.Plates => new("Клёпаная сталь", "+25 к броне."),
        Talent.Shelter => new("Убежище", "+18% защиты от магии и хаоса."),
        Talent.Shieldcraft => new("Щитовик", "Со щитом получаете в начале боя барьер в размере 60% брони."),
        Talent.Bastion => new("Крепостная стена", "Здоровье ×1,25. Урон ударов −15%."),
        Talent.Riposte => new("Ответный выпад", "Удары сразу после защиты ×1,7. Защита не возвращает ману."),
        Talent.Might => new("Сила", "+6 к силе."),
        Talent.Edge => new("Заточка", "+18% урона ударами."),
        Talent.Crusher => new("Дробитель", "Физические удары накладывают излом."),
        Talent.Heavy => new("Тяжёлая рука", "+28% урона ударами с двуручным оружием."),
        Talent.Meteor => new("Метеор", "Урон ударов ×1,35. Критические удары невозможны."),
        Talent.Shatter => new("Вдребезги", "Удар расходует излом цели для урона ×1,65. Без излома урон удара ×0,85."),
        Talent.Agility => new("Ловкость", "+6 к ловкости."),
        Talent.Precision => new("Прицел", "+12% шанса критического удара."),
        Talent.Ambush => new("Засада", "+60% к множителю критического удара."),
        Talent.TwinBlades => new("Парные клинки", "С двумя одноручными клинками −1 к цене умений в мане (минимум 1)."),
        Talent.Needle => new("Игла", "Критические удары отравляют. Здоровье ×0,85."),
        Talent.Duelist => new("Дуэлянт", "Удары по одной цели ×1,35. Удары по площади ×0,7, даже если остался один враг."),
        Talent.Blight => new("Тление", "+25% урона состояниями."),
        Talent.Venom => new("Змеиная кожа", "+22% защиты от хаоса, +15% урона состояниями."),
        Talent.Duration => new("Долгое эхо", "+1 ход к вашим состояниям."),
        Talent.Corrosion => new("Едкий яд", "Отравляющие удары также накладывают излом."),
        Talent.Distill => new("Дистилляция", "Урон состояниями ×1,6. Урон ударов −25%."),
        Talent.Outbreak => new("Поветрие", "После смерти врага остатки его яда переходят ко всем живым врагам. −2 к запасу маны."),
        Talent.Insight => new("Интеллект", "+6 к интеллекту."),
        Talent.Reservoir => new("Накопитель", "+3 к запасу маны."),
        Talent.Storm => new("Грозовая жила", "Ваши удары по целям под шоком наносят ещё ×1,3 урона."),
        Talent.Conductivity => new("Шаровая молния", "Магические удары по уже горящей цели накладывают шок."),
        Talent.Conduit => new("Проводник", "Барьер в начале боя: 40% здоровья. Броня равна нулю."),
        Talent.Overload => new("Перегрузка", "Цена умений в мане +1. При полном запасе удар тратящего ману умения ×1,6."),
        Talent.Blood => new("Пульс", "+10 к здоровью, +8% урона ударами."),
        Talent.Alchemy => new("Алхимия", "Фляга лечит ещё 15% максимума здоровья."),
        Talent.Harvest => new("Жатва", "Убийство восстанавливает 6% здоровья."),
        Talent.Thirst => new("Жажда", "Удары по кровоточащим целям похищают ещё 16% нанесённого урона."),
        Talent.Pact => new("Клятва", "Удары похищают 15% нанесённого урона. Фляга больше не лечит."),
        Talent.Transfusion => new("Переливание", "Вместо лечения фляга даёт столько же барьера. Так можно накопить до 60% максимального здоровья."),
        _ => ClassTalents.Describe(talent)
    };

    public static Ascendancy[] Paths(CharacterClassEnum heroClass) => heroClass switch
    {
        CharacterClassEnum.Warrior => [Ascendancy.Berserker, Ascendancy.Guardian, Ascendancy.Inquisitor],
        CharacterClassEnum.Shadow => [Ascendancy.Assassin, Ascendancy.Raider, Ascendancy.Trickster],
        CharacterClassEnum.Mage => [Ascendancy.Elementalist, Ascendancy.Necromancer, Ascendancy.Occultist],
        CharacterClassEnum.ShadowMage => [Ascendancy.Alchemist, Ascendancy.EclipseWeaver, Ascendancy.VoidCaller],
        CharacterClassEnum.Rogue => [Ascendancy.Breaker, Ascendancy.Corsair, Ascendancy.Swashbuckler],
        CharacterClassEnum.Thief => [Ascendancy.Pickpocket, Ascendancy.Arsonist, Ascendancy.Acrobat],
        CharacterClassEnum.Paladin => [Ascendancy.Templar, Ascendancy.Justicar, Ascendancy.Cantor],
        CharacterClassEnum.Ranger => [Ascendancy.Marksman, Ascendancy.Falconer, Ascendancy.Trapper],
        _ => throw new ArgumentOutOfRangeException(nameof(heroClass))
    };

    public static Node Describe(Ascendancy path) => path switch
    {
        Ascendancy.Berserker => new("Берсерк", "При здоровье не выше 50% урон ударов ×1,65, похищение 15%."),
        Ascendancy.Guardian => new("Страж", "Защита отражает 70% исходной силы атак чистым уроном."),
        Ascendancy.Inquisitor => new("Инквизитор", "Удары обходят броню и сопротивления врагов с состояниями."),
        Ascendancy.Assassin => new("Ассасин", "Первый удар по невредимой цели всегда критический, если крит возможен."),
        Ascendancy.Raider => new("Налётчик", "Обычная атака и защита дают ещё 2 маны. +15% урона ударами."),
        Ascendancy.Trickster => new("Плут", "25% урона от ваших состояний переходят в барьер (до 50% здоровья)."),
        Ascendancy.Elementalist => new("Стихийник", "Поджог накладывает шок, шок вызывает поджог."),
        Ascendancy.Necromancer => new("Некромант", "За каждый эффект урона на враге, включая каждый яд, +16% урона ударами."),
        Ascendancy.Occultist => new("Оккультист", "Урон состояниями ×1,45. Каждый удар хаосом отравляет."),
        Ascendancy.Alchemist => new("Алхимик", "Удары по отравленной цели ×1,3."),
        Ascendancy.EclipseWeaver => new("Ткач затмений", "Удар хаосом по кровоточащей, горящей или отравленной цели накладывает шок."),
        Ascendancy.VoidCaller => new("Зовущий пустоту", "Если на одной из целей уже есть два разных состояния, приём даёт 10% здоровья в виде барьера."),
        Ascendancy.Breaker => new("Взломщик", "Удары по цели с изломом игнорируют защиту и блок."),
        Ascendancy.Corsair => new("Корсар", "Против кровоточащей цели +25 п. п. к шансу крита, если крит возможен."),
        Ascendancy.Swashbuckler => new("Дуэлянт", "Чередуйте ручные атаки по одной цели. При смене приёма удары ×1,35."),
        Ascendancy.Pickpocket => new("Карманник", "Если после оплаты осталось не больше половины маны, удары ×1,3."),
        Ascendancy.Arsonist => new("Поджигатель", "Удар по отравленной цели также поджигает её."),
        Ascendancy.Acrobat => new("Акробат", "Первый крит за ход даёт барьер в 14% здоровья."),
        Ascendancy.Templar => new("Храмовник", "Защита даёт барьер в 16% здоровья до реакции и ответов врагов."),
        Ascendancy.Justicar => new("Вершитель", "Удары по целям под шоком поджигают их."),
        Ascendancy.Cantor => new("Кантор", "Аура занимает на 1 ману меньше и даёт +20% урона ударами."),
        Ascendancy.Marksman => new("Снайпер", "Повторный выбор цели ручной атакой пробивает её броню и сопротивления."),
        Ascendancy.Falconer => new("Сокольник", "В атаках по площади удары по выбранной цели ×1,45."),
        Ascendancy.Trapper => new("Зверолов", "Удары по кровоточащим целям отравляют их."),
        _ => new("Без специализации", "Победите первого хранителя на этаже 4.")
    };
}
