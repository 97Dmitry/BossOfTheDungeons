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
    Blight, BlackFlame, Torment, Void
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
