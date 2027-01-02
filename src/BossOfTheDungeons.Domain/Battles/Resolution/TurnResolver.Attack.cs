namespace BossOfTheDungeons.Domain.Battles.Resolution;

internal sealed partial class TurnResolver
{
    private TechniqueRules _techniques;

    private void Attack(SkillPlan skill, Command command, double multiplier, bool manual)
    {
        // Capture conditions once before spending mana, including for echoes and area hits.
        if (skill.Cost > 0 && state.Mana == stats.Mana && hero.Has(Talent.Overload)) multiplier *= 1.6;
        bool midnight = skill.Cost > 0 && state.Mana == skill.Cost && stats.Has(UniqueId.Midnight);
        bool redOath = skill.Cost > 0 && state.Life * 2 <= stats.Life && stats.Has(UniqueId.RedOath);
        _skillMana += skill.Cost;
        state.Mana -= command.ManaCost(skill);
        state.Life -= skill.LifeCost;
        bool venomFocus = skill.Id != SkillId.Basic && hero.Has(Talent.VenomFocus)
            && state.Enemies[command.Target].Effects.Has(Status.Poison);
        bool low = state.Mana * 2 <= stats.Mana;
        if (manual) _lowMana = low;
        if (low && manual && hero.Has(Talent.Bread)) Recover(stats.Life * 6 / 100);
        if (low && skill.Cost > 0 && stats.Has(UniqueId.Purse)) Recover(stats.Life * 7 / 100);
        if (low && hero.Has(Talent.Smokescreen)) GrantBarrier(stats.Life / 10);
        if (skill.Cost > 0 && state.Mana == 0 && hero.Has(Talent.EmptyWell)) multiplier *= 1.45;
        if (state.BuffTurns > 0 && hero.Has(Talent.HighTide)) multiplier *= 1.3;
        if (hero.Path == Ascendancy.Pickpocket && low) multiplier *= 1.3;
        if (hero.Has(Discipline.Starlight) && state.BuffTurns > 0) multiplier *= 1.35;
        if (hero.Has(Discipline.Escape) && state.Mana == 0) GrantBarrier(stats.Life * 15 / 100);
        if (hero.Has(Discipline.Void) && state.Mana == 0) multiplier *= 1.3;
        if (hero.Has(Discipline.Prism) && skill.Cost >= 4) GrantBarrier(stats.Life * 8 / 100);
        if (skill.Id == SkillId.Basic) GainMana(hero.ManaGain);
        if (state.Guarded && skill.Id == SkillId.Fetters) multiplier *= 1.65;
        if (state.Guarded && skill.Id == SkillId.Smite) multiplier *= 1.4;
        if (state.Guarded && skill.Facet == Facet.Reprisal) multiplier *= 1.4;
        if (skill.Id == SkillId.Requiem && state.Enemies.Count(e => e.Alive) == 1) multiplier *= 1.7;
        if (hero.Has(Discipline.Clinch) && state.Enemies.Count(e => e.Alive) == 1) multiplier *= 1.32;
        if (!skill.Area && hero.Has(Talent.Isolation) && state.Enemies.Count(e => e.Alive) == 1) multiplier *= 1.35;
        // A kill can remove protection for the next cast, never halfway through this one.
        var aura = state.AuraBearer?.Catalyst;
        var targets = AttackTargets.Select(skill, state.Enemies, command.Target);
        ApplyOnce(skill, targets, low);
        bool distilled = ExchangeWounds(skill, command.Target);
        for (int position = 0; position < targets.Count; position++)
        {
            int i = targets.Index(position);
            var enemy = state.Enemies[i];
            if (!enemy.Alive) continue;
            if (enemy.Resonance is { } type && skill.Parts[type] > 0 && skill.Id != SkillId.Overtone)
                _events.Add(new(EventKind.Resonance, i));
            double targetBonus = multiplier;
            if (aura == Catalyst.Veil && i != command.Target) targetBonus *= .6;
            bool aimed = manual && i == command.Target && i == state.LastTarget;
            if (aimed && hero.Has(Discipline.EagleEye)) targetBonus *= 1.22;
            if (skill.Area && hero.Path == Ascendancy.Falconer && i == command.Target) targetBonus *= 1.45;
            if (hero.Has(Discipline.Crosswind) && i != command.Target) targetBonus *= 1.4;
            if (i != command.Target && hero.Has(Talent.WindTunnel)) targetBonus *= 1.55;
            if (i == state.LastTarget && skill.Id == SkillId.Pin) targetBonus *= 1.2;
            if (i == command.Target)
            {
                if (aimed && hero.Has(Talent.KillZone)) targetBonus *= 1.25;
                if (skill.Area && hero.Has(Talent.Chasm)) targetBonus *= 1.35;
                if (state.BuffTurns > 0 && hero.Class == CharacterClassEnum.Ranger) targetBonus *= 1.5;
                if (i == state.LastTarget && skill.Id == SkillId.Volley) targetBonus *= 1.6;
            }
            var (first, hitCount) = targets.Series(skill, i);
            if (skill.Facet == Facet.Cleave && i == targets.Neighbour) targetBonus *= .55;
            for (int n = 0; n < hitCount && enemy.Alive; n++)
            {
                bool repeat = n > 0 || skill.Facet == Facet.Crosscut && first > 0;
                double bonus = repeat && hero.Has(Talent.FollowThrough) ? targetBonus * 1.4 : targetBonus;
                if (repeat && hero.Has(Discipline.Relentless) && enemy.Effects.Has(Status.Shock)) bonus *= 1.3;
                Strike(skill, i, enemy, bonus, manual, aimed, aura == Catalyst.Bulwark, command.Target, first + n,
                    distilled && n == 0 && i == command.Target);
            }
            if (i == command.Target && enemy.Alive && skill.Spends is { } wound)
                Discharge(skill.Id, i, enemy, wound);
            // Resonance is per action. An echoed or double hit always uses the same protection.
            if (enemy.Kind == EnemyKind.Ringer) enemy.Resonance = skill.Type;
            if (enemy.Alive && skill.Id == SkillId.Harvest)
            {
                PeriodicDamage(i, enemy, harvest: true);
                enemy.Effects.ConsumeDamage();
            }
            if (enemy.Alive && skill.Id == SkillId.Web && enemy.Effects.ExtendDamage(1, Infusions.ExtensionLimit) is > 0 and var count)
                _events.Add(new(EventKind.Extend, i, count));
            if (skill.Cull && enemy.Alive && enemy.Health * 100 <= enemy.MaxHealth * (enemy.Boss ? 8 : 18))
                HurtEnemy(i, enemy.Health, EventKind.Execution);
        }
        ResolveDeaths();
        if (midnight) GainMana(3, report: true);
        if (redOath) GainMana(2, report: true);
        if (venomFocus) GainMana(1, report: true);
    }

