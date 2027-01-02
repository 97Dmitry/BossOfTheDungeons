namespace BossOfTheDungeons.Domain.Battles;

internal readonly record struct StrikeBonuses(int DamagePercent, int Leech, int Barrier, int Mana, bool Pierce, bool IgnoreBlock);

// One ledger per actor's action, including extra targets, later hits and the response.
internal struct TechniqueRules
{
    private HashSet<Talent>? _spent;

    internal StrikeBonuses Evaluate(ImmutableArray<Technique> techniques, HeroStats stats, Battle state,
        SkillPlan skill, Enemy enemy, bool manual, bool critical)
    {
        if (techniques.IsEmpty) return default;
        int damage = 0, leech = 0, barrier = 0, mana = 0;
        bool pierce = false, ignoreBlock = false;
        foreach (var technique in techniques)
        {
            if (!Matches(technique.Trigger, stats, state, skill, enemy, manual, critical)) continue;
            if (technique.Benefit is Benefit.Mana or Benefit.Ward && !(_spent ??= []).Add(technique.Source)) continue;

            switch (technique.Benefit)
            {
                case Benefit.Damage: damage += technique.Value; break;
                case Benefit.Leech: leech += technique.Value; break;
                case Benefit.Ward: barrier += stats.Life * technique.Value / 100; break;
                case Benefit.Mana: mana += technique.Value; break;
                case Benefit.Pierce: pierce = true; break;
                case Benefit.IgnoreBlock: ignoreBlock = true; break;
                default: throw new ArgumentOutOfRangeException(nameof(techniques));
            }
        }
        return new(damage, leech, barrier, mana, pierce, ignoreBlock);
    }

    internal static bool Matches(Trigger trigger, HeroStats stats, Battle state, SkillPlan skill,
        Enemy enemy, bool manual, bool critical, bool aimed = false) => trigger switch
        {
            Trigger.Full => enemy.Health == enemy.MaxHealth,
            Trigger.Wounded => enemy.Health < enemy.MaxHealth,
            Trigger.Dying => enemy.Health <= enemy.MaxHealth / 3,
            Trigger.Boss => enemy.Boss,
            Trigger.Blocking => enemy.Blocking,
            Trigger.Alone => state.Enemies.Count(e => e.Alive) == 1,
            Trigger.Crowd => state.Enemies.Count(e => e.Alive) >= 2,
            Trigger.Clean => enemy.Effects.Active.Count == 0,
            Trigger.Marked => enemy.Effects.Active.Count != 0,
            Trigger.Mixed => enemy.Effects.HasDifferentKinds,
            Trigger.Bleed => enemy.Effects.Has(Status.Bleed),
            Trigger.Fracture => enemy.Effects.Has(Status.Fracture),
            Trigger.Poison => enemy.Effects.Has(Status.Poison),
            Trigger.Burning => enemy.Effects.Has(Status.Burn),
            Trigger.Shock => enemy.Effects.Has(Status.Shock),
            Trigger.Sepsis => enemy.Effects.Has(Status.Bleed) && enemy.Effects.Has(Status.Poison),
            Trigger.Plasma => enemy.Effects.Has(Status.Burn) && enemy.Effects.Has(Status.Shock),
            Trigger.Desperate => state.Life <= stats.Life / 2,
            Trigger.LowMana => state.Mana <= stats.Mana / 2,
            Trigger.Guarded => state.Guarded,
            Trigger.Barrier => state.Barrier > 0,
            Trigger.Single => !skill.Area,
            Trigger.Area => skill.Area,
            Trigger.Series => skill.Hits > 1,
            Trigger.Basic => skill.Id == SkillId.Basic,
            Trigger.Costly => skill.Cost >= 4,
            Trigger.Spell => skill.Cost > 0,
            Trigger.Change => manual && state.LastAttack is { } last && last != skill.Id,
            Trigger.Repeat => manual && state.LastAttack == skill.Id,
            Trigger.Reaction => !manual,
            Trigger.Critical => critical,
            Trigger.BloodPrice => skill.LifeCost > 0,
            Trigger.Empowered => state.BuffTurns > 0,
            Trigger.Aura => stats.Aura != Aura.None,
            Trigger.Aimed => manual && aimed,
            Trigger.NewTarget => manual && !aimed,
            Trigger.Wounds => enemy.Effects.Active.Count(e => e.Damaging) >= 2,
            Trigger.Acid => enemy.Effects.Has(Status.Poison) && enemy.Effects.Has(Status.Fracture),
            Trigger.Charred => enemy.Effects.Has(Status.Burn) && enemy.Effects.Has(Status.Poison),
            Trigger.Cut => enemy.Effects.Has(Status.Bleed) && enemy.Effects.Has(Status.Fracture),
            Trigger.Holy => skill.Parts.Holy > 0,
            Trigger.Chaos => skill.Parts.Chaos > 0,
            Trigger.Flame => skill.Parts.Fire > 0,
            Trigger.Empty => state.Mana == 0,
            Trigger.Shielded => stats.HasShield,
            Trigger.AfterBasic => manual && state.LastAttack == SkillId.Basic && skill.Id != SkillId.Basic,
            Trigger.Duel => manual && state.LastAttack is { } previous && previous != skill.Id &&
                aimed,
            _ => throw new ArgumentOutOfRangeException(nameof(trigger))
        };
}
