using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Domain.Heroes;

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
    Spark, HotCore, FireTrail, FireWick, FireLance, Pyre,
    Arc, Scholar, Capacitor, StormShield, Cloudburst, SpellPierce,
    Decree, Blessing, Prayer, GoldenEdge, JudgmentDay, SunHammer,
    DarkInk, Nocturne, Whisper, NightWard, HollowMoon, SoulSeal,
    Alloy, Prismatic, Flux, Refraction, Spectrum, Fusion,

    Barb, SaltWound, RedFangs, Stiletto, PowderKeg, BloodTrail,
    Tinder, Bellows, Tar, Scorch, KindledLife, BurnThrough,
    VenomSac, Spores, Envenom, FirstArrow, BlackSap, Twinsign,
    Static, Insulation, ChargedEdge, Mercy, Grounding, ChainBolt,
    Fault, RivetBreaker, Rust, Scavenger, Board, Splinter,
    CrossCut, Saturation, BlackVeil, VeinTap, Solstice, DarkSustenance,

    Bodkin, Tension, Economy, QuickCut, Executioner, Isolation,
    Gust, WideArc, CheapSweep, BroadGuard, Chasm, WindTunnel,
    Flurry, DeadAngle, Silk, QuickHands, ThirdFang, FollowThrough,
    Nimble, Footwork, Counterbeat, Sidestep, Syncopation, Cadence,
    Archer, Hawkeye, SteadyAim, Camouflage, KillZone, Sniper,
    Reflex, Preparation, ReflexWard, ReflexDrain, Rejoinder, ReflexFocus,

    IronFrame, Rivets, ShieldLine, Buckler, Retribution, IronWall,
    Haft, Counterweight, HeavyGuard, CrushArmor, Cleave, GiantSlayer,
    Balance, PairedFangs, Parry, OpenVeins, TwinFocus, TwinDrain,
    Resolve, Halo, GlassShell, WardFocus, Beacon, LastBastion,
    DeepWell, WarCry, Ionize, Meditation, HighTide, SecondWind,
    Pockets, Frugality, Bread, Scoundrel, Smokescreen, EmptyWell,

    WeaponSparks, PotentWounds, FractureIgnition, VenomFocus, MagicToFire, BurnToPoison,
    Fleet, SteadyStride, LightStep, BarrierStride, Haste, LingeringChill,

    Spearhead, LongShaft, PlantSpear, PenetratingThrust, HaltCharge, KeepDistance,
    RamHead, OakBeam, GateHook, ShoulderPad, DriveWedge, OpenGates,
    Lint, Tourniquet, HotIron, Suture, FieldSurgeon, BloodForBlood,
    Drill, ElbowRoom, Advance, RearRank, HoldLine, WheelRank,
    Headsman, HoneAxe, KneelingBlow, LeatherApron, LastStroke, CollectDue,
    MilkFang, HollowFang, BindingVenom, Serum, ViperGrip, SpitVenom,
    Lancet, Basin, MedicinalLeech, VeinNeedle, TaintedBlood, Antivenom,
    Alembic, Condenser, Distillate, Residue, DoubleBoil, CausticVapour,
    SoftSoles, BlindSpot, SilenceVictim, FollowScent, CatchAlone, CutPurse,
    Mortar, FineGrind, Sulphur, Lime, FlashPowder, StingingDust,
    CopperRod, WindCoil, EarthWire, ChargeCoil, StolenCharge, ArcingBolt,
    Firebox, Draught, AshBed, KilnMouth, TemperInFire, BellowsBlast,
    SandGlass, Blowpipe, MirrorShard, Lenses, GlassDagger, MirrorCoat,
    CopperPlate, Engrave, Mnemonic, RunePair, RunicSeal, SpellWeave,
    PageMark, BookIndex, Margin, Gloss, ExpensiveInk, ReadAloud,
    CurseSeal, IllOmen, WasteAway, WitchMark, Condemnation, FinalClause,
    Parchment, Debt, Lender, Collateral, Usury, PoundOfFlesh,
    LampWick, OilJar, BlueFlame, BlackSmoke, WatchLight, BeaconFire,
    CipherInk, ReedPen, Palimpsest, FinePrint, EraseName, ReadBetween,
    Wax, Votive, WindingSheet, Procession, WidowsMite, Extinguish,
    PickHead, StoneGrip, RockSeam, RockDust, RockFall, Undermine,
    SmithArm, SmithTongs, Overhand, ShortGrip, ColdHammer, DropHammer,
    FlankStep, ShortSword, ClimbWall, TripWire, RearAttack, TurnFlank,
    Cleaver, BrokenRanks, WideSwing, Pursue, Reap, Scatter,
    Wrestler, Clincher, FeintStep, BodyLock, PinDown, HipThrow,
    BootKnife, FalseHeel, SpringBlade, UnderRibs, CheapShot, CutThroat,
    Wire, WardedLock, SkeletonKey, FileTeeth, BypassLock, SilentHinge,
    Knucklebones, HouseStake, SideBet, PalmDice, Jackpot, BuyBack,
    BrassKnuckles, RolledSleeves, Shove, Jab, OpenBrawl, StrikeAgain,
    Lining, Stash, SpareBlade, SpareFlask, HiddenPocket, DebtCollector,
    Bandage, HerbPouch, Poultice, Compress, NightShift, MercifulHand,
    Mail, Quilt, Collar, Gauntlet, CloseVisor, BraceMail,
    ChoirBoy, TuningFork, Bass, Treble, Soloist, ChoirAnswer,
    Watchman, WatchBell, Sentinel, Pavise, TrialByCombat, NightWatch,
    Witness, Reliquary, Penance, Absolution, Oathkeeper, Oathbreaker,
    BowStave, BowString, FullDraw, SnapShot, TakeAim, SecondArrow,
    Quiver, Fletching, Broadhead, FireArrow, Hail, FindArrow,
    Snare, Bait, WolfPit, PoisonBait, BarbedWire, Deadfall,
    Scout, Spyglass, Lookout, Footprint, FirstShot, HuntLeader,
    HuntingBlind, CamouflageNet, HoldBreath, FiringSlit, Crossfire, PickOff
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
    Talent Focus, Talent OtherFocus, Talent Keystone, Talent OtherKeystone)
{
    public ImmutableArray<Talent> Nodes { get; } = [Root, Junction, Focus, OtherFocus, Keystone, OtherKeystone];
}