    // Effects of the cast, independent of hit count, living targets and critical rolls.
    private void ApplyOnce(SkillPlan skill, AttackTargets targets, bool low)
    {
        bool Affected(Func<Enemy, bool> condition)
        {
            for (int position = 0; position < targets.Count; position++)
            {
                var enemy = state.Enemies[targets.Index(position)];
                if (enemy.Alive && condition(enemy)) return true;
            }
            return false;
        }
        int percent = (skill.Id == SkillId.Bulwark ? 12 : 0) + (skill.Facet == Facet.Shelter ? 6 : 0)
            + skill.TalentBarrierPercent;
        if (hero.Has(Talent.VeinTap) && Affected(e => e.Effects.HasDifferentKinds)) GainMana(1, report: true);
        if (hero.Has(Talent.Grounding) && Affected(e => e.Effects.Has(Status.Shock))) GainMana(2, report: true);
        if (hero.Path == Ascendancy.VoidCaller && Affected(e => e.Effects.HasDifferentKinds))
        {
            percent += 10;
            if (stats.Has(UniqueId.NullShell)) Recover(stats.Life * 7 / 100);
        }
        if (stats.Has(UniqueId.DarkOrbit) && skill.Parts.Chaos > 0 && Affected(e => e.Effects.Has(Status.Shock)))
            GainMana(2, report: true);
        if (hero.Has(Discipline.Gleam) && Affected(e => e.Effects.Has(Status.Burn))) GainMana(2, report: true);
        if (hero.Has(Discipline.Kite) && skill.Area && state.Enemies.Count(e => e.Alive) > 1) GainMana(2, report: true);
        if (hero.Has(Discipline.HeatExchange) && Affected(e => e.Effects.Has(Status.Burn))) GainMana(1, report: true);
        if (hero.Has(Discipline.FalseTrail) && state.Barrier > 0 && Affected(e => e.Effects.Has(Status.Poison)))
            GainMana(1, report: true);
        if (hero.Has(Discipline.EasyPrey) && low && Affected(e => e.Effects.Has(Status.Poison))) GainMana(2, report: true);
        if ((hero.Has(Discipline.Penance) || state.Barrier > 0 && hero.Has(Discipline.DarkExchange)) &&
            Affected(e => e.Effects.HasDifferentKinds)) GainMana(2, report: true);
        if ((hero.Has(Discipline.Corona) && state.BuffTurns > 0 || hero.Has(Discipline.Vigil) && state.Barrier > 0) &&
            Affected(e => e.Effects.Has(Status.Shock))) GainMana(2, report: true);
        if (hero.Has(Discipline.BoneArmor) && Affected(e => e.Effects.Active.Count(w => w.Damaging) >= 2))
            percent += 7;
        if (hero.Has(Discipline.Rampart) && Affected(e => e.Effects.Has(Status.Fracture) && e.Effects.Has(Status.Shock)))
            percent += 9;
        if (hero.Has(Discipline.Roundup) && skill.Area && Affected(e => e.Effects.Has(Status.Bleed))) percent += 7;
        if (skill.Fortify) percent += 10;
        if (skill.Id == SkillId.Smoke) percent += 6;
        if (skill.Id == SkillId.Hex && Affected(e => e.Effects.Has(Status.Poison))) percent += 7;
        if (skill.Id == SkillId.Sanctuary && Affected(e => e.Effects.Has(Status.Shock))) percent += 12;
        if (skill.Id == SkillId.Filch && Affected(e => e.Effects.Active.Count > 0)) GainMana(2, report: true);
        if (percent > 0) GrantBarrier(stats.Life * percent / 100);
        if (skill.Id == SkillId.Cauterize && state.Wounds.Has(Status.Poison))
        {
            int count = state.Wounds.Active.Count(e => e.Kind == Status.Poison);
            state.Wounds.Remove(Status.Poison);
            _events.Add(new(EventKind.Cleanse, Amount: count));
        }
        if (skill.Id == SkillId.Vespers && state.Enemies.Any(e => e.Alive && e.Effects.Has(Status.Shock)))
            GainMana(2, report: true);
    }

