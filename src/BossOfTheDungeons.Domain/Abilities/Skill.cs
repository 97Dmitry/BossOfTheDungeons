using static BossOfTheDungeons.Domain.Abilities.DamageType;

namespace BossOfTheDungeons.Domain.Abilities;

public enum SkillId
{
    Basic, SteelStrike, DoubleStrike, FireBall, Sunder, Storm, Harvest, Drain, Lance, Plague,
    Bulwark, Ram, Fetters, Needles, Bloodletting, Web, Crucible, Sparks, Cauterize, Overtone, Vespers, Requiem,
    Hex, Nightfall, Hook, Sweep, Filch, Smoke, Smite, Sanctuary, Pin, Volley, EmberWard, DistillVenom, Slow, HeavyAir,
    Shout, Bandage, Cover
}
public enum Support
{
    Fan, Echo, Rot, Thrift, Brutality, BloodPrice, Leech, Cull, Kindling,
    OnGuard, OnCritical, OnKill, Confluence, Fortify, Breach, Contagion
}

public sealed record Skill(string Name, string Description, DamageType Type, int Percent, int Cost,
    Status? Effect = null, int Hits = 1, bool Area = false, EnemyKind? Source = null)
{
    public static Skill Get(SkillId id) => id switch
    {
        SkillId.Basic => new("Удар", "Восстанавливает ману.", PhysicalDamage, 80, 0),
        SkillId.SteelStrike => new("Стальной удар", "Открывает кровотечение.", PhysicalDamage, 165, 4,
            Status.Bleed),
        SkillId.DoubleStrike => new("Двойной удар", "Два отравляющих удара.", PhysicalDamage, 85, 4,
            Status.Poison, Hits: 2),
        SkillId.FireBall => new("Огненный шар", "Поджигает всех врагов.", FireDamage, 110, 5,
            Status.Burn, Area: true),
        SkillId.Sunder => new("Разлом", "Излом: броня целей падает втрое.", PhysicalDamage, 115, 3,
            Status.Fracture, Area: true),
        SkillId.Storm => new("Грозовая сеть", "Шок: цели получают на 30% больше урона.", MagicalDamage, 75, 3,
            Status.Shock, Area: true),
        SkillId.Harvest => new("Отсечение", "После удара сразу наносит весь остаток урона состояний и снимает их.",
            ChaosDamage, 130, 3),
        SkillId.Drain => new("Сбор дани", "По цели с состоянием похищает 40% урона ударов.", ChaosDamage,
            140, 4),
        SkillId.Lance => new("Грозовая пика", "Расходует шок цели: урон этого удара ×1,8.", MagicalDamage,
            155, 4),
        SkillId.Plague => new("Споровый дождь", "По целям с изломом — ещё одна доза яда.", ChaosDamage,
            90, 4, Status.Poison, Area: true),
        SkillId.Bulwark => new("Заслон", "Даёт барьер на 12% здоровья перед ответом врагов.",
            PhysicalDamage, 125, 4, Source: EnemyKind.Keeper),
        SkillId.Ram => new("Таран", "Пробивает блок. По цели с изломом игнорирует защиту.",
            PhysicalDamage, 175, 4, Source: EnemyKind.Keeper),
        SkillId.Fetters => new("Кандалы", "Излом по всем. После защиты удары ×1,65.",
            PhysicalDamage, 105, 3, Status.Fracture, Area: true, Source: EnemyKind.Keeper),
        SkillId.Needles => new("Три иглы", "Три отдельных удара с ядом.",
            ChaosDamage, 55, 5, Status.Poison, Hits: 3, Source: EnemyKind.Widow),
        SkillId.Bloodletting => new("Венесечение", "Кровотечение. По отравленной цели похищает 32% урона ударов.",
            PhysicalDamage, 145, 4, Status.Bleed, Source: EnemyKind.Widow),
        SkillId.Web => new("Ловчая сеть", "Продлевает кровь, яд и поджог всех целей на ход, до 5.",
            ChaosDamage, 105, 3, Area: true, Source: EnemyKind.Widow),
        SkillId.Crucible => new("Горнило", "Гасит старый поджог. По горящей цели удар ×2,1.",
            FireDamage, 145, 4, Source: EnemyKind.Kiln),
        SkillId.Sparks => new("Сноп искр", "Шок по всем. Удары по кровоточащим целям ×1,7.",
            MagicalDamage, 95, 4, Status.Shock, Area: true, Source: EnemyKind.Kiln),
        SkillId.Cauterize => new("Прижигание", "Снимает с героя весь яд до ответа врагов.",
            FireDamage, 135, 4, Status.Burn, Source: EnemyKind.Kiln),
        SkillId.Overtone => new("Обертон", "Накладывает шок и обходит резонанс Звонаря.",
            ChaosDamage, 140, 4, Status.Shock, Source: EnemyKind.Ringer),
        SkillId.Vespers => new("Вечерня", "Возвращает 2 маны, если хотя бы одна цель уже под шоком.",
            MagicalDamage, 120, 4, Area: true, Source: EnemyKind.Ringer),
        SkillId.Requiem => new("Реквием", "Удары ×1,7, если в начале применения остался один враг.",
            ChaosDamage, 135, 5, Source: EnemyKind.Ringer),
        SkillId.Hex => new("Метка тлена", "Если цель уже отравлена, даёт барьер в 7% здоровья.",
            ChaosDamage, 145, 4, Status.Poison),
        SkillId.Nightfall => new("Сумерки", "По всем. Удары ×1,55 по целям с кровью, поджогом или ядом.",
            ChaosDamage, 103, 4, Area: true),
        SkillId.Hook => new("Крюк", "Пробивает блок.",
            PhysicalDamage, 155, 3, Status.Fracture),
        SkillId.Sweep => new("Рубка", "Удары ×1,5 по целям с изломом.",
            PhysicalDamage, 105, 4, Status.Bleed, Area: true),
        SkillId.Filch => new("Кража", "Возвращает 2 маны, если хотя бы на одной цели есть состояние.",
            PhysicalDamage, 128, 3),
        SkillId.Smoke => new("Ядовитый дым", "Даёт барьер в 6% здоровья.",
            ChaosDamage, 93, 4, Status.Poison, Area: true),
        SkillId.Smite => new("Кара", "После защиты удары ×1,4.",
            HolyDamage, 135, 4, Status.Shock),
        SkillId.Sanctuary => new("Освящение", "По всем. Если хотя бы одна цель под шоком, даёт барьер в 12% здоровья.",
            HolyDamage, 112, 4, Area: true),
        SkillId.Pin => new("Пригвоздить", "Удары по предыдущей цели ×1,2.",
            PhysicalDamage, 145, 4, Status.Bleed),
        SkillId.Volley => new("Залп", "По всем. Удары по предыдущей цели ×1,6, если выбрали её снова.",
            PhysicalDamage, 101, 4, Area: true),
        SkillId.EmberWard => new("Пепельный заслон", "До удара тратит ход поджога цели на барьер по силе поджога, до 18% здоровья.",
            MagicalDamage, 105, 3, Source: EnemyKind.Kiln),
        SkillId.DistillVenom => new("Перегон яда", "При оплате маной тратит две слабейшие дозы: возвращает до 3 маны из цены и пробивает блок первым ударом по выбранной цели.",
            PhysicalDamage, 120, 4, Source: EnemyKind.Widow),
        SkillId.Slow => new("Замедление", "Снижает инициативу цели на 20% на 2 такта.", MagicalDamage, 90, 3),
        SkillId.HeavyAir => new("Тяжёлый воздух", "Снижает инициативу всех целей на 10% на 2 такта.",
            MagicalDamage, 60, 5, Area: true),
        SkillId.Shout => new("Окрик", "Провоцирует одного восприимчивого врага на одно его действие. Перерыв — один свой ход.",
            PhysicalDamage, 0, 2, Hits: 0),
        SkillId.Bandage => new("Перевязка", "Лечит другого живого союзника на 12% его максимума жизни с учётом ран и предела лечения.",
            PhysicalDamage, 0, 4, Hits: 0),
        SkillId.Cover => new("Прикрытие", "Даёт другому живому союзнику барьер на 18% его максимума жизни. От волны не защищает.",
            PhysicalDamage, 0, 3, Hits: 0),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    public static bool IsPartyOnly(SkillId id) => id is SkillId.Shout or SkillId.Bandage or SkillId.Cover;

    private static readonly ImmutableArray<SkillId> PartyOrdinary =
        [.. Enum.GetValues<SkillId>().Where(id => id != SkillId.Basic && Get(id).Source == null)];
    public static readonly ImmutableArray<SkillId> Ordinary = [.. PartyOrdinary.Where(id => !IsPartyOnly(id))];
    private static readonly ImmutableArray<SkillId> ClassicOrdinary =
        [.. Ordinary.Where(id => id is not (SkillId.Slow or SkillId.HeavyAir))];
    public static ImmutableArray<SkillId> OrdinaryFor(bool tactical) => tactical ? Ordinary : ClassicOrdinary;

    public static ImmutableArray<SkillId> OrdinaryFor(Character hero) =>
        hero.InParty ? PartyOrdinary : OrdinaryFor(hero.Tactical);

    public static Node Describe(Support support) => support switch
    {
        Support.Fan => new("Веер", "По всем целям. Удары и состояния ×0,70. Цена +2."),
        Support.Echo => new("Эхо", "Два удара. Удары и состояния ×0,68 по одной цели, ×0,56 по площади. Цена +2."),
        Support.Rot => new("Гниение", "Урон состояниями ×1,8; удары ×0,7. Цена +1."),
        Support.Thrift => new("Бережливость", "Цена −2. Удары и состояния ×0,8."),
        Support.Brutality => new("Жестокость", "Удары ×1,45. Не накладывает никаких состояний."),
        Support.BloodPrice => new("Кровная цена", "Вместо маны тратит 12% максимального здоровья."),
        Support.Leech => new("Пиявка", "Похищает 16% урона ударов. Цена +2."),
        Support.Cull => new("Казнь", "Убивает при остатке до 18% здоровья (у хранителей 8%). Цена +1."),
        Support.Kindling => new("Огниво", "Превращает физический урон в огонь. Поджигает вместо исходного эффекта. Цена +1."),
        Support.OnGuard => new("Дозор", "При защите применяет умение к первому живому врагу после восстановления маны."),
        Support.OnCritical => new("Искра", "Крит другим умением или обычным ударом запускает умение по выбранной цели. Если она пала, цель — первый живой враг."),
        Support.OnKill => new("Погоня", "Если другая атака убила врага до срабатывания состояний, применяет умение к первому выжившему. Имеет приоритет перед Искрой."),
        Support.Confluence => new("Сплетение", "Удары ×1,4 по целям с двумя разными состояниями. Цена +1."),
        Support.Fortify => new("Редут", "Барьер в 10% здоровья за применение. Удары ×0,9. Цена +1."),
        Support.Breach => new("Брешь", "Пробивает блок. По цели, которая блокирует, удары ×1,3. Цена +1."),
        Support.Contagion => new("Заражение", "Удары по кровоточащей или горящей цели отравляют её. Цена +1."),
        _ => throw new ArgumentOutOfRangeException(nameof(support))
    };

    public static int Unlock(Support support) => support switch
    {
        Support.BloodPrice or Support.Leech => 2,
        Support.Cull or Support.Kindling => 3,
        Support.OnGuard => 6,
        Support.OnCritical => 9,
        Support.OnKill => 12,
        Support.Breach => 3,
        Support.Fortify => 5,
        Support.Contagion => 7,
        Support.Confluence => 8,
        _ => 1
    };

    public static bool IsReaction(Support support) =>
        support is Support.OnGuard or Support.OnCritical or Support.OnKill;

    public static bool Compatible(Support support, SkillId id, Support[] current, int level) =>
        LinkBlock(support, id, current, level) == null;

    public static string? LinkBlock(Support support, SkillId id, Support[] current, Character hero) =>
        hero.Rules.SelfReliant && IsReaction(support)
            ? "Испытание «Своими руками» запрещает реакции."
            : LinkBlock(support, id, current, hero.Level);

    public static string? LinkBlock(Support support, SkillId id, Support[] current, int level)
    {
        if (!Enum.IsDefined(support) || !Enum.IsDefined(id) || id == SkillId.Basic) return "Невозможно связать.";
        if (IsPartyOnly(id)) return "Приёмы отряда применяются вручную без поддержек.";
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
            Support.Echo when skill.Hits > 1 => "Умение уже бьёт несколько раз.",
            Support.Rot or Support.Kindling or Support.Contagion when current.Contains(Support.Brutality) =>
                "Жестокость отключает состояния.",
            Support.Rot when skill.Effect is not (Status.Poison or Status.Burn or Status.Bleed) &&
                !current.Contains(Support.Kindling) => "Умение должно накладывать яд, кровь или поджог.",
            Support.Brutality when current.Contains(Support.Rot) || current.Contains(Support.Kindling) ||
                current.Contains(Support.Contagion) => "Сначала снимите Гниение, Огниво или Заражение.",
            Support.Kindling when skill.Type != PhysicalDamage => "Огниво требует физического урона.",
            Support.BloodPrice when current.Contains(Support.Thrift) => "Сначала снимите Бережливость.",
            Support.Thrift when current.Contains(Support.BloodPrice) => "Умение оплачивается здоровьем.",
            _ => null
        };
    }
}
