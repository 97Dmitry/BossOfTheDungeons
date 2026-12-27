using static BossOfTheDungeons.Skills.Enums.DamageType;

namespace BossOfTheDungeons.Skills;

public enum SkillId { Basic, SteelStrike, DoubleStrike, FireBall, Sunder, Storm, Harvest, Drain, Lance, Plague }
public enum Support
{
    Fan, Echo, Rot, Thrift, Brutality, BloodPrice, Leech, Cull, Kindling,
    OnGuard, OnCritical, OnKill
}

public sealed record Skill(string Name, string Description, DamageType Type, int Percent, int Cost,
    Status? Effect = null, int Hits = 1, bool Area = false, int Level = 1)
{
    public static Skill Get(SkillId id) => id switch
    {
        SkillId.Basic => new("Удар", "Восстанавливает фокус.", PhysicalDamage, 80, 0),
        SkillId.SteelStrike => new("Стальной удар", "Открывает кровотечение.", PhysicalDamage, 165, 4,
            Status.Bleed),
        SkillId.DoubleStrike => new("Двойной удар", "Два отравляющих удара.", PhysicalDamage, 85, 4,
            Status.Poison, Hits: 2),
        SkillId.FireBall => new("Огненный шар", "Поджигает всех врагов.", MagicalDamage, 110, 5,
            Status.Burn, Area: true),
        SkillId.Sunder => new("Разлом", "Излом: броня целей падает втрое.", PhysicalDamage, 115, 3,
            Status.Fracture, Area: true),
        SkillId.Storm => new("Грозовая сеть", "Шок: цели получают на 30% больше урона.", MagicalDamage, 75, 3,
            Status.Shock, Area: true),
        SkillId.Harvest => new("Отсечение", "После удара сразу наносит весь остаток урона состояний и снимает их.",
            ChaosDamage, 130, 3),
        SkillId.Drain => new("Сбор дани", "По цели с состоянием похищает 40% урона ударов.", ChaosDamage,
            140, 4, Level: 2),
        SkillId.Lance => new("Грозовая пика", "Расходует шок цели: урон этого удара ×1,8.", MagicalDamage,
            155, 4, Level: 3),
        SkillId.Plague => new("Споровый дождь", "Яд по всем. Цели с изломом получают две дозы.", ChaosDamage,
            90, 4, Status.Poison, Area: true, Level: 5),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    public static IEnumerable<SkillId> Available(int level) =>
        Enum.GetValues<SkillId>().Where(id => id != SkillId.Basic && Get(id).Level <= level);

    public static Node Describe(Support support) => support switch
    {
        Support.Fan => new("Веер", "По всем целям. Удары и состояния ×0,70. Цена +2."),
        Support.Echo => new("Эхо", "Два удара вместо одного. Удары и состояния ×0,68. Цена +2."),
        Support.Rot => new("Гниение", "Урон состояниями ×1,8; удары ×0,7. Цена +1."),
        Support.Thrift => new("Бережливость", "Цена −2. Удары и состояния ×0,8."),
        Support.Brutality => new("Жестокость", "Удары ×1,45. Не накладывает никаких состояний."),
        Support.BloodPrice => new("Кровная цена", "Вместо фокуса тратит 12% максимального здоровья."),
        Support.Leech => new("Пиявка", "Похищает 16% урона ударов. Цена +2."),
        Support.Cull => new("Казнь", "Убивает при остатке до 18% здоровья (у хранителей 8%). Цена +1."),
        Support.Kindling => new("Огниво", "Физический удар становится магическим и поджигает вместо исходного эффекта. Цена +1."),
        Support.OnGuard => new("Дозор", "При защите применяет умение к первому живому врагу после восстановления фокуса."),
        Support.OnCritical => new("Искра", "Крит другим умением или обычным ударом запускает умение по выбранной цели. Если она пала, цель — первый живой враг."),
        Support.OnKill => new("Погоня", "Если другая атака убила врага до срабатывания состояний, применяет умение к первому выжившему. Имеет приоритет перед Искрой."),
        _ => throw new ArgumentOutOfRangeException(nameof(support))
    };

    public static int Unlock(Support support) => support switch
    {
        Support.BloodPrice or Support.Leech => 2,
        Support.Cull or Support.Kindling => 3,
        Support.OnGuard => 6,
        Support.OnCritical => 9,
        Support.OnKill => 12,
        _ => 1
    };

    public static bool IsReaction(Support support) =>
        support is Support.OnGuard or Support.OnCritical or Support.OnKill;

    public static bool Compatible(Support support, SkillId id, Support[] current, int level) =>
        LinkBlock(support, id, current, level) == null;

    public static string? LinkBlock(Support support, SkillId id, Support[] current, int level)
    {
        if (!Enum.IsDefined(support) || !Enum.IsDefined(id) || id == SkillId.Basic) return "Невозможно связать.";
        if (current.Contains(support)) return "Уже связано.";
        if (Unlock(support) > level) return $"Требуется уровень {Unlock(support)}.";
        if (IsReaction(support) && current.Any(IsReaction)) return "У умения уже есть реакция.";
        if (IsReaction(support) && current.Contains(Support.BloodPrice) ||
            support == Support.BloodPrice && current.Any(IsReaction))
            return "Реакция не может расходовать здоровье.";
        var skill = Get(id);
        return support switch
        {
            Support.Fan when skill.Area => "Умение уже действует по площади.",
            Support.Echo when skill.Hits > 1 => "Умение уже бьёт дважды.",
            Support.Rot or Support.Kindling when current.Contains(Support.Brutality) =>
                "Жестокость отключает состояния.",
            Support.Rot when skill.Effect is not (Status.Poison or Status.Burn or Status.Bleed) &&
                !current.Contains(Support.Kindling) => "Умение должно накладывать яд, кровь или поджог.",
            Support.Brutality when current.Contains(Support.Rot) || current.Contains(Support.Kindling) =>
                "Сначала снимите Гниение или Огниво.",
            Support.Kindling when skill.Type != PhysicalDamage => "Огниво требует физического урона.",
            Support.BloodPrice when current.Contains(Support.Thrift) => "Сначала снимите Бережливость.",
            Support.Thrift when current.Contains(Support.BloodPrice) => "Умение оплачивается здоровьем.",
            _ => null
        };
    }
}