    // Pay the exchange once, even if a fan strikes an earlier roster slot first.
    // Only the selected target's first hit can spend the resulting block bypass.
    private bool ExchangeWounds(SkillPlan skill, int target)
    {
        var effects = state.Enemies[target].Effects;
        if (skill.Id == SkillId.EmberWard && effects.ConsumeBurnTurn() is { } burn)
        {
            int barrier = GrantBarrier(Math.Min(burn.Power, stats.Life * 18 / 100), report: false);
            _events.Add(new BattleEvent(EventKind.WoundSpent, target, barrier, Status.Burn, Skill: skill.Id).By(state.Seat, burn));
        }
        if (skill.Id != SkillId.DistillVenom || skill.LifeCost != 0 ||
            effects.TakeDoses(2, requireAll: true) is not { Length: 2 } doses)
            return false;
        int mana = GainMana(Math.Min(skill.Cost, 3));
        _events.Add(new BattleEvent(EventKind.WoundSpent, target, mana, Status.Poison, Skill: skill.Id).By(state.Seat, doses));
        return true;
    }

    private void Strike(SkillPlan skill, int i, Enemy enemy, double multiplier, bool manual, bool aimed, bool bulwark,
        int primary, int hitIndex, bool distilled)
    {
        bool secondary = i != primary;
        _hitShocked |= enemy.Effects.Has(Status.Shock);
        _pathCharge |= hero.Has(Discipline.Bloodlust) && enemy.Effects.Has(Status.Bleed) ||
            hero.Has(Discipline.Fervor) && enemy.Effects.Has(Status.Burn);
        if (state.BuffTurns > 0 && hero.Class == CharacterClassEnum.Paladin && state.Barrier > 0) multiplier *= 1.3;
        if (state.Barrier > 0 && hero.Has(Talent.Beacon)) multiplier *= 1.22;
        if (hero.Has(Discipline.Shroud) && state.Barrier > 0) multiplier *= 1.2;
        bool surprise = state.BuffTurns > 0 && hero.Class == CharacterClassEnum.Thief && !_events.Any(e => e.Kind == EventKind.Strike);
        bool longbow = aimed && !skill.Area && stats.Has(UniqueId.Longbow);
        if (longbow) multiplier *= 1.3;
        var hit = HitRules.Calculate(hero, stats, skill, enemy, state, multiplier, dice,
            forceCritical: surprise || manual && state.Guarded && hero.Has(Discipline.Tumble),
            bypassBlock: distilled || longbow || state.BuffTurns > 0 && hero.Class == CharacterClassEnum.Rogue ||
                aimed && hero.Has(Discipline.ThroughShot) && enemy.Effects.Has(Status.Fracture) ||
                aimed && hero.Has(Discipline.Lunge) && state.LastAttack is { } last && last != skill.Id,
            pierce: aimed && (hero.Path == Ascendancy.Marksman || hero.Has(Talent.Sniper)),
            bulwark: bulwark, manual, ref _techniques);
        bool firstCritical = hit.Critical && !_events.Any(e => e.Critical);
        bool fullHealth = enemy.Health == enemy.MaxHealth;
        var rules = MatchDisciplines(skill, enemy, manual, hit.Critical, aimed, secondary);
        int power = rules == null ? hit.Damage : HitWithDisciplines(rules, hit, skill, enemy, i);
        int damage = HurtEnemy(new BattleEvent(EventKind.Strike, i, power, Critical: hit.Critical, Skill: skill.Id)
        {
            PrimaryTarget = primary,
            HitIndex = hitIndex,
            Owner = state.Seat
        });
        if (hit.Barrier > 0) GrantBarrier(hit.Barrier);
        if (hit.Mana > 0) GainMana(hit.Mana, report: true);
        if (firstCritical && hero.Has(Talent.QuickHands)) GainMana(2, report: true);
        if (firstCritical && hero.Has(Discipline.Clarity)) GainMana(1, report: true);
        if (firstCritical && hero.Has(Discipline.Scrape)) GainMana(2, report: true);
        if (firstCritical && hero.Has(Discipline.BlackFlag) && enemy.Effects.Has(Status.Bleed)) GainMana(2, report: true);
        if (firstCritical && fullHealth && hero.Has(Discipline.Retreat)) GrantBarrier(stats.Life / 10);
        if (firstCritical && hero.Path == Ascendancy.Acrobat) GrantBarrier(stats.Life * 14 / 100);
        if (firstCritical && stats.Has(UniqueId.RedSilk)) GainMana(2, report: true);
        int leech = hit.Leech + (state.BuffTurns > 0 && hero.Class == CharacterClassEnum.Warrior ? 10 : 0);
        if (hero.Has(Discipline.Providence) && state.Guarded) leech += 20;
        if (!manual && state.Barrier > 0 && hero.Has(Discipline.Grasp)) leech += 18;
        if (leech > 0) Recover(DamageCalculation.Round(damage * leech / 100.0));
        if (enemy.Alive) ApplyHitEffects(skill, i, enemy, hit, manual, fullHealth, secondary);
        if (rules != null) ApplyDisciplines(rules, skill, manual, enemy, i, damage);
    }

