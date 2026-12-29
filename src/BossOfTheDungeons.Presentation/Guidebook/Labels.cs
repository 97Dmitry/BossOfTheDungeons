namespace BossOfTheDungeons.Presentation.Guidebook;

internal static class Labels
{
    public static string Class(CharacterClassEnum heroClass) => Archetypes.For(heroClass).Name;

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

    public static string Effects(Effects effects, int? time = null) => string.Join(" · ",
        effects.Active.GroupBy(e => e.Kind).Select(group =>
            StatusName(group.Key) + (group.Count() > 1 ? $" ×{group.Count()}" : $" {TacticalInfo.Duration(group.First(), time)}")));

    public static string ShortEffects(Effects effects) => string.Join(" ",
        effects.Active.GroupBy(e => e.Kind).Select(group =>
            StatusName(group.Key) + (group.Count() > 1 ? $"×{group.Count()}" : "")));

    public static string Damage(DamageType type) => type switch
    {
        DamageType.PhysicalDamage => "физ.",
        DamageType.MagicalDamage => "маг.",
        DamageType.FireDamage => "огонь",
        DamageType.HolyDamage => "свет",
        DamageType.ChaosDamage => "хаос",
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static string MoveText(Battle battle, int slot, Defense defense, int width, Battle? after = null)
    {
        var enemy = battle.Enemies[slot];
        if (battle.Tactical) return TacticalInfo.Readiness(enemy.Initiative, enemy.Readiness);
        var intent = Intent.Read(enemy, battle.Wounds);
        if (intent.Power == 0) return intent.Name;
        int damage = intent.Damage(defense, battle.Wounds);
        string amount = damage.ToString();
        // A flask keeps this move pending. An infusion can change the attacker too.
        if (after is { Drank: true })
        {
            int next = Intent.Read(after.Enemies[slot], after.Wounds).Damage(defense, after.Wounds);
            if (next != damage) amount += $"→{next}";
        }
        string effect = intent.Effect is { } status ? StatusName(status) : "";
        string full = $"{intent.Name} {amount}" + (effect.Length > 0 ? $" · {effect}" : "");
        if (full.Length <= width) return full;
        string shortName = effect.Length > 0 ? effect : enemy.Intent == Move.Siphon ? "Сглаз−2" : intent.Name;
        return $"{shortName} {amount}";
    }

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
        string shards = reward.Shards == 0 ? "" : $" · {reward.Shards} осколка";
        if (room.Route == Route.Boss)
            return new Panel { items, { income + shards, Tone.Gold } };

        string healing = $"Лечение {reward.HealPercent}%";
        if (room.Hunt is { Prize: var prize })
            return new Panel { { $"+ {prize.Name}", GearInfo.Color(prize) }, { income, Tone.Gold }, { healing + shards, Tone.Green } };
        if (column || room.Route == Route.Altar)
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
