namespace BossOfTheDungeons.Domain.Abilities;

public enum Facet
{
    None, Ambush, Pursuit, Siphon, Shelter, Tenacity, Ferocity, Resonator, LastStand, Grace, Reprisal,
    Firebolt, Detonation, Cleave, OpenWound, Crosscut, VenomBurst
}

public static class Facets
{
    public const int UnlockLevel = 3;

    public static ImmutableArray<Facet> For(SkillId id) => id switch
    {
        SkillId.SteelStrike => [Facet.Tenacity, Facet.Reprisal, Facet.Cleave, Facet.OpenWound],
        SkillId.DoubleStrike => [Facet.Ambush, Facet.Pursuit, Facet.Crosscut, Facet.VenomBurst],
        SkillId.FireBall => [Facet.Tenacity, Facet.Grace, Facet.Firebolt, Facet.Detonation],
        SkillId.Sunder => [Facet.Shelter, Facet.Ambush],
        SkillId.Storm => [Facet.Tenacity, Facet.Shelter],
        SkillId.Harvest => [Facet.Siphon, Facet.Pursuit],
        SkillId.Drain => [Facet.LastStand, Facet.Grace],
        SkillId.Lance => [Facet.Resonator, Facet.Ferocity],
        SkillId.Plague => [Facet.Tenacity, Facet.Pursuit],
        SkillId.Bulwark => [Facet.Shelter, Facet.LastStand],
        SkillId.Ram => [Facet.Reprisal, Facet.Ferocity],
        SkillId.Fetters => [Facet.Tenacity, Facet.Resonator],
        SkillId.Needles => [Facet.Tenacity, Facet.Siphon],
        SkillId.Bloodletting => [Facet.LastStand, Facet.Pursuit],
        SkillId.Web => [Facet.Ambush, Facet.Grace],
        SkillId.Crucible => [Facet.Pursuit, Facet.Ferocity],
        SkillId.Sparks => [Facet.Resonator, Facet.Grace],
        SkillId.Cauterize => [Facet.Shelter, Facet.Siphon],
        SkillId.Overtone => [Facet.Reprisal, Facet.Grace],
        SkillId.Vespers => [Facet.Resonator, Facet.Shelter],
        SkillId.Requiem => [Facet.LastStand, Facet.Ambush],
        SkillId.Hex => [Facet.Tenacity, Facet.Pursuit],
        SkillId.Nightfall => [Facet.Siphon, Facet.Grace],
        SkillId.Hook => [Facet.Ambush, Facet.Reprisal],
        SkillId.Sweep => [Facet.Tenacity, Facet.Ferocity],
        SkillId.Filch => [Facet.Pursuit, Facet.Siphon],
        SkillId.Smoke => [Facet.Grace, Facet.Tenacity],
        SkillId.Smite => [Facet.Resonator, Facet.Reprisal],
        SkillId.Sanctuary => [Facet.Resonator, Facet.LastStand],
        SkillId.Pin => [Facet.Ambush, Facet.Tenacity],
        SkillId.Volley => [Facet.Ferocity, Facet.Grace],
        SkillId.EmberWard => [Facet.Shelter, Facet.Grace],
        SkillId.DistillVenom => [Facet.Pursuit, Facet.Reprisal],
        SkillId.Slow => [Facet.Grace, Facet.Reprisal],
        SkillId.HeavyAir => [Facet.Shelter, Facet.Resonator],
        _ => []
    };

    public static ImmutableArray<Facet> Options(SkillId id) => For(id).Add(Facet.None);

    internal static bool Redirects(Facet facet) => facet is Facet.Cleave or Facet.Crosscut;

    public static string? Blocked(SkillSet set, SkillId id, Facet facet)
    {
        if (!set.Skills.Contains(id)) return "Сначала поставьте приём в этот набор.";
        if (set.FacetOf(id) == facet) return "Грань уже выбрана.";
        if (facet != Facet.None && !For(id).Contains(facet)) return "Эта грань не подходит к приёму.";
        if (Redirects(facet) && set.Links.TryGetValue(Support.Fan, out var fan) && fan == id)
            return "Снимите «Веер». Эта грань сама выбирает вторую цель.";
        return null;
    }

    public static Node Describe(Facet facet) => facet switch
    {
        Facet.Firebolt => new("Огненная стрела", "Одна цель. Удары и сила ран ×1,4. Базовая цена −1 маны."),
        Facet.Detonation => new("Взрыв", "После ударов гасит поджог выбранной цели. Сразу наносит урон за оставшиеся такты, до двух. Базовая цена +1 маны."),
        Facet.Cleave => new("Размах", "Задевает следующего живого врага по кругу. По нему удары ×0,55. Базовая цена +1 маны."),
        Facet.OpenWound => new("Вскрыть рану", "После ударов снимает кровотечение выбранной цели. Сразу наносит урон за оставшиеся такты, до двух. Базовая цена +1 маны."),
        Facet.Crosscut => new("Скрестить клинки", "Последний удар достанется следующему живому врагу по кругу. Если враг один, все удары получит он. Удары ×0,9. Базовая цена −1 маны."),
        Facet.VenomBurst => new("Выжать яд", "После ударов тратит одну дозу яда на выбранной цели. Сразу наносит урон за оставшиеся такты, до двух. Берёт самую слабую дозу. Базовая цена +1 маны."),
        Facet.None => new("Без грани", "Умение действует как обычно. Все связи сохраняются."),
        Facet.Ambush => new("Засада", "Удар по цели с полным здоровьем ×1,35."),
        Facet.Pursuit => new("Травля", "Удар по отравленной цели ×1,25."),
        Facet.Siphon => new("Вампиризм", "Ещё 10% урона от ударов возвращаются в виде здоровья."),
        Facet.Shelter => new("Укрытие", "Даёт барьер на 6% здоровья за применение. Удары ×0,9."),
        Facet.Tenacity => new("Стойкость", "Состояния от этого приёма длятся на такт дольше."),
        Facet.Ferocity => new("Свирепость", "Критические удары ×1,45."),
        Facet.Resonator => new("Созвучие", "Удары по целям под шоком ×1,25."),
        Facet.LastStand => new("Последний шанс", "Если у вас не больше половины здоровья, удары ×1,4."),
        Facet.Grace => new("Лёгкость", "Цена в мане −1, минимум 1. Удары ×0,88. Расход здоровья не меняется."),
        Facet.Reprisal => new("Возмездие", "После защиты удары ×1,4."),
        _ => throw new ArgumentOutOfRangeException(nameof(facet))
    };
}
