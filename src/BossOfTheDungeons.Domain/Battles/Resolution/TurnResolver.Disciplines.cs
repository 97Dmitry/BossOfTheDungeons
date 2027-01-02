namespace BossOfTheDungeons.Domain.Battles.Resolution;

internal sealed partial class TurnResolver
{
    private HashSet<Discipline>? _spentDisciplines;

    private void PathEffect(Discipline source, int index, int amount, int? protectedSeat = null, Status? conversion = null) =>
        _events.Add(new(EventKind.PathEffect, index, amount, conversion)
        {
            Owner = state.Seat,
            Source = source,
            ProtectedSeat = protectedSeat
        });

    // Match before spending any wounds or applying the hit. A reaction shares the
    // action's allowance. Separate resolvers keep the forecast and each party member independent.
    private List<PathRule>? MatchDisciplines(SkillPlan skill, Enemy enemy, bool manual, bool critical,
        bool aimed, bool secondary)
    {
        List<PathRule>? matches = null;
        foreach (var rule in hero.PathRules)
        {
            if (_spentDisciplines?.Contains(rule.Source) == true) continue;
            if (secondary && rule.When is Trigger.NewTarget or Trigger.Aimed or Trigger.Duel) continue;
            if (skill.NoEffects && rule.Bonus is PathBonus.Slow or PathBonus.Fracture or PathBonus.Shock or
                PathBonus.Bleed or PathBonus.Burn or PathBonus.Poison or PathBonus.Extend) continue;
            if (!TechniqueRules.Matches(rule.When, stats, state, skill, enemy, manual, critical, aimed)) continue;
            (_spentDisciplines ??= []).Add(rule.Source);
            (matches ??= []).Add(rule);
        }
        return matches;
    }

    private int HitWithDisciplines(List<PathRule> rules, Hit hit, SkillPlan skill, Enemy enemy, int index)
    {
        int damage = hit.Damage;
        foreach (var rule in rules)
        {
            if (damage >= enemy.Health) break;
            int extra = rule.Bonus switch
            {
                PathBonus.Damage => DamageCalculation.Round(hit.Damage * rule.Value / 100.0),
                PathBonus.MissingLife => (stats.Life - state.Life) * rule.Value / 100,
                PathBonus.Armour => stats.Defense.Armor * rule.Value / 100,
                PathBonus.WoundPower => enemy.Effects.Active.Where(e => e.Damaging).Sum(e => e.Power) * rule.Value / 100,
                PathBonus.ManaCost => skill.Cost * rule.Value,
                _ => 0
            };
            if (extra <= 0) continue;
            extra = Math.Min(extra, enemy.Health - damage);
            damage += extra;
            PathEffect(rule.Source, index, extra);
        }
        return HurtEnemy(index, damage, EventKind.Strike, hit.Critical);
    }

    private void ApplyDisciplines(List<PathRule> rules, SkillPlan skill, bool manual, Enemy enemy,
        int index, int damage)
    {
        foreach (var rule in rules)
        {
            int value = rule.Value;
            bool converted = rule.Bonus == PathBonus.Burn && skill.BurnToPoison;
            int amount = rule.Bonus switch
            {
                PathBonus.Mana => GainMana(value, report: true),
                PathBonus.Ward => GrantBarrier(stats.Life * value / 100),
                PathBonus.Heal => Recover(stats.Life * value / 100),
                PathBonus.Leech => Recover(DamageCalculation.Round(damage * value / 100.0)),
                _ when !enemy.Alive => 0,
                PathBonus.Slow => Slow(value),
                PathBonus.Extend => enemy.Effects.ExtendDamage(value, Infusions.ExtensionLimit),
                PathBonus.Fracture => Apply(Status.Fracture, value),
                PathBonus.Shock => Apply(Status.Shock, value),
                PathBonus.Poison => Wound(Status.Poison, value),
                PathBonus.Burn => Wound(converted ? Status.Poison : Status.Burn, value),
                PathBonus.Bleed => Wound(Status.Bleed, value),
                _ => 0
            };
            if (amount > 0) PathEffect(rule.Source, index, amount, conversion: converted ? Status.Poison : null);
        }

        int Slow(int percent)
        {
            if (!enemy.Slows.Apply(percent, state.Time + 2 * Initiative.Tick)) return 0;
            _events.Add(new(EventKind.Slowed, index, percent) { Owner = state.Seat });
            return percent;
        }

        int Wound(Status kind, int percent) => Apply(kind, 3, DamageCalculation.Round(damage * percent / 100.0));

        int Apply(Status kind, int turns, int power = 0)
        {
            if (!ApplyStatus(skill, manual, index, enemy, kind, power, turns)) return 0;
            return power == 0 ? turns : power;
        }
    }
}
