namespace BossOfTheDungeons.Dungeons;

internal readonly record struct Hit(int Damage, bool Critical, int Leech);

internal static class HitRules
{
    public static Hit Calculate(Character hero, HeroStats stats, SkillPlan skill, Enemy enemy, int life,
        double actionMultiplier, Dice dice, bool forceCritical = false, bool bypassBlock = false)
    {
        bool afflicted = enemy.Effects.Active.Count > 0;
        bool shock = enemy.Effects.Has(Status.Shock);
        bool rage = hero.Path == Ascendancy.Berserker && life * 2 <= stats.Life;
        bool ambush = hero.Path == Ascendancy.Assassin && enemy.Health == enemy.MaxHealth;
        bool crit = stats.CriticalChance > 0 && (forceCritical || ambush || dice.Next(100) < stats.CriticalChance);

        double damage = skill.Hit * actionMultiplier;
        damage *= skill.Facet switch
        {
            Facet.Ambush when enemy.Health == enemy.MaxHealth => 1.35,
            Facet.Pursuit when enemy.Effects.Has(Status.Poison) => 1.25,
            Facet.Ferocity when crit => 1.45,
            Facet.Resonator when shock => 1.25,
            Facet.LastStand when life * 2 <= stats.Life => 1.4,
            _ => 1
        };
        if (skill.Id == SkillId.Crucible && enemy.Effects.Has(Status.Burn)) damage *= 2.1;
        if (skill.Id == SkillId.Nightfall && enemy.Effects.Active.Any(e => e.Damaging)) damage *= 1.55;
        if (skill.Id == SkillId.Sweep && enemy.Effects.Has(Status.Fracture)) damage *= 1.5;
        if (skill.Confluence && enemy.Effects.HasDifferentKinds) damage *= 1.4;
        if (skill.Breach && enemy.Intent == Move.Block) damage *= 1.3;
        if (hero.Keepsake == Keepsake.Bellows && enemy.Effects.Has(Status.Burn)) damage *= 1.4;
        if (skill.Id == SkillId.Sparks && enemy.Effects.Has(Status.Bleed)) damage *= 1.7;
        if (hero.School == Discipline.Thunder && shock) damage *= 1.28;
        if (hero.Mastery == Discipline.Verdict && enemy.Effects.HasDifferentKinds) damage *= 1.25;
        if (hero.Mastery == Discipline.Bounty && crit && enemy.Effects.Has(Status.Poison)) damage *= 1.3;
        if (hero.Has(Talent.Shatter)) damage *= enemy.Effects.Has(Status.Fracture) ? 1.65 : .85;
        if (crit) damage *= stats.CriticalMultiplier / 100.0;
        if (rage) damage *= 1.65;
        if (shock && skill.Id == SkillId.Lance) damage *= 1.8;
        if (shock && hero.Has(Talent.Storm)) damage *= 1.3;
        if (hero.Path == Ascendancy.Necromancer)
            damage *= 1 + .16 * enemy.Effects.Active.Count(e => e.Damaging);

        bool pierce = hero.Path == Ascendancy.Inquisitor && afflicted ||
            skill.Id == SkillId.Ram && enemy.Effects.Has(Status.Fracture);
        int dealt = DamageCalculation.Dealt(DamageCalculation.Round(damage), skill.Type,
            enemy.Defense, enemy.Effects, pierce: pierce);
        if (enemy.Intent == Move.Block && !bypassBlock && !skill.Breach && skill.Id is not (SkillId.Ram or SkillId.Hook))
            dealt = DamageCalculation.Round(dealt * .35);
        if (enemy.Resonance == skill.Type && skill.Id != SkillId.Overtone) dealt = DamageCalculation.Round(dealt * .5);
        int leech = skill.Leech + (rage ? 15 : 0) + (skill.Id == SkillId.Drain && afflicted ? 40 : 0);
        if (skill.Id == SkillId.Bloodletting && enemy.Effects.Has(Status.Poison)) leech += 32;
        if (enemy.Effects.Has(Status.Bleed))
        {
            if (hero.Has(Talent.Thirst)) leech += 16;
            if (hero.Mastery == Discipline.Feast) leech += 12;
        }
        if (hero.Mastery == Discipline.SoulDrain && enemy.Effects.Active.Count(e => e.Damaging) >= 2)
            leech += 14;
        return new Hit(dealt, crit, leech);
    }
}