    private void ApplyHitEffects(SkillPlan skill, int i, Enemy enemy, Hit hit, bool manual, bool fullHealth, bool secondary)
    {
        if (skill.SlowPercent > 0 && enemy.Slows.Apply(skill.SlowPercent, state.Time + skill.SlowDuration))
            _events.Add(new(EventKind.Slowed, i, skill.SlowPercent, Skill: skill.Id));
        // A hit cannot trigger itself: Plague checks fracture before Corrosion can add it.
        var triggers = skill.Inflicts(hero, hit.Critical, burning: enemy.Effects.Has(Status.Burn),
            fractured: enemy.Effects.Has(Status.Fracture), bleeding: enemy.Effects.Has(Status.Bleed),
            poisoned: enemy.Effects.Has(Status.Poison), shocked: enemy.Effects.Has(Status.Shock), fullHealth: fullHealth,
            secondary: secondary, blocking: enemy.Blocking);
        // Pay out the old bleed after the hit but before applying any new wounds.
        if (skill.Id == SkillId.Basic && stats.Has(UniqueId.Reaper) &&
            enemy.Effects.Active.FirstOrDefault(e => e.Kind == Status.Bleed) is { } bleed)
        {
            PeriodicDamage(i, enemy, harvest: true, bleed);
            enemy.Effects.Remove(Status.Bleed);
            if (!enemy.Alive) return;
        }
        if (skill.Id == SkillId.Lance) enemy.Effects.Remove(Status.Shock);
        if (skill.Id == SkillId.Crucible && enemy.Effects.Active.FirstOrDefault(e => e.Kind == Status.Burn) is { } burn)
        {
            enemy.Effects.Remove(Status.Burn);
            _events.Add(new BattleEvent(EventKind.Extinguish, i).By(state.Seat, burn));
        }
        if (hero.Has(Talent.Shatter)) enemy.Effects.Remove(Status.Fracture);
        foreach (var status in triggers)
            ApplyStatus(skill, manual, i, enemy, status, skill.Power(status), skill.Duration);
    }

    private bool ApplyStatus(SkillPlan skill, bool manual, int index, Enemy enemy, Status status, int power, int turns)
    {
        bool explosive = status == Status.Burn && hero.Has(Talent.Pyre);
        if (!enemy.Effects.Apply(status, power, turns, explosive, skill.ChaosBurn, owner: state.Seat)) return false;
        _events.Add(new(EventKind.Afflicted, index, Status: status) { Owner = state.Seat });
        if (status == Status.Poison && manual && !skill.Area && !_fangsUsed && stats.Has(UniqueId.TwinFangs))
            CopyDose(index, power, turns - 1);
        return true;
    }

    private void CopyDose(int source, int power, int turns)
    {
        _fangsUsed = true;
        for (int i = 0; i < state.Enemies.Count; i++)
        {
            var target = state.Enemies[i];
            if (i == source || !target.Alive) continue;
            if (target.Effects.Apply(Status.Poison, power, turns, owner: state.Seat))
                _events.Add(new(EventKind.CopiedPoison, i, turns, Status.Poison) { Owner = state.Seat });
            return;
        }
    }
}