public sealed record TalentRule(ImmutableArray<Talent> Parents, Talent? Excludes = null, bool Keystone = false);

public static partial class Talents
{
    public const int PointsPerBranch = 4;
    internal static TalentBranch Initiative { get; } =
        new("Инициатива", Fleet, SteadyStride, LightStep, BarrierStride, Haste, LingeringChill);

    public static ImmutableArray<TalentBranch> Branches { get; } =
    [
        new("Здоровье и броня", Vigor, Plates, Shelter, Shieldcraft, Bastion, Riposte),
        new("Сила и удары", Might, Edge, Crusher, Heavy, Meteor, Shatter),
        new("Критические удары", Agility, Precision, Ambush, TwinBlades, Needle, Duelist),
        new("Урон от состояний", Blight, Venom, Duration, Corrosion, Distill, Outbreak),
        new("Интеллект и мана", Insight, Reservoir, Storm, Conductivity, Conduit, Overload),
        new("Лечение и фляги", Blood, Alchemy, Harvest, Thirst, Pact, Transfusion),

        new("Физический урон", Temper, SawEdge, SteelGrip, DeepBite, HalfSword, GreatCut),
        new("Урон огнём", Spark, HotCore, FireTrail, FireWick, FireLance, Pyre),
        new("Магический урон", Arc, Scholar, Capacitor, StormShield, Cloudburst, SpellPierce),
        new("Святой урон", Decree, Blessing, Talent.Prayer, GoldenEdge, JudgmentDay, SunHammer),
        new("Урон хаосом", DarkInk, Nocturne, Whisper, NightWard, HollowMoon, SoulSeal),
        new("Смешанный урон", Alloy, Prismatic, Flux, Refraction, Spectrum, Fusion),

        new("Кровотечение", Barb, SaltWound, RedFangs, Stiletto, PowderKeg, BloodTrail),
        new("Поджог", Tinder, Bellows, Tar, Scorch, KindledLife, BurnThrough),
        new("Отравление", VenomSac, Spores, Envenom, FirstArrow, BlackSap, Twinsign),
        new("Шок", Static, Insulation, ChargedEdge, Mercy, Grounding, ChainBolt),
        new("Излом брони", Fault, RivetBreaker, Rust, Scavenger, Board, Splinter),
        new("Сочетания состояний", CrossCut, Saturation, BlackVeil, VeinTap, Solstice, DarkSustenance),
        new("Огонь и яд", WeaponSparks, PotentWounds, FractureIgnition, VenomFocus, MagicToFire, BurnToPoison),

        new("Одиночная цель", Bodkin, Tension, Economy, QuickCut, Executioner, Isolation),
        new("Удары по площади", Gust, WideArc, CheapSweep, BroadGuard, Chasm, WindTunnel),
        new("Серия попаданий", Flurry, DeadAngle, Silk, QuickHands, ThirdFang, FollowThrough),
        new("Смена приёмов", Nimble, Footwork, Counterbeat, Sidestep, Syncopation, Cadence),
        new("Выбор цели", Archer, Hawkeye, SteadyAim, Camouflage, KillZone, Sniper),
        new("Реакции", Reflex, Preparation, ReflexWard, ReflexDrain, Rejoinder, ReflexFocus),

        Initiative,
        new("Бой со щитом", IronFrame, Rivets, ShieldLine, Buckler, Retribution, IronWall),
        new("Двуручное оружие", Haft, Counterweight, HeavyGuard, CrushArmor, Cleave, GiantSlayer),
        new("Два клинка", Balance, PairedFangs, Parry, OpenVeins, TwinFocus, TwinDrain),
        new("Барьер", Resolve, Halo, GlassShell, WardFocus, Beacon, LastBastion),
        new("Усиление класса", DeepWell, WarCry, Ionize, Meditation, HighTide, SecondWind),
        new("Расход маны", Pockets, Frugality, Bread, Scoundrel, Smokescreen, EmptyWell),
        .. TalentSchools.Branches
    ];

