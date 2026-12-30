namespace BossOfTheDungeons.Domain.Abilities;

public enum Facet { None, Ambush, Pursuit, Siphon, Shelter, Tenacity, Ferocity, Resonator, LastStand, Grace, Reprisal }

public static class Facets
{
    public const int UnlockLevel = 3;

    public static (Facet First, Facet Second) For(SkillId id) => id switch
    {
        SkillId.SteelStrike => (Facet.Tenacity, Facet.Reprisal),
        SkillId.DoubleStrike => (Facet.Ambush, Facet.Pursuit),
        SkillId.FireBall => (Facet.Tenacity, Facet.Grace),
        SkillId.Sunder => (Facet.Shelter, Facet.Ambush),
        SkillId.Storm => (Facet.Tenacity, Facet.Shelter),
        SkillId.Harvest => (Facet.Siphon, Facet.Pursuit),
        SkillId.Drain => (Facet.LastStand, Facet.Grace),
        SkillId.Lance => (Facet.Resonator, Facet.Ferocity),
        SkillId.Plague => (Facet.Tenacity, Facet.Pursuit),
        SkillId.Bulwark => (Facet.Shelter, Facet.LastStand),
        SkillId.Ram => (Facet.Reprisal, Facet.Ferocity),
        SkillId.Fetters => (Facet.Tenacity, Facet.Resonator),
        SkillId.Needles => (Facet.Tenacity, Facet.Siphon),
        SkillId.Bloodletting => (Facet.LastStand, Facet.Pursuit),
        SkillId.Web => (Facet.Ambush, Facet.Grace),
        SkillId.Crucible => (Facet.Pursuit, Facet.Ferocity),
        SkillId.Sparks => (Facet.Resonator, Facet.Grace),
        SkillId.Cauterize => (Facet.Shelter, Facet.Siphon),
        SkillId.Overtone => (Facet.Reprisal, Facet.Grace),
        SkillId.Vespers => (Facet.Resonator, Facet.Shelter),
        SkillId.Requiem => (Facet.LastStand, Facet.Ambush),
        SkillId.Hex => (Facet.Tenacity, Facet.Pursuit),
        SkillId.Nightfall => (Facet.Siphon, Facet.Grace),
        SkillId.Hook => (Facet.Ambush, Facet.Reprisal),
        SkillId.Sweep => (Facet.Tenacity, Facet.Ferocity),
        SkillId.Filch => (Facet.Pursuit, Facet.Siphon),
        SkillId.Smoke => (Facet.Grace, Facet.Tenacity),
        SkillId.Smite => (Facet.Resonator, Facet.Reprisal),
        SkillId.Sanctuary => (Facet.Resonator, Facet.LastStand),
        SkillId.Pin => (Facet.Ambush, Facet.Tenacity),
        SkillId.Volley => (Facet.Ferocity, Facet.Grace),
        SkillId.EmberWard => (Facet.Shelter, Facet.Grace),
        SkillId.DistillVenom => (Facet.Pursuit, Facet.Reprisal),
        SkillId.Slow => (Facet.Grace, Facet.Reprisal),
        SkillId.HeavyAir => (Facet.Shelter, Facet.Resonator),
        _ => (Facet.None, Facet.None)
    };

    public static Node Describe(Facet facet) => facet switch
    {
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
