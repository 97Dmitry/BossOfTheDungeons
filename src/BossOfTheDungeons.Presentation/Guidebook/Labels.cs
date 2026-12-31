namespace BossOfTheDungeons.Presentation.Guidebook;

internal static class Labels
{
    public static string Class(CharacterClassEnum heroClass) => Archetypes.For(heroClass).Name;

    public static string PartyHero(int seat, Character hero, bool compact = false)
    {
        string role = $"Герой {seat + 1}";
        if (hero.Name == role) return role;
        return compact ? $"{seat + 1} {hero.Name}" : $"{role} {hero.Name}";
    }

    public static string Seed(int seed, bool compact = false) =>
        compact ? $"Сид: {seed}" : $"Сид подземелья: {seed}";

    public static string SlotName(Slot slot) => slot switch
    {
        Slot.Helmet => "Голова",
        Slot.Gloves => "Руки",
        Slot.Boots => "Ноги",
        Slot.Armor => "Корпус",
        Slot.Belt => "Пояс",
        Slot.Ring1 => "Кольцо I",
        Slot.Ring2 => "Кольцо II",
        Slot.Amulet => "Шея",
        Slot.Weapon1 => "Правая рука",
        Slot.Weapon2 => "Левая рука",
        _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };

    public static string StatusName(Status status) => status switch
    {
        Status.Bleed => "кровь",
        Status.Poison => "яд",
        Status.Shock => "шок",
        Status.Fracture => "излом",
        Status.Burn => "поджог",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    public static string Effects(Effects effects, int time) => string.Join(" · ",
        effects.Active.GroupBy(e => e.Kind).Select(group =>
            StatusName(group.Key) + (group.Count() > 1 ? $" ×{group.Count()}" : $" {TacticalInfo.Duration(group.First(), time)}")));

    public static string ShortEffects(IEnumerable<Status> effects, int width)
    {
        var groups = effects.GroupBy(kind => kind).ToArray();
        if (groups.Length == 0) return "";
        static string Badge(IGrouping<Status, Status> group) => $"[{char.ToUpperInvariant(StatusName(group.Key)[0])}]";
        static string Describe(IGrouping<Status, Status> group) =>
            StatusName(group.Key) + (group.Count() > 1 ? $"×{group.Count()}" : "");
        var symbols = string.Concat(groups.Select(Badge));
        if (width <= symbols.Length) return symbols;
        var full = string.Join(" ", groups.Select(group => $"{Badge(group)} {Describe(group)}"));
        if (full.Length <= width) return full;
        var names = string.Join(" ", groups.Select(Describe));
        return names.Length <= width ? names : symbols;
    }

    public static string Damage(DamageType type) => type switch
    {
        DamageType.PhysicalDamage => "физ.",
        DamageType.MagicalDamage => "маг.",
        DamageType.FireDamage => "огонь",
        DamageType.HolyDamage => "свет",
        DamageType.ChaosDamage => "хаос",
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static string Readiness(Enemy enemy) => TacticalInfo.Readiness(enemy.Initiative, enemy.Readiness);

    public static string ActionName(Command action) => action.Kind switch
    {
        ActionKind.Guard => "Защита",
        ActionKind.Flask => "Фляга",
        ActionKind.Interrupt => $"Срыв + {Skill.Get(action.Skill).Name}",
        ActionKind.Empower => $"Усиление + {Skill.Get(action.Skill).Name}",
        _ => Skill.Get(action.Skill).Name
    };

    public static string Cost(SkillPlan plan) => plan.LifeCost > 0
        ? $"−{plan.LifeCost} зд." : $"−{plan.Cost} м.";

    public static string Flask(Character hero, Infusion infusion)
    {
        int percent = hero.HealingWith(infusion);
        if (percent == 0) return "Очищение без лечения (Клятва)";
        return hero.Has(Talent.Transfusion)
            ? $"Барьер +{percent}% жизни (предел 60%) и очищение"
            : $"Лечение {percent}% и очищение";
    }

    public static string Links(Character hero, SkillId skill) =>
        string.Join(" + ", hero.Supports(skill).Select(s => Skill.Describe(s).Name));

    public static string Meter(int value, int max, int size = 10)
    {
        int filled = Math.Clamp((int)Math.Ceiling((double)value * size / max), 0, size);
        return new string('█', filled) + new string('░', size - filled);
    }

    private static int LastFloor(int floor) =>
        floor > Dungeon.CampaignDepth ? Dungeon.FinalDepth : Dungeon.CampaignDepth;

    public static string Floor(int floor) => $"Этаж {floor}/{LastFloor(floor)}";

    public static string Progress(Campaign run) => run.Rules.OneLife && run.State == CampaignState.Victory
        ? "Первая корона Атласа" : run.Atlas is { } atlas
        ? $"Круг {atlas.Rank} · Печати {atlas.Seals.Count}/3"
        : $"Пройдено: {run.Cleared} из {LastFloor(run.DisplayDepth)}";

    public static string Encounter(Dungeon room) => room.Visit is { } visit
        ? visit.Trial ? $"Испытание {visit.Position} · {visit.Name}"
            : visit.District == District.Heart ? visit.Name : $"{visit.Name} {visit.Position}"
        : Floor(room.Depth);

    public static string BattleLocation(Dungeon room) => room.Visit == null
        ? $"{Floor(room.Depth)} · {Dungeon.Describe(room.Route, room.Depth).Name}" : Encounter(room);

    public static string AtlasRoute(AtlasRoute route) =>
        (route.Direct ? "Прямой путь" : "Обычный путь") +
        (route.Siege ? " · Осада" : "") + (route.RaisedAlarm ? " · Поднятая тревога" : "");

    public static string Guardian(int floor)
    {
        int gate = floor + Dungeon.BossInterval - 1 - (floor - 1) % Dungeon.BossInterval;
        return gate > Dungeon.CampaignDepth ? $"Два хранителя на этаже {gate}" : $"Хранитель на этаже {gate}";
    }

    public static string Hall(Dungeon room)
    {
        string name = Dungeon.Describe(room.Route, room.Depth).Name;
        return room.Route switch
        {
            Route.Shelter => $"{name} — лечение",
            Route.Treasury => $"{name} — добыча",
            Route.Altar => $"{name} — элита",
            _ => name
        };
    }

    public static Panel Prize(Dungeon room, bool column = false)
    {
        var reward = Rewards.Guaranteed(room);
        string items = Dungeon.Describe(room.Route, room.Depth).Effect;
        string income = $"{reward.Gold} золота · {reward.Experience} опыта";
        string shards = reward.Shards == 0 ? "" : $" · Осколки {reward.Shards}";
        if (room.Route == Route.Secret) items = "Реликвия · без печати";
        if (room.Route == Route.Boss)
            return new Panel { items, { income + shards, Tone.Gold } };

        string healing = $"Лечение {reward.HealPercent}%";
        if (room.Hunt is { Prize: var prize })
            return new Panel { { $"+ {prize.Name}", GearInfo.Color(prize) }, { income, Tone.Gold }, { healing + shards, Tone.Green } };
        if (column || reward.Shards != 0)
            return new Panel { items, { income, Tone.Gold }, { healing + shards, Tone.Green } };
        return new Panel { $"{items} · {healing}", { income, Tone.Gold } };
    }

    public static string Identity(Character hero) =>
        $"{hero.Name}  ·  {(hero.Path == Ascendancy.None ? Class(hero.Class) : Talents.Describe(hero.Path).Name)}  ·  ур. {hero.Level}";

    public static string Wallet(Character hero) => $"Золото {hero.Gold}   Осколки {hero.Shards}";

    public static Panel Overview(Character hero)
    {
        var stats = hero.Stats();
        int life = hero.LifeAt(stats.Life);
        string points = hero.Points > 0 ? $"   Таланты +{hero.Points}" : "";
        return new Panel
        {
            { $"{Identity(hero)}     {Wallet(hero)}", Tone.Gold,
                $"{Layout.Clip(hero.Name, 10)} · ур.{hero.Level}  {hero.Gold}з. {hero.Shards}оск." },
            { $"Жизнь {Meter(life, stats.Life)} {life}/{stats.Life}   Барьер {stats.Barrier}   Фляга {hero.Flasks}/{Character.MaxFlasks}{points}",
                life * 3 <= stats.Life ? Tone.Red : Tone.Teal,
                $"ЖЗ {life}/{stats.Life}  Б {stats.Barrier}  ×{hero.Flasks}  +{hero.Points} тал." }
        };
    }
}