    public static ImmutableArray<TalentArea> Areas { get; } = BuildAreas();
    private static readonly Dictionary<Talent, TalentArea> AreaByRoot =
        Areas.SelectMany(area => area.Branches.Select(b => (b.Root, area))).ToDictionary(t => t.Root, t => t.area);
    private static readonly Dictionary<Talent, ImmutableArray<TalentBranch>> Links = BuildLinks();
    private static readonly Dictionary<Talent, TalentRule> Rules = BuildGraph();

    private static Dictionary<Talent, TalentRule> BuildGraph()
    {
        var rules = new Dictionary<Talent, TalentRule>();
        foreach (var b in Branches)
        {
            rules.Add(b.Root, new([]));
            var entries = Neighbours(b).SelectMany(link => new[] { link.Keystone, link.OtherKeystone });
            rules.Add(b.Junction, new([b.Root, .. entries]));
            rules.Add(b.Focus, new([b.Junction], b.OtherFocus));
            rules.Add(b.OtherFocus, new([b.Junction], b.Focus));
            rules.Add(b.Keystone, new([b.Focus, b.OtherFocus], b.OtherKeystone, true));
            rules.Add(b.OtherKeystone, new([b.Focus, b.OtherFocus], b.Keystone, true));
        }
        return rules;
    }

    public static TalentRule Rule(Talent talent) => Rules[talent];

    public static bool CanReach(Talent talent, IReadOnlySet<Talent> learned) =>
        Rules.TryGetValue(talent, out var rule) && !learned.Contains(talent) &&
        !(rule.Excludes is { } other && learned.Contains(other)) &&
        (rule.Parents.IsEmpty || rule.Parents.Any(learned.Contains));

