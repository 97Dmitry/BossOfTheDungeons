namespace BossOfTheDungeons.Dungeons;

internal readonly record struct Hit(int Damage, bool Critical, int Leech);

internal static class HitRules
{
    public static Hit Calculate(Character hero, HeroStats stats, SkillPlan skill, Enemy enemy, int life,
        double actionMultiplier, Dice dice)
    {
        bool afflicted = enemy.Effects.Active.Count > 0;
        bool shock = enemy.Effects.Has(Status.Shock);
        bool rage = hero.Path == Ascendancy.Berserker && life * 2 <= stats.Life;
        bool ambush = hero.Path == Ascendancy.Assassin && enemy.Health == enemy.MaxHealth;
        bool crit = stats.CriticalChance > 0 && (ambush || dice.Next(100) < stats.CriticalChance);

        double damage = skill.Hit * actionMultiplier;
        if (hero.Has(Talent.Shatter)) damage *= enemy.Effects.Has(Status.Fracture) ? 1.65 : .85;
        if (crit) damage *= stats.CriticalMultiplier / 100.0;
        if (rage) damage *= 1.65;
        if (shock && skill.Id == SkillId.Lance) damage *= 1.8;
        if (shock && hero.Has(Talent.Storm)) damage *= 1.3;
        if (hero.Path == Ascendancy.Necromancer)
            damage *= 1 + .16 * enemy.Effects.Active.Count(e => e.Damaging);

        bool pierce = hero.Path == Ascendancy.Inquisitor && afflicted;
        int dealt = DamageCalculation.Dealt(DamageCalculation.Round(damage), skill.Type,
            enemy.Defense, enemy.Effects, pierce: pierce);
        if (enemy.Intent == Move.Block) dealt = DamageCalculation.Round(dealt * .35);
        if (enemy.Resonance == skill.Type) dealt = DamageCalculation.Round(dealt * .5);
        int leech = skill.Leech + (rage ? 15 : 0) + (skill.Id == SkillId.Drain && afflicted ? 40 : 0);
        if (hero.Has(Talent.Thirst) && enemy.Effects.Has(Status.Bleed)) leech += 16;
        return new Hit(dealt, crit, leech);
    }
}
