namespace BossOfTheDungeons.Domain.Battles;

internal readonly record struct Hit(int Damage, bool Critical, int Leech, int Barrier, int Mana);

internal static class HitRules
{
    public static Hit Calculate(Character hero, HeroStats stats, SkillPlan skill, Enemy enemy, Battle state,
        double actionMultiplier, Dice dice, bool forceCritical, bool bypassBlock, bool pierce, bool bulwark,
        bool manual, ref TechniqueRules techniques)
    {
        bool blocking = enemy.Blocking;
        bool afflicted = enemy.Effects.Active.Count > 0;
        bool shock = enemy.Effects.Has(Status.Shock);
        bool rage = hero.Path == Ascendancy.Berserker && state.Life * 2 <= stats.Life;
        bool ambush = hero.Path == Ascendancy.Assassin && enemy.Health == enemy.MaxHealth;
        bool bleeding = enemy.Effects.Has(Status.Bleed);
        bool burning = enemy.Effects.Has(Status.Burn);
        bool shattered = enemy.Effects.Has(Status.Fracture);
        int critChance = stats.CriticalChance + skill.ExtraCriticalChance;
        if (shattered && hero.Has(Talent.Scavenger)) critChance += 20;
        if (bleeding && hero.Has(Talent.SaltWound)) critChance += 10;
        if (shock && hero.Has(Talent.Static)) critChance += 10;
        if (state.Barrier > 0 && hero.Has(Talent.WardFocus)) critChance += 15;
        if (hero.Path == Ascendancy.Corsair && bleeding) critChance += 25;
        if (hero.Has(Discipline.FanKnives) && skill.Area) critChance += 20;
        bool crit = stats.CriticalChance > 0 && (forceCritical || ambush || dice.Next(100) < critChance);

        var bonus = techniques.Evaluate(hero.Training.Techniques, stats, state, skill, enemy, manual, crit);
        pierce |= bonus.Pierce;
        bypassBlock |= bonus.IgnoreBlock;
        double damage = actionMultiplier * skill.HitMultiplier(burning) * (1 + bonus.DamagePercent / 100.0);
        damage *= skill.Facet switch
        {
            Facet.Ambush when enemy.Health == enemy.MaxHealth => 1.35,
            Facet.Pursuit when enemy.Effects.Has(Status.Poison) => 1.25,
            Facet.Ferocity when crit => 1.45,
            Facet.Resonator when shock => 1.25,
            Facet.LastStand when state.Life * 2 <= stats.Life => 1.4,
            _ => 1
        };
        if (skill.Id == SkillId.Crucible && enemy.Effects.Has(Status.Burn)) damage *= 2.1;
        if (skill.Id == SkillId.Nightfall && enemy.Effects.Active.Any(e => e.Damaging)) damage *= 1.55;
        if (skill.Id == SkillId.Sweep && enemy.Effects.Has(Status.Fracture)) damage *= 1.5;
        if (bleeding) damage *= 1 + stats.GreatCutBonus / 100.0;
        if (burning && hero.Has(Talent.Bellows)) damage *= 1.15;
        if (shattered && hero.Has(Talent.Fault)) damage *= 1.15;
        if (blocking && hero.Has(Talent.RivetBreaker)) damage *= 1.25;
        if (enemy.Effects.HasDifferentKinds && hero.Has(Talent.Solstice)) damage *= 1.3;
        if (afflicted && hero.Has(Talent.CrossCut)) damage *= 1.1;
        if (stats.TwoHanded && enemy.Boss && hero.Has(Talent.GiantSlayer)) damage *= 1.35;
        if (skill.Confluence && enemy.Effects.HasDifferentKinds) damage *= 1.4;
        if (skill.Breach && blocking) damage *= 1.3;
        if (stats.Has(UniqueId.Unmask) && enemy.Effects.HasDifferentKinds)
        {
            damage *= 1.2;
            bypassBlock = true;
        }
        if (stats.Has(UniqueId.Stormglass) && shock && enemy.Effects.Has(Status.Burn)) damage *= 1.3;
        if (hero.Keepsake == Keepsake.Bellows && enemy.Effects.Has(Status.Burn)) damage *= 1.4;
        if (skill.Id == SkillId.Sparks && enemy.Effects.Has(Status.Bleed)) damage *= 1.7;
        if (hero.Has(Discipline.Thunder) && shock) damage *= 1.28;
        if (hero.Has(Discipline.Verdict) && enemy.Effects.HasDifferentKinds) damage *= 1.25;
        if (hero.Has(Discipline.Bounty) && crit && enemy.Effects.Has(Status.Poison)) damage *= 1.3;
        if (hero.Has(Discipline.Frenzy) && bleeding && state.BuffTurns > 0) damage *= 1.28;
        if (hero.Path == Ascendancy.Alchemist && enemy.Effects.Has(Status.Poison)) damage *= 1.3;
        if (hero.Has(Discipline.Battering) && blocking) damage *= 1.6;
        if (hero.Has(Discipline.Ruins) && bleeding && shattered) damage *= 1.35;
        if (hero.Has(Discipline.Torch) && burning) damage *= 1.25;
        if (hero.Has(Discipline.Exalt) && shock && burning) damage *= 1.4;
        if (hero.Has(Discipline.FirstBlood) && enemy.Health == enemy.MaxHealth) damage *= 1.5;
        if (hero.Has(Discipline.Heartshot) && crit && !skill.Area) damage *= 1.5;
        if (hero.Has(Talent.Shatter)) damage *= enemy.Effects.Has(Status.Fracture) ? 1.65 : .85;
        if (crit) damage *= stats.CriticalMultiplier / 100.0;
        if (rage) damage *= 1.65;
        if (shock && skill.Id == SkillId.Lance) damage *= 1.8;
        if (shock && hero.Has(Talent.Storm)) damage *= 1.3;
        if (hero.Path == Ascendancy.Necromancer)
            damage *= 1 + .16 * enemy.Effects.Active.Count(e => e.Damaging);

        if (hero.Path == Ascendancy.Breaker && shattered) pierce = bypassBlock = true;
        if (shattered && hero.Has(Talent.Board)) bypassBlock = true;
        if (shattered && shock && hero.Has(Discipline.Condemn)) bypassBlock = true;
        if (stats.TwoHanded && crit && hero.Has(Talent.CrushArmor)) pierce = true;
        pierce |= hero.Path == Ascendancy.Inquisitor && afflicted ||
            hero.Has(Discipline.RendVeil) && enemy.Effects.HasDifferentKinds ||
            hero.Has(Discipline.Chains) && shock || skill.Id == SkillId.Ram && shattered;
        bool plasma = shock && burning && hero.Has(Discipline.Plasma);
        int dealt = 0;
        foreach (var type in DamageParts.Types)
        {
            if (skill.Parts[type] == 0) continue;
            double part = damage * skill.Parts[type];
            bool ignoreDefense = pierce || plasma && type is DamageType.MagicalDamage or DamageType.FireDamage;
            if (state.BuffTurns > 0) part *= Rhythm.HitBonus(hero.Class, type, enemy);
            if (type == DamageType.PhysicalDamage)
            {
                if (hero.Has(Discipline.Razor) && crit) part *= 1.4;
                if (hero.Has(Talent.HalfSword)) ignoreDefense = true;
                if (bulwark && !shattered && !ignoreDefense) part *= .65;
            }
            if (type == DamageType.MagicalDamage)
            {
                if (hero.Has(Talent.SpellPierce)) ignoreDefense = true;
                if (shock && hero.Has(Talent.Cloudburst)) part *= 1.5;
            }
            if (type == DamageType.HolyDamage && state.Barrier > 0 && hero.Has(Talent.SunHammer)) part *= 1.55;
            if (type == DamageType.ChaosDamage && enemy.Effects.Has(Status.Poison) && hero.Has(Talent.HollowMoon))
                part *= 1.4;
            if (type is DamageType.MagicalDamage or DamageType.HolyDamage &&
                hero.Has(Discipline.ArmorOfLight) && state.Barrier > 0) part *= 1.32;
            int amount = DamageCalculation.Dealt(DamageCalculation.Round(part), type,
                enemy.Defense, enemy.Effects, pierce: ignoreDefense);
            if (enemy.Resonance == type && skill.Id != SkillId.Overtone)
            {
                int reduced = DamageCalculation.Round(amount * .5);
                if (reduced < amount) enemy.Resonated = true;
                amount = reduced;
            }
            dealt += amount;
        }
        if (blocking && !bypassBlock && !skill.Breach && skill.Id is not (SkillId.Ram or SkillId.Hook))
            dealt = DamageCalculation.Round(dealt * .35);
        int leech = skill.Leech + (rage ? 15 : 0) + (skill.Id == SkillId.Drain && afflicted ? 40 : 0);
        if (stats.Has(UniqueId.Retort) && enemy.Effects.Has(Status.Poison)) leech += 20;
        if (stats.Has(UniqueId.BlackSail) && crit && bleeding) leech += 24;
        if (stats.Has(UniqueId.Censer) && shock && enemy.Effects.Has(Status.Burn)) leech += 25;
        if (skill.Id == SkillId.Bloodletting && enemy.Effects.Has(Status.Poison)) leech += 32;
        if (hero.Has(Discipline.Inquest) && shock) leech += 12;
        if (hero.Has(Discipline.Siphon) && state.Barrier > 0 && enemy.Effects.Has(Status.Poison)) leech += 10;
        if (shock && hero.Has(Talent.Mercy)) leech += 12;
        if (burning && hero.Has(Talent.KindledLife)) leech += 14;
        if (bleeding)
        {
            if (hero.Has(Talent.Thirst)) leech += 16;
            if (hero.Has(Discipline.Feast) || hero.Has(Discipline.Bloodguard)) leech += 12;
        }
        if (hero.Has(Discipline.SoulDrain) && enemy.Effects.Active.Count(e => e.Damaging) >= 2)
            leech += 14;
        return new Hit(dealt, crit, leech + bonus.Leech, bonus.Barrier, bonus.Mana);
    }
}