    public static Node Describe(Talent talent) => talent switch
    {
        Talent.Vigor => new("Выносливость", "+20 к здоровью."),
        Talent.Plates => new("Клёпаная сталь", "+25 к броне."),
        Talent.Shelter => new("Убежище", "+18 п. п. к сопротивлению магии и хаосу."),
        Talent.Shieldcraft => new("Щитовик", "Если надет щит, в начале боя вы получаете барьер на 60% брони."),
        Talent.Bastion => new("Крепостная стена", "Здоровье ×1,25. Урон ударов −15%."),
        Talent.Riposte => new("Ответный выпад", "После защиты удары следующей ручной атаки ×1,7. Защита не возвращает ману."),
        Talent.Might => new("Сила", "+6 к силе."),
        Talent.Edge => new("Заточка", "+18% урона ударами."),
        Talent.Crusher => new("Дробитель", "Физические удары накладывают излом."),
        Talent.Heavy => new("Тяжёлая рука", "+28% урона ударами с двуручным оружием."),
        Talent.Meteor => new("Метеор", "Урон ударов ×1,35. Критических ударов больше нет."),
        Talent.Shatter => new("Вдребезги", "Удар по цели с изломом наносит в 1,65 раза больше урона и снимает излом. Без излома урон ×0,85."),
        Talent.Agility => new("Ловкость", "+6 к ловкости."),
        Talent.Precision => new("Прицел", "+12 п. п. к шансу критического удара."),
        Talent.Ambush => new("Удар исподтишка", "+60 п. п. к множителю критического удара."),
        Talent.TwinBlades => new("Парные клинки", "С двумя одноручными клинками −1 к цене умений в мане (минимум 1)."),
        Talent.Needle => new("Игла", "Критические удары отравляют. Здоровье ×0,85."),
        Talent.Duelist => new("Поединок", "Удары по одной цели ×1,35. Удары по площади ×0,7, даже если остался один враг."),
        Talent.Blight => new("Тление", "+25% урона от состояний."),
        Talent.Venom => new("Змеиная кожа", "+22 п. п. к сопротивлению хаосу. Урон от состояний +15%."),
        Talent.Duration => new("Долгое эхо", "Состояния от ваших ударов длятся на такт дольше."),
        Talent.Corrosion => new("Едкий яд", "Отравляющие удары также накладывают излом."),
        Talent.Distill => new("Дистилляция", "Урон от состояний ×1,6. Урон ударов −25%."),
        Talent.Outbreak => new("Поветрие", "После гибели врага все уцелевшие получают оставшиеся на нём дозы яда. Запас маны −2."),
        Talent.Insight => new("Интеллект", "+6 к интеллекту."),
        Talent.Reservoir => new("Накопитель", "+3 к запасу маны."),
        Talent.Storm => new("Грозовая жила", "Удары по целям под шоком ×1,3."),
        Talent.Conductivity => new("Шаровая молния", "Удары с магическим, огненным или святым уроном накладывают шок на горящие цели."),
        Talent.Conduit => new("Проводник", "В начале боя барьер на 40% здоровья. Броня равна нулю."),
        Talent.Overload => new("Перегрузка", "Умения стоят на 1 ману больше. При полном запасе маны перед оплатой удары ×1,6."),
        Talent.Blood => new("Пульс", "+10 к здоровью, +8% урона ударами."),
        Talent.Alchemy => new("Алхимия", "Фляга дополнительно восстанавливает 15% максимального здоровья."),
        Talent.Harvest => new("Жатва", "Убийство восстанавливает 6% здоровья."),
        Talent.Thirst => new("Жажда", "Удары по кровоточащим целям похищают ещё 16% нанесённого урона."),
        Talent.Pact => new("Клятва", "Удары похищают 15% нанесённого урона. Фляга больше не лечит."),
        Talent.Transfusion => new("Переливание", "Вместо лечения фляга даёт столько же барьера. Так можно накопить до 60% максимального здоровья."),
        Temper => new("Закалённое лезвие", "+16% физического урона, включая кровотечение."),
        SawEdge => new("Зубчатая кромка", "+2 физического урона ко всем атакам."),
        SteelGrip => new("Твёрдая рука", "Умения с физическим уроном стоят на 1 ману меньше."),
        DeepBite => new("До кости", "Попадания с физическим уроном похищают 9% урона."),
        HalfSword => new("Полумеч", "Физическая часть удара обходит броню и Оплот."),
        GreatCut => new("Рассечение", "Попадания по кровоточащим целям ×1,25, с двуручным оружием ×1,65."),

        Spark => new("Пиромант", "+20% урона огнём, включая поджог."),
        HotCore => new("Жар ядра", "+2 урона огнём ко всем атакам."),
        FireTrail => new("Огненный след", "Огненная часть удара теряет 20% силы и наносит урон хаосом. Тип урона от поджога не меняется."),
        FireWick => new("Ровное пламя", "Умения с огнём дешевле на 1 ману даже при замене огня хаосом."),
        FireLance => new("Сосредоточенный огонь", "Огненная часть удара ×1,4 до превращения в хаос."),
        Pyre => new("Погребальный костёр", "Если подожжённый вами враг погибает, взрыв наносит остальным урон хаосом в 16% его здоровья."),

        Arc => new("Чистая магия", "+22% магического урона. Огонь и святой урон считаются отдельно."),
        Scholar => new("Тайные знания", "+4 к интеллекту, +2 магического урона ко всем атакам."),
        Capacitor => new("Проводящая нить", "Умения с магическим уроном стоят на 1 ману меньше."),
        StormShield => new("Чародейский щит", "Атака с магическим уроном даёт 6% здоровья в виде барьера."),
        Cloudburst => new("Грозовой разряд", "Магический урон по цели под шоком ×1,5."),
        SpellPierce => new("Разрыв чар", "Магическая часть удара обходит сопротивление магии."),

        Decree => new("Святое слово", "+22% святого урона."),
        Blessing => new("Благословение", "+2 святого урона ко всем атакам."),
        Talent.Prayer => new("Малая ектения", "Умения со святым уроном стоят на 1 ману меньше."),
        GoldenEdge => new("Золотая кромка", "+10 п. п. к шансу крита попаданий со святым уроном."),
        JudgmentDay => new("Судный день", "Святой урон от удара накладывает шок на цель с изломом."),
        SunHammer => new("Молот солнца", "Пока есть барьер, святой урон ударов ×1,55."),

        DarkInk => new("Чёрные чернила", "+18% урона хаосом, включая яд."),
        Nocturne => new("Ночная метка", "+2 урона хаосом ко всем атакам."),
        Whisper => new("Заговор вполголоса", "Умения с уроном хаосом стоят на 1 ману меньше."),
        NightWard => new("Ночной покров", "Атака с уроном хаосом даёт 6% здоровья в виде барьера."),
        HollowMoon => new("Полая луна", "Урон хаосом от удара по отравленной цели ×1,4."),
        SoulSeal => new("Печать души", "Удары с уроном хаосом отравляют цели под шоком."),

        Alloy => new("Сплав", "+1 физического и +1 магического урона ко всем атакам."),
        Prismatic => new("Грани призмы", "Удар с двумя или более типами урона наносит на 12% больше урона."),
        Flux => new("Искра в огне", "Попадания с несколькими типами урона по горящей цели накладывают шок."),
        Refraction => new("Преломление", "Атака с несколькими типами урона даёт 7% здоровья в виде барьера."),
        Spectrum => new("Полный спектр", "За каждый тип урона в ударе сверх первого +6 п. п. к шансу крита."),
        Fusion => new("Слияние", "При трёх и более типах урона в ударе урон состояний ×1,35."),

        Barb => new("Зазубрина", "+25% урона кровотечением."),
        SaltWound => new("Соль на рану", "По кровоточащей цели +10 п. п. к шансу крита."),
        RedFangs => new("Рваный край", "Попадания с физическим уроном вызывают кровотечение."),
        Stiletto => new("Стилет", "Критические удары вызывают кровотечение."),
        PowderKeg => new("Пороховая бочка", "При гибели кровоточащего врага взрыв наносит остальным урон хаосом в размере 16% его здоровья."),
        BloodTrail => new("Кровавый след", "Попадания по кровоточащим целям накладывают излом."),

        Tinder => new("Трут", "+25% урона поджогом."),
        Bellows => new("Мехи кузнеца", "Удары по горящим целям ×1,15."),
        Tar => new("Смола", "Попадания по отравленным целям поджигают их."),
        Scorch => new("Ожог", "Удары с огнём поджигают цель, даже если огонь стал хаосом."),
        KindledLife => new("Живое пламя", "Удары по горящим целям похищают 14% урона."),
        BurnThrough => new("Прожигание", "Поджигающие удары накладывают излом."),

        VenomSac => new("Ядовитая железа", "+20% урона ядом."),
        Spores => new("Споры", "+12% урона от состояний."),
        Envenom => new("Ядовитое покрытие", "Все попадания отравляют. Урон ударов −12%."),
        FirstArrow => new("Первая доза", "Попадания по невредимым целям отравляют их."),
        BlackSap => new("Чёрный сок", "Урон каждой дозы яда ×1,35."),
        Twinsign => new("Двойная доза", "Отравляющие попадания по кровоточащим целям добавляют ещё одну дозу."),

        Static => new("Статика", "По целям под шоком +10 п. п. к шансу крита."),
        Insulation => new("Изоляция", "+12 п. п. к сопротивлению магии."),
        ChargedEdge => new("Заряженный клинок", "Критические удары накладывают шок."),
        Mercy => new("Милосердие", "Удары по целям под шоком похищают 12% урона."),
        Grounding => new("Заземление", "При атаке по цели под шоком вы получаете 2 маны за приём."),
        ChainBolt => new("Цепной разряд", "Удары по цели под шоком поджигают её."),

        Fault => new("Трещина", "Удары по целям с изломом ×1,15."),
        RivetBreaker => new("Сбитые заклёпки", "Урон удара по блокирующей цели ×1,25 до учёта блока."),
        Rust => new("Ржавчина", "Удары по блокирующей цели накладывают излом."),
        Scavenger => new("Мародёр", "По цели с изломом +20 п. п. к шансу крита."),
        Board => new("Пролом щита", "Удары по целям с изломом обходят блок."),
        Splinter => new("Осколочная рана", "Попадания по целям с изломом открывают кровотечение."),

        CrossCut => new("Перекрёстный удар", "Удары по целям с любым состоянием ×1,1."),
        Saturation => new("Насыщение", "Если на цели хотя бы два разных состояния, урон от её ран ×1,16."),
        BlackVeil => new("Доспех из шрамов", "Когда враг получает урон от ран, вы получаете барьер на 4% здоровья."),
        VeinTap => new("Подпитка", "Атака по цели с двумя разными состояниями возвращает 1 ману."),
        Solstice => new("Двойной изъян", "Удары по целям с двумя разными состояниями ×1,3."),
        DarkSustenance => new("Чужая боль", "14% урона от ран врагов восстанавливают ваше здоровье."),

        WeaponSparks => new("Искры на оружии", "+1 урона магией и +1 огнём ко всем атакам."),
        PotentWounds => new("Усиление ран", "+10% урона ядом, поджогом и кровотечением."),
        FractureIgnition => new("Поджог при изломе", "Попадания по цели с изломом поджигают её."),
        VenomFocus => new("Вытяжка яда", "Если основная цель уже отравлена, вы получаете 1 ману за приём."),
        MagicToFire => new("Магия в огонь", "Магическая часть удара становится огненной. Все удары по горящей цели ×1,35, по остальным ×0,75."),
        BurnToPoison => new("Яд вместо поджога", "Вместо поджога попадание даёт ещё одну дозу яда. Урон ударов ×0,8."),

        Bodkin => new("Остриё", "Удары по одной цели ×1,14."),
        Tension => new("Натяжение", "+9 п. п. к шансу крита атак по одной цели."),
        Economy => new("Бережный расход", "Умения по одной цели стоят на 1 ману меньше."),
        QuickCut => new("Быстрый порез", "Удары по одной цели похищают 9% урона."),
        Executioner => new("Палач", "Атаки по одной цели добивают врага, если осталось не больше 18% здоровья. Для хранителя порог 8%."),
        Isolation => new("Один на один", "Удары по одной цели ×1,35, если в живых один враг."),

        Gust => new("Размах", "Удары по площади ×1,15."),
        WideArc => new("Широкая дуга", "Урон состояний от атак по площади ×1,15."),
        CheapSweep => new("Короткий замах", "Умения по площади стоят на 1 ману меньше."),
        BroadGuard => new("Круговая оборона", "Атака по площади даёт 7% здоровья в виде барьера."),
        Chasm => new("Эпицентр", "При атаке по площади удары по выбранной цели ×1,35."),
        WindTunnel => new("Шквал", "При атаке по площади удары по остальным целям ×1,55."),

        Flurry => new("Частые выпады", "Если атака бьёт несколько раз, удары ×1,15."),
        DeadAngle => new("Мёртвый угол", "+8 п. п. к шансу крита."),
        Silk => new("Шёлковая хватка", "Умения с несколькими попаданиями стоят на 1 ману меньше."),
        QuickHands => new("Быстрые руки", "Первый крит за ход возвращает 2 маны."),
        ThirdFang => new("Лишний выпад", "Серия ударов получает ещё одно попадание. Урон каждого удара и ран ×0,8."),
        FollowThrough => new("Продолжение серии", "Второй и последующие удары серии по одной цели ×1,4."),

        Nimble => new("Проворство", "+4 к ловкости."),
        Footwork => new("Работа ног", "Смена ручной атаки даёт 5% здоровья в виде барьера."),
        Counterbeat => new("Противотакт", "Смена ручной атаки даёт +1 к шкале класса."),
        Sidestep => new("Шаг в сторону", "Смена ручной атаки восстанавливает 6% здоровья."),
        Syncopation => new("Смена ритма", "При смене ручной атаки её удары ×1,25."),
        Cadence => new("Ритм боя", "При смене ручной атаки вы получаете 2 маны после удара."),

        Archer => new("Меткость", "+5 к ловкости."),
        Hawkeye => new("Орлиный глаз", "+35 п. п. к множителю критического удара."),
        SteadyAim => new("Верный прицел", "Если снова выбрать ту же цель для ручной атаки, +1 к шкале класса."),
        Camouflage => new("Маскировка", "Смена цели ручной атаки даёт 10% здоровья в виде барьера."),
        KillZone => new("Пристрелка", "Снова выберите ту же цель для ручной атаки. Удары по ней ×1,25."),
        Sniper => new("Точный выстрел", "Если снова выбрать ту же цель, ручная атака обойдёт её броню и сопротивления."),

        Reflex => new("Рефлексы", "+1 к запасу маны. Удары умений с реакцией ×1,1."),
        Preparation => new("Подготовка", "Умения с реакцией стоят на 1 ману меньше."),
        ReflexWard => new("Защитный рефлекс", "Сработавшая реакция даёт 10% здоровья в виде барьера."),
        ReflexDrain => new("Встречный выпад", "Попадания умений с реакцией похищают 14% урона."),
        Rejoinder => new("Ответный удар", "Удары при срабатывании реакции ×1,4."),
        ReflexFocus => new("Мгновение ясности", "Сработавшая реакция возвращает 2 маны."),

        IronFrame => new("Крепкие руки", "+4 к силе."),
        Rivets => new("Заклёпки", "+20 к броне."),
        ShieldLine => new("Строй", "Защита даёт барьер в 9% здоровья. Со щитом добавляет 20% брони к барьеру."),
        Buckler => new("Баклер", "Со щитом +14 п. п. к сопротивлению магии и хаосу."),
        Retribution => new("Отбой", "Защита отражает 45% исходной силы ударов чистым уроном."),
        IronWall => new("Железная стена", "Со щитом защита накладывает излом на всех врагов на 3 такта."),

        Haft => new("Тяжёлое древко", "+3 к силе. С двуручным оружием +2 к силе умений."),
        Counterweight => new("Противовес", "С двуручным оружием +20 к броне и +15% урона ударами."),
        HeavyGuard => new("Глухая оборона", "С двуручным оружием защита даёт 15% здоровья в виде барьера."),
        CrushArmor => new("Раздавить броню", "С двуручным оружием критические удары обходят броню и сопротивления."),
        Cleave => new("Секущий взмах", "С двуручным оружием удары по площади ×1,35."),
        GiantSlayer => new("Убийца великанов", "С двуручным оружием удары по хранителям ×1,35."),

        Balance => new("Равновесие", "+3 к ловкости. С двумя клинками +6 п. п. к шансу крита."),
        PairedFangs => new("Урон двумя клинками", "С двумя клинками +16% урона ударами и состояниями."),
        Parry => new("Парирование", "С двумя клинками +30 к броне."),
        OpenVeins => new("Открытые раны", "С двумя клинками удары по отравленным целям открывают кровотечение."),
        TwinFocus => new("Двойная точность", "С двумя клинками +65 п. п. к множителю критического удара."),
        TwinDrain => new("Два жала", "С двумя клинками удары похищают 14% урона."),

        Resolve => new("Решимость", "+16 к здоровью."),
        Halo => new("Ореол", "В начале боя барьер в 12% здоровья."),
        GlassShell => new("Стеклянная оболочка", "Умение ценой от 3 маны даёт 8% здоровья в виде барьера."),
        WardFocus => new("Защитное поле", "Пока есть барьер, +15 п. п. к шансу крита."),
        Beacon => new("Маяк", "Пока есть барьер, удары ×1,22."),
        LastBastion => new("Последний рубеж", "При здоровье не выше половины защита даёт барьер в 20% здоровья."),

        DeepWell => new("Глубокий колодец", "+2 к запасу маны."),
        WarCry => new("Боевой клич", "При включении усиления класса даёт барьер в 10% здоровья."),
        Ionize => new("Ионизация", "Если потратили ману на умения, +1 к шкале класса за ход."),
        Meditation => new("Медитация", "Защита даёт +1 к шкале класса."),
        HighTide => new("Полная сила", "Во время усиления класса удары ×1,3."),
        SecondWind => new("Второе дыхание", "Ручная атака под усилением класса восстанавливает 9% здоровья."),

        Pockets => new("Скрытый запас", "+2 к запасу маны и +5% урона ударами."),
        Frugality => new("Умеренность", "Если с учётом скидок умение стоит 5 маны или больше, оно дешевеет ещё на 1."),
        Bread => new("Передышка", "Если после оплаты осталось не больше половины маны, ручная атака лечит на 6% здоровья."),
        Scoundrel => new("Азарт", "Критический удар даёт +1 к шкале класса один раз за ход."),
        Smokescreen => new("Дымовая завеса", "Если после оплаты осталось не больше половины маны, атака даёт барьер на 10% здоровья."),
        EmptyWell => new("До последней капли", "Умение, потратившее последнюю ману, бьёт в 1,45 раза сильнее."),
        Fleet => new("Быстрый шаг", "+0,30 к инициативе."),
        SteadyStride => new("Ровный шаг", "Полученные замедления слабее на 25%."),
        LightStep => new("Налегке", "+0,50 к инициативе без щита."),
        BarrierStride => new("Скольжение", "+0,50 к инициативе, пока у вас есть барьер."),
        Haste => new("Спешка", "+1,00 к инициативе. Сила ударов ×0,85."),
        LingeringChill => new("Вечная стужа", "Наложенные вами замедления длятся на 25% дольше."),
        _ => TalentSchools.Describe(talent)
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
        Ascendancy.Inquisitor => new("Инквизитор", "Если на враге есть хотя бы одно состояние, удары обходят его броню и сопротивления."),
        Ascendancy.Assassin => new("Ассасин", "Первый удар по невредимой цели всегда критический, если крит возможен."),
        Ascendancy.Raider => new("Налётчик", "«Удар» и защита дают ещё 2 маны. Урон от ударов +15%."),
        Ascendancy.Trickster => new("Плут", "Четверть урона от нанесённых вами ран превращается в барьер. Предел — 50% здоровья."),
        Ascendancy.Elementalist => new("Стихийник", "Если удар должен вызвать шок или поджог, он накладывает оба состояния."),
        Ascendancy.Necromancer => new("Некромант", "За каждую рану на цели урон ударов +16%. Каждая доза яда считается отдельно."),
        Ascendancy.Occultist => new("Оккультист", "Урон от состояний ×1,45. Каждый удар хаосом отравляет."),
        Ascendancy.Alchemist => new("Алхимик", "Удары по отравленной цели ×1,3."),
        Ascendancy.EclipseWeaver => new("Ткач затмений", "Удар хаосом по кровоточащей, горящей или отравленной цели накладывает шок."),
        Ascendancy.VoidCaller => new("Зовущий пустоту", "Если на одной из целей уже есть хотя бы два разных состояния, приём даёт барьер на 10% здоровья."),
        Ascendancy.Breaker => new("Взломщик", "Удары по цели с изломом игнорируют защиту и блок."),
        Ascendancy.Corsair => new("Корсар", "Против кровоточащей цели +25 п. п. к шансу крита, если крит возможен."),
        Ascendancy.Swashbuckler => new("Дуэлянт", "Чередуйте ручные атаки по одной цели. При смене приёма удары ×1,35."),
        Ascendancy.Pickpocket => new("Карманник", "Если после оплаты осталось не больше половины маны, удары ×1,3."),
        Ascendancy.Arsonist => new("Поджигатель", "Удар по отравленной цели также поджигает её."),
        Ascendancy.Acrobat => new("Акробат", "Первый крит за ход даёт барьер в 14% здоровья."),
        Ascendancy.Templar => new("Храмовник", "При защите вы получаете барьер на 16% здоровья до реакции и ответов врагов."),
        Ascendancy.Justicar => new("Вершитель", "Удары по целям под шоком поджигают их."),
        Ascendancy.Cantor => new("Кантор", "Аура занимает на 1 ману меньше и даёт +20% урона ударами."),
        Ascendancy.Marksman => new("Снайпер", "Если снова выбрать ту же цель, ручная атака обойдёт её броню и сопротивления."),
        Ascendancy.Falconer => new("Сокольник", "В атаках по площади удары по выбранной цели ×1,45."),
        Ascendancy.Trapper => new("Зверолов", "Удары по кровоточащим целям отравляют их."),
        _ => new("Без специализации", "Победите хранителя 4-го этажа.")
    };
}
