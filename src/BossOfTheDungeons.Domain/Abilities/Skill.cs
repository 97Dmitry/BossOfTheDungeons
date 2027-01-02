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
        SkillId.SteelStrike => new("Стальной удар", "Вызывает кровотечение.", PhysicalDamage, 165, 4,
            Status.Bleed),
        SkillId.DoubleStrike => new("Двойной удар", "Бьёт дважды. Каждое попадание отравляет цель.", PhysicalDamage, 85, 4,
            Status.Poison, Hits: 2),
        SkillId.FireBall => new("Огненный шар", "Поджигает всех врагов.", FireDamage, 110, 5,
            Status.Burn, Area: true),
        SkillId.Sunder => new("Разлом", "Излом снижает броню всех врагов втрое.", PhysicalDamage, 115, 3,
            Status.Fracture, Area: true),
        SkillId.Storm => new("Грозовая сеть", "Под шоком цели получают на 30% больше урона.", MagicalDamage, 75, 3,
            Status.Shock, Area: true),
        SkillId.Harvest => new("Отсечение", "После удара яд, поджог и кровотечение сразу наносят весь оставшийся урон и исчезают.",
            ChaosDamage, 130, 3),
        SkillId.Drain => new("Сбор дани", "Если на цели есть состояние, вы восстанавливаете 40% урона от ударов в виде здоровья.", ChaosDamage,
            140, 4),
        SkillId.Lance => new("Грозовая пика", "Удар по цели под шоком наносит в 1,8 раза больше урона и снимает шок.", MagicalDamage,
            155, 4),
        SkillId.Plague => new("Споровый дождь", "Цели с изломом получают ещё одну дозу яда.", ChaosDamage,
            90, 4, Status.Poison, Area: true),
        SkillId.Bulwark => new("Заслон", "Перед ударом даёт барьер на 12% вашего здоровья.",
            PhysicalDamage, 125, 4, Source: EnemyKind.Keeper),
        SkillId.Ram => new("Таран", "Пробивает блок. Если на цели есть излом, игнорирует также броню и сопротивления.",
            PhysicalDamage, 175, 4, Source: EnemyKind.Keeper),
        SkillId.Fetters => new("Кандалы", "Все враги получают излом. После защиты удары ×1,65.",
            PhysicalDamage, 105, 3, Status.Fracture, Area: true, Source: EnemyKind.Keeper),
        SkillId.Needles => new("Три иглы", "Бьёт трижды. Каждое попадание отравляет цель.",
            ChaosDamage, 55, 5, Status.Poison, Hits: 3, Source: EnemyKind.Widow),
        SkillId.Bloodletting => new("Венесечение", "Вызывает кровотечение. Удары по отравленной цели возвращают 32% урона в виде здоровья.",
            PhysicalDamage, 145, 4, Status.Bleed, Source: EnemyKind.Widow),
        SkillId.Web => new("Ловчая сеть", "Продлевает кровотечение, яд и поджог у всех врагов на такт, максимум до 5 тактов.",
            ChaosDamage, 105, 3, Area: true, Source: EnemyKind.Widow),
        SkillId.Crucible => new("Горнило", "Удар по горящей цели наносит в 2,1 раза больше урона и гасит поджог.",
            FireDamage, 145, 4, Source: EnemyKind.Kiln),
        SkillId.Sparks => new("Сноп искр", "Все враги получают шок. Удары по кровоточащим целям ×1,7.",
            MagicalDamage, 95, 4, Status.Shock, Area: true, Source: EnemyKind.Kiln),
        SkillId.Cauterize => new("Прижигание", "Снимает с героя весь яд до удара.",
            FireDamage, 135, 4, Status.Burn, Source: EnemyKind.Kiln),
        SkillId.Overtone => new("Обертон", "Накладывает шок и обходит резонанс Звонаря.",
            ChaosDamage, 140, 4, Status.Shock, Source: EnemyKind.Ringer),
        SkillId.Vespers => new("Вечерня", "Возвращает 2 маны, если хотя бы одна цель уже под шоком.",
            MagicalDamage, 120, 4, Area: true, Source: EnemyKind.Ringer),
        SkillId.Requiem => new("Реквием", "Если перед атакой остался один враг, удары ×1,7.",
            ChaosDamage, 135, 5, Source: EnemyKind.Ringer),
        SkillId.Hex => new("Метка тлена", "Если цель уже отравлена, даёт барьер в 7% здоровья.",
            ChaosDamage, 145, 4, Status.Poison),
        SkillId.Nightfall => new("Сумерки", "Бьёт по всем врагам. По кровоточащим, горящим и отравленным целям урон ударов ×1,55.",
            ChaosDamage, 103, 4, Area: true),
        SkillId.Hook => new("Крюк", "Пробивает блок.",
            PhysicalDamage, 155, 3, Status.Fracture),
        SkillId.Sweep => new("Рубка", "Удары ×1,5 по целям с изломом.",
            PhysicalDamage, 105, 4, Status.Bleed, Area: true),
        SkillId.Filch => new("Кража", "Если на цели уже есть состояние, возвращает 2 маны.",
            PhysicalDamage, 128, 3),
        SkillId.Smoke => new("Ядовитый дым", "Даёт барьер в 6% здоровья.",
            ChaosDamage, 93, 4, Status.Poison, Area: true),
        SkillId.Smite => new("Кара", "После защиты удары ×1,4.",
            HolyDamage, 135, 4, Status.Shock),
        SkillId.Sanctuary => new("Освящение", "Бьёт по всем врагам. Если хотя бы один уже под шоком, даёт барьер на 12% здоровья.",
            HolyDamage, 112, 4, Area: true),
        SkillId.Pin => new("Пригвоздить", "При повторном выборе цели удары по ней ×1,2.",
            PhysicalDamage, 145, 4, Status.Bleed),
        SkillId.Volley => new("Залп", "Бьёт по всем врагам. Если вы снова выбрали прежнюю цель, удары по ней ×1,6.",
            PhysicalDamage, 101, 4, Area: true),
        SkillId.EmberWard => new("Пепельный заслон", "До удара сокращает поджог цели на такт. Даёт барьер, равный силе поджога, до 18% вашего здоровья.",
            MagicalDamage, 105, 3, Source: EnemyKind.Kiln),
        SkillId.DistillVenom => new("Перегон яда", "При оплате маной тратит две слабейшие дозы яда на выбранной цели, если их хотя бы две. Возвращает до 3 маны из потраченной. Первый удар по этой цели пробивает блок.",
            PhysicalDamage, 120, 4, Source: EnemyKind.Widow),
        SkillId.Slow => new("Замедление", "Снижает инициативу цели на 20% на 2 такта.", MagicalDamage, 90, 3),
        SkillId.HeavyAir => new("Тяжёлый воздух", "Снижает инициативу всех целей на 10% на 2 такта.",
            MagicalDamage, 60, 5, Area: true),
        SkillId.Shout => new("Окрик", "Провоцирует врага без иммунитета на его следующее действие. Повторить можно через один свой ход.",
            PhysicalDamage, 0, 2, Hits: 0),
        SkillId.Bandage => new("Перевязка", "Восстанавливает другому живому герою до 12% его максимального здоровья с учётом предела лечения за такт.",
            PhysicalDamage, 0, 4, Hits: 0),
        SkillId.Cover => new("Прикрытие", "Даёт другому живому герою барьер до 18% его максимального здоровья. От волны не защищает.",
            PhysicalDamage, 0, 3, Hits: 0),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    public static bool IsPartyOnly(SkillId id) => id is SkillId.Shout or SkillId.Bandage or SkillId.Cover;

    private static readonly ImmutableArray<SkillId> PartyOrdinary =
        [.. Enum.GetValues<SkillId>().Where(id => id != SkillId.Basic && Get(id).Source == null)];
    public static readonly ImmutableArray<SkillId> Ordinary = [.. PartyOrdinary.Where(id => !IsPartyOnly(id))];

    public static ImmutableArray<SkillId> OrdinaryFor(Character hero) =>
        hero.InParty ? PartyOrdinary : Ordinary;

    public static Node Describe(Support support) => support switch
    {
        Support.Fan => new("Веер", "Бьёт по всем врагам. Урон ударов и состояний ×0,70. Цена +2."),
        Support.Echo => new("Эхо", "Бьёт дважды. Урон ударов и состояний ×0,68 по одной цели, ×0,56 по площади. Цена +2."),
        Support.Rot => new("Гниение", "Урон состояний ×1,8. Удары ×0,7. Цена +1."),
        Support.Thrift => new("Бережливость", "Цена −2. Урон ударов и состояний ×0,8."),
        Support.Brutality => new("Жестокость", "Удары ×1,45. Умение больше не накладывает состояния и не замедляет врагов."),
        Support.BloodPrice => new("Кровная цена", "Вместо маны тратит 12% максимального здоровья."),
        Support.Leech => new("Пиявка", "Возвращает 16% урона от ударов в виде здоровья. Цена +2."),
        Support.Cull => new("Казнь", "Добивает цель, если осталось 18% здоровья или меньше. Для хранителей порог 8%. Цена +1."),
        Support.Kindling => new("Огниво", "Превращает физический урон в огонь. Поджигает вместо исходного эффекта. Цена +1."),
        Support.OnGuard => new("Дозор", "При защите срабатывает после восстановления маны. Цель — провокатор или первый живой враг."),
        Support.OnCritical => new("Искра", "Крит другой атакой запускает умение по выбранной цели. Если она пала, цель — первый живой враг. Провокатор имеет приоритет."),
        Support.OnKill => new("Погоня", "Если другая атака убила врага до урона от состояний, умение сработает по провокатору или первому живому врагу. Если доступна и «Искра», сработает «Погоня»."),
        Support.Confluence => new("Сплетение", "Удары ×1,4 по целям с двумя и более разными состояниями. Цена +1."),
        Support.Fortify => new("Редут", "Барьер в 10% здоровья за применение. Удары ×0,9. Цена +1."),
        Support.Breach => new("Брешь", "Пробивает блок. По блокирующей цели удары ×1,3. Цена +1."),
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

    public static string? LinkBlock(Support support, SkillId id, Support[] current, Character hero)
    {
        if (hero.Rules.SelfReliant && IsReaction(support)) return "Испытание «Своими руками» запрещает реакции.";
        var facet = hero.ActiveSet.FacetOf(id);
        if (support == Support.Fan && Facets.Redirects(facet))
            return $"Снимите грань «{Facets.Describe(facet).Name}». Она уже выбирает вторую цель.";
        return LinkBlock(support, id, current, hero.Level);
    }

    public static string? LinkBlock(Support support, SkillId id, Support[] current, int level)
    {
        if (!Enum.IsDefined(support) || !Enum.IsDefined(id) || id == SkillId.Basic) return "К этому умению нельзя добавить поддержку.";
        if (IsPartyOnly(id)) return "Приёмы отряда применяются вручную без поддержек.";
        if (current.Contains(support)) return "Поддержка уже связана с этим умением.";
        if (Unlock(support) > level) return $"Требуется уровень {Unlock(support)}.";
        if (IsReaction(support) && current.Any(IsReaction)) return "Сначала снимите текущую реакцию с умения.";
        if (IsReaction(support) && current.Contains(Support.BloodPrice) ||
            support == Support.BloodPrice && current.Any(IsReaction))
            return "Реакция несовместима с «Кровной ценой».";
        var skill = Get(id);
        return support switch
        {
            Support.Fan when skill.Area => "Умение уже действует по площади.",
            Support.Echo when skill.Hits > 1 => "Умение уже бьёт несколько раз.",
            Support.Rot or Support.Kindling or Support.Contagion when current.Contains(Support.Brutality) =>
                "Сначала снимите «Жестокость». Она отключает состояния.",
            Support.Rot when skill.Effect is not (Status.Poison or Status.Burn or Status.Bleed) &&
                !current.Contains(Support.Kindling) => "Нужны яд, кровотечение или поджог от самого умения либо от «Огнива».",
            Support.Brutality when current.Contains(Support.Rot) || current.Contains(Support.Kindling) ||
                current.Contains(Support.Contagion) => "Снимите несовместимые поддержки «Гниение», «Огниво» или «Заражение».",
            Support.Kindling when skill.Type != PhysicalDamage => "«Огниво» подходит только умениям с основным физическим уроном.",
            Support.BloodPrice when current.Contains(Support.Thrift) => "Сначала снимите «Бережливость».",
            Support.Thrift when current.Contains(Support.BloodPrice) => "Сначала снимите «Кровную цену». Она заменяет расход маны расходом здоровья.",
            _ => null
        };
    }
}
