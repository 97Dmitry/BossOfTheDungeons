namespace BossOfTheDungeons.Dungeons;

// One instance per speculative or committed turn. No writes to the original battle or hero.
internal sealed partial class TurnResolver(Character hero, HeroStats stats, Battle state, Dice dice)
{
    private List<BattleEvent> _events = [];
    internal IReadOnlyList<BattleEvent> Events => _events;
    private Queue<Death> _deaths = new();
    private readonly record struct Death(TurnResolver Killer, int Index, int Blast, bool SpreadShock, bool Lantern, int? Pyre);
    private int _skillMana;
    private bool _lowMana;
    private bool _hitShocked;
    private bool _pathCharge;
    private bool _fangsUsed;

    public Forecast Resolve(Command command)
    {
        BeginAction(command);
        if (command.Kind == ActionKind.Guard) Guard();
        else ManualAttack(command);
        state.Guarded = command.Kind == ActionKind.Guard;
        if (!state.Over && Reaction.Match(hero, command, state, OwnEvents(_events)) is { } reaction)
            React(reaction);

        FinishAction(command, _skillMana);
        return new Forecast(state, _events.AsReadOnly());
    }

    // A party assist takes a normal turn, but has no hit or reaction.
    internal void BeginAction(Command command)
    {
        if (command.Kind == ActionKind.Guard && state.Barrier > 0 && stats.Has(UniqueId.ShieldBell))
            Recover(stats.Life * 8 / 100);
        if (hero.Class == CharacterClassEnum.Paladin && (state.BuffTurns > 0 || command.Kind == ActionKind.Empower))
            GrantBarrier(stats.Life * 12 / 100);
        if (hero.Has(Discipline.LastWall) && command.Skill == SkillId.Basic &&
            command.Kind != ActionKind.Revive && state.Life * 2 <= stats.Life)
            GrantBarrier(stats.Life * 12 / 100);
    }

    internal void FinishAction(Command command, int spent)
    {
        if (state.Tactical)
        {
            state.Provoker = null;
            state.HeroActions++;
            state.HeroReadiness -= Initiative.Threshold;
        }
        else FinishRound(command);

        IReadOnlyList<BattleEvent> rhythmEvents = state.SinceLastAction.IsEmpty
            ? _events : [.. state.SinceLastAction, .. _events];
        GainMana(Rhythm.Finish(hero, state, command, OwnEvents(rhythmEvents), spent, _lowMana, _hitShocked, _pathCharge), report: true);
        if (_events.Any(e => e.Kind == EventKind.Forget)) state.Charge = 0;
        state.SinceLastAction = [];
        if (!state.Tactical)
        {
            if (!state.Over) state.Round++;
            state.Healed = state.BarrierGained = 0;
        }
        state.Drank = false;
    }

    private void FinishRound(Command command)
    {
        TickEnemies();
        Respond(command.Kind == ActionKind.Interrupt ? command.Target : -1);
        if (!state.Over && state.NextWave == state.Round)
        {
            if (command.Kind is ActionKind.Guard or ActionKind.Interrupt)
                _events.Add(new(EventKind.WaveStopped));
            else
                HurtHero(Crossing.WaveDamage(stats.Life), EventKind.Wave);
        }
        if (!state.Over)
        {
            HurtHero(state.Wounds.Damage(stats.Defense), EventKind.WoundDamage);
            state.Wounds.Elapse();
        }
        if (!state.Over && state.Round >= Battle.RoundLimit)
        {
            state.Life = 0;
            _events.Add(new(EventKind.Collapse));
        }
    }

    private void Guard()
    {
        GainMana(hero.GuardManaGain);
        foreach (var enemy in state.Enemies)
        {
            enemy.Resonance = null;
            enemy.Resonated = false;
        }
        _events.Add(new(EventKind.Guard));
        if (stats.ShieldLineBarrier > 0) GrantBarrier(stats.ShieldLineBarrier);
        if (stats.TwoHanded && hero.Has(Talent.HeavyGuard)) GrantBarrier(stats.Life * 15 / 100);
        if (state.Life * 2 <= stats.Life && hero.Has(Talent.LastBastion)) GrantBarrier(stats.Life / 5);
        if (hero.ActiveSet.Aura == Aura.Ward) GrantBarrier(stats.Life * 8 / 100);
        if (hero.Has(Discipline.Shelter)) GrantBarrier(stats.Life / 10);
        if (hero.Path == Ascendancy.Templar) GrantBarrier(stats.Life * 16 / 100);
        bool fracture = hero.Has(Discipline.Pulse) || stats.HasShield &&
            (hero.Has(Discipline.ShieldBash) || hero.Has(Talent.IronWall));
        bool shock = hero.Has(Discipline.ThunderGuard);
        bool antidote = hero.Has(Discipline.Antidote) && state.Enemies.Count(e => e.Alive) == 1;
        bool embers = stats.Has(UniqueId.EmberRing);
        if (!fracture && !shock && !antidote && !embers) return;
        for (int i = 0; i < state.Enemies.Count; i++)
        {
            var enemy = state.Enemies[i];
            if (!enemy.Alive) continue;
            if (fracture && enemy.Effects.Apply(Status.Fracture, 0, 3, owner: state.Seat))
                _events.Add(new(EventKind.Afflicted, i, Status: Status.Fracture) { Owner = state.Seat });
            if (shock && enemy.Effects.Apply(Status.Shock, 0, 2, owner: state.Seat))
                _events.Add(new(EventKind.Afflicted, i, Status: Status.Shock) { Owner = state.Seat });
            if (embers && enemy.Effects.ExtendDamage(1, Infusions.ExtensionLimit, Status.Burn) > 0)
                _events.Add(new(EventKind.Extend, i, 1, Status.Burn));
            if (antidote && enemy.Effects.TakeDoses(2) is { Length: > 0 } doses)
            {
                _events.Add(new BattleEvent(EventKind.Antidote, i, doses.Length).By(state.Seat, doses));
                GrantBarrier(stats.Life * 8 * doses.Length / 100);
            }
        }
    }

    private void ManualAttack(Command command)
    {
        bool changed = state.LastAttack is { } last && last != command.Skill;
        bool aimed = state.LastTarget == command.Target;
        double bonus = state.Guarded && hero.Has(Talent.Riposte) ? 1.7 : 1;
        if (state.Guarded && hero.Has(Discipline.Counter)) bonus *= 1.45;
        if (state.Guarded && hero.Has(Discipline.NullBlade)) bonus *= 1.42;
        if (changed && hero.Has(Discipline.Weave)) bonus *= 1.22;
        if (changed && hero.Has(Talent.Syncopation)) bonus *= 1.25;
        if (changed && hero.Has(Talent.Footwork)) GrantBarrier(stats.Life / 20);
        if (changed && hero.Has(Talent.Sidestep)) Recover(stats.Life * 6 / 100);
        if (!aimed && state.LastTarget != null && hero.Has(Talent.Camouflage)) GrantBarrier(stats.Life / 10);
        if (changed && hero.Has(Discipline.Backstep)) GrantBarrier(stats.Life * 9 / 100);
        if (changed && aimed && hero.Has(Discipline.Flourish)) Recover(stats.Life * 7 / 100);
        if (changed && aimed && hero.Path == Ascendancy.Swashbuckler) bonus *= 1.35;
        if (changed && aimed && stats.Has(UniqueId.TwinStep)) GrantBarrier(stats.Life / 10);
        if (changed && state.LastAttack == SkillId.Basic && stats.Has(UniqueId.RaidSpurs)) bonus *= 1.45;
        if (command.Kind == ActionKind.Interrupt)
        {
            state.InterruptSpent = true;
            if (state.Tactical) Mark(command.Target);
        }
        if (command.Kind == ActionKind.Empower)
        {
            state.Charge = 0;
            state.BuffTurns = 2;
            _events.Add(new(EventKind.Empowered, Amount: state.BuffTurns));
            if (hero.Has(Talent.WarCry)) GrantBarrier(stats.Life / 10);
            GainMana(Rhythm.OpeningMana(hero, stats, state, command) - state.Mana, report: true);
        }
        if (hero.Has(Discipline.Slipstream) && state.BuffTurns > 0) GrantBarrier(stats.Life / 10);
        if (state.BuffTurns > 0 && hero.Has(Talent.SecondWind)) Recover(stats.Life * 9 / 100);
        Attack(SkillPlan.Build(hero, stats, command.Skill), command, bonus, manual: true);
        if (changed && hero.Has(Talent.Cadence)) GainMana(2, report: true);
        if (hero.Has(Discipline.Cycle) && state.LastAttack == command.Skill) GainMana(2, report: true);
        if (hero.Has(Discipline.Bolt) && aimed) GainMana(1, report: true);
    }

    private int GainMana(int amount, bool report = false)
    {
        int gain = Math.Min(stats.Mana - state.Mana, amount);
        if (gain <= 0) return 0;
        state.Mana += gain;
        if (report) _events.Add(new(EventKind.Mana, Amount: gain) { Owner = state.Seat });
        return gain;
    }

    private void React(Reaction reaction)
    {
        var skill = SkillPlan.Build(hero, stats, reaction.Skill);
        if (hero.ActiveSet.Aura == Aura.Resonance) GainMana(2, report: true);
        bool affordable = skill.Cost <= state.Mana;
        _events.Add(new(affordable ? EventKind.Reaction : EventKind.ReactionMissed,
            reaction.Target, skill.Cost, Skill: skill.Id));
        if (!affordable) return;
        if (hero.Has(Talent.ReflexWard)) GrantBarrier(stats.Life / 10);
        double multiplier = hero.Has(Discipline.Dance) ? 1.5 : 1;
        if (hero.Has(Talent.Rejoinder)) multiplier *= 1.4;
        Attack(skill, Command.Attack(skill.Id, reaction.Target), multiplier, manual: false);
        if (hero.Has(Talent.ReflexFocus)) GainMana(2, report: true);
    }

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
        ApplyOnce(skill, command.Target, low);
        bool distilled = ExchangeWounds(skill, command.Target);
        for (int i = 0; i < state.Enemies.Count; i++)
        {
            if (!skill.Area && i != command.Target) continue;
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
            for (int n = 0; n < skill.Hits && enemy.Alive; n++)
            {
                double bonus = n > 0 && hero.Has(Talent.FollowThrough) ? targetBonus * 1.4 : targetBonus;
                if (n > 0 && hero.Has(Discipline.Relentless) && enemy.Effects.Has(Status.Shock)) bonus *= 1.3;
                Strike(skill, i, enemy, bonus, manual, aimed, aura == Catalyst.Bulwark, i != command.Target,
                    distilled && n == 0 && i == command.Target);
            }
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
    private void ApplyOnce(SkillPlan skill, int target, bool low)
    {
        bool Affected(Func<Enemy, bool> condition) => skill.Area
            ? state.Enemies.Any(e => e.Alive && condition(e)) : condition(state.Enemies[target]);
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
        bool secondary, bool distilled)
    {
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
            bulwark: bulwark);
        bool firstCritical = hit.Critical && !_events.Any(e => e.Critical);
        bool fullHealth = enemy.Health == enemy.MaxHealth;
        int damage = HurtEnemy(i, hit.Damage, EventKind.Strike, hit.Critical);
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
        if (!enemy.Alive) return;
        if (state.Tactical && skill.SlowPercent > 0 && enemy.Slows.Apply(skill.SlowPercent, state.Time + skill.SlowDuration))
            _events.Add(new(EventKind.Slowed, i, skill.SlowPercent, Skill: skill.Id));
        // A hit cannot trigger itself: Plague checks fracture before Corrosion can add it.
        var triggers = skill.Inflicts(hero, hit.Critical, burning: enemy.Effects.Has(Status.Burn),
            fractured: enemy.Effects.Has(Status.Fracture), bleeding: enemy.Effects.Has(Status.Bleed),
            poisoned: enemy.Effects.Has(Status.Poison), shocked: enemy.Effects.Has(Status.Shock), fullHealth: fullHealth,
            secondary: secondary, blocking: state.IsBlocking(enemy));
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
        {
            bool explosive = status == Status.Burn && hero.Has(Talent.Pyre);
            int power = skill.Power(status);
            if (!enemy.Effects.Apply(status, power, skill.Duration, explosive, skill.ChaosBurn, owner: state.Seat)) continue;
            _events.Add(new(EventKind.Afflicted, i, Status: status) { Owner = state.Seat });
            if (status == Status.Poison && manual && !skill.Area && !_fangsUsed && stats.Has(UniqueId.TwinFangs))
                CopyDose(i, power, skill.Duration - 1);
        }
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

    private void TickEnemies()
    {
        int purifier = -1;
        bool ticked = !state.Tactical;
        for (int i = 0; i < state.Enemies.Count; i++)
        {
            var enemy = state.Enemies[i];
            if (!enemy.Alive) continue;
            if (enemy.Catalyst == Catalyst.Purifier && !enemy.Effects.Has(Status.Shock)) purifier = i;
            ticked |= enemy.Effects.Active.Any(e => e.Damaging && e.NextAt == state.Time);
            PeriodicDamage(i, enemy, harvest: false);
            if (!state.Tactical) enemy.Effects.Elapse();
        }
        // Settle all damage at this instant before deaths spread wounds. Compare
        // new doses against unpaid ticks only. Shock and fracture still apply to blasts.
        if (state.Tactical && _deaths.Count > 0)
            foreach (var enemy in state.Enemies)
                if (enemy.Alive) enemy.Effects.Elapse(timed: true, damageOnly: true);
        ResolveDeaths();
        Purge(purifier, ticked);
    }

    private void Purge(int purifier, bool ticked)
    {
        // The last turn of shock still counts. A blast can kill or shock the bearer too.
        if (!ticked || purifier < 0 || !state.Enemies[purifier].Alive || state.Enemies[purifier].Effects.Has(Status.Shock)) return;
        int removed = 0;
        foreach (var enemy in state.Enemies)
        {
            if (!enemy.Alive) continue;
            removed += enemy.Effects.Active.Count(e => e.Damaging);
            enemy.Effects.ConsumeDamage();
        }
        if (removed > 0) _events.Add(new(EventKind.Purge, purifier, removed));
    }

    private void PeriodicDamage(int index, Enemy enemy, bool harvest, Effect? bleed = null)
    {
        int power = state.Tactical && !harvest ? enemy.Effects.DueDamage(enemy.Defense)
            : bleed == null ? enemy.Effects.Damage(enemy.Defense, remaining: harvest)
            : enemy.Effects.DamagePerTurn(bleed, enemy.Defense) * bleed.Turns;
        if (power == 0) return;
        Effect[] spent = state.Seat == null || !harvest ? [] :
            bleed == null ? [.. enemy.Effects.Active.Where(e => e.Damaging)] : [bleed];
        int damage = HurtEnemy(index, WoundPower(enemy, power), harvest ? EventKind.Harvest : EventKind.Ailment, spent: spent);
        WoundBenefits(enemy, damage);
    }

    private int WoundPower(Enemy enemy, int power)
    {
        if (hero.Has(Talent.Saturation) && enemy.Effects.HasDifferentKinds) power = DamageCalculation.Round(power * 1.16);
        if (hero.Has(Discipline.DuskHarvest) && enemy.Effects.HasDifferentKinds)
            power = DamageCalculation.Round(power * 1.3);
        if (hero.Has(Discipline.Caustic) && enemy.Effects.Has(Status.Poison) && enemy.Effects.Has(Status.Fracture))
            power = DamageCalculation.Round(power * 1.2);
        if (stats.Has(UniqueId.Barbs) && enemy.Effects.Has(Status.Bleed) && enemy.Effects.Has(Status.Poison))
            power = DamageCalculation.Round(power * 1.35);
        return power;
    }

    private void WoundBenefits(Enemy enemy, int damage)
    {
        if (state.Life <= 0) return;
        if (hero.Has(Talent.BlackVeil)) GrantBarrier(stats.Life * 4 / 100);
        if (hero.Has(Talent.DarkSustenance)) Recover(DamageCalculation.Round(damage * .14));
        if (hero.Has(Discipline.Panacea)) Recover(DamageCalculation.Round(damage * .12));
        if (hero.Has(Discipline.BlackRite) && enemy.Effects.Has(Status.Shock))
            Recover(DamageCalculation.Round(damage * .08));
        if (hero.Has(Discipline.AshMantle) && enemy.Effects.Has(Status.Burn) && enemy.Effects.Has(Status.Poison))
            GrantBarrier(stats.Life * 6 / 100);
        if (hero.Has(Discipline.Distillation) && enemy.Effects.Has(Status.Poison)) GainMana(1, report: true);
        if (stats.Has(UniqueId.ThinIce) && enemy.Effects.Has(Status.Poison)) GainMana(1, report: true);
        if (hero.Has(Discipline.Net) && enemy.Effects.Has(Status.Bleed)) GrantBarrier(stats.Life * 7 / 100);
        if (hero.Path == Ascendancy.Trickster || state.BuffTurns > 0 && hero.Class == CharacterClassEnum.ShadowMage)
            GrantBarrier(DamageCalculation.Round(damage * .25));
    }

    internal int GrantBarrier(int amount, bool report = true)
    {
        int remaining = stats.Life * Battle.BarrierPercentPerTurn / 100 - state.BarrierGained;
        int gain = Math.Min(remaining, Math.Min(stats.Life / 2 - state.Barrier, amount));
        if (gain <= 0) return 0;
        state.BarrierGained += gain;
        state.Barrier += gain;
        if (report) _events.Add(new(EventKind.Barrier, Amount: gain) { Owner = state.Seat });
        return gain;
    }

    private int HurtEnemy(int i, int damage, EventKind cause, bool critical = false, ReadOnlySpan<Effect> spent = default)
    {
        var target = state.Enemies[i];
        if (!target.Alive) return 0;
        int dealt = target.Hurt(damage);
        _events.Add(new BattleEvent(cause, i, dealt, Critical: critical).By(state.Seat, spent));
        // Effects can expire before the queue is drained. Evaluate death conditions now.
        if (!target.Alive)
        {
            if (state.Tactical) Disconnect(i);
            // A reaction may select a new target before the party refreshes its queue.
            if (state.Party != null)
                foreach (var member in state.Party.Members)
                    if (member.Provoker == i) member.Provoker = null;
            int? pyre = state.Seat == null ? null : target.Effects.Active.FirstOrDefault(e => e.Explosive)?.Owner;
            if (pyre == state.Seat) pyre = null;
            int blast = stats.Blast.AtDeath(target.Effects);
            // Only the caster of the active burn owns its pyre, even if an ally dealt the last hit.
            if (pyre != null) blast -= stats.Blast.Pyre;
            _deaths.Enqueue(new(this, i, blast, stats.Has(UniqueId.WindAsh) && target.Effects.Has(Status.Shock),
                stats.Has(UniqueId.BoneLantern) && target.Effects.Active.Any(e => e.Damaging), pyre));
        }
        return dealt;
    }

    private void ResolveDeaths()
    {
        // A living -> dead transition enqueues exactly once, including chain explosions.
        while (_deaths.TryDequeue(out var death)) death.Killer.ResolveDeath(death);
    }

    private void RewardKill(bool lantern)
    {
        if (hero.Keepsake != Keepsake.Lens && state.Flasks < Character.MaxFlasks && --state.KillsToCharge == 0)
        {
            state.Flasks++;
            state.KillsToCharge = 3;
            _events.Add(new(EventKind.Recharge) { Owner = state.Seat });
        }
        if (hero.Has(Talent.Harvest)) Recover(stats.Life * 6 / 100);
        if (lantern)
        {
            GrantBarrier(stats.Life * 15 / 100);
            GainMana(2, report: true);
        }
        if (hero.Has(Discipline.Plunder)) GainMana(3, report: true);
        if (hero.Has(Discipline.SeaWolf)) Recover(stats.Life * 15 / 100);
        if (hero.Has(Discipline.Hunt)) GrantBarrier(stats.Life * 13 / 100);
        if (hero.Has(Discipline.Tithe))
        {
            GainMana(2, report: true);
            GrantBarrier(stats.Life * 15 / 100);
        }
    }

    private void ResolveDeath(Death death)
    {
        int index = death.Index;
        _events.Add(new(EventKind.Death, index) { Owner = state.Seat });
        bool alive = state.Life > 0;
        if (alive) RewardKill(death.Lantern);
        bool outbreak = alive && hero.Has(Talent.Outbreak);
        bool wildfire = alive && hero.Has(Discipline.Wildfire);
        bool trail = alive && hero.Has(Discipline.VenomTrail);
        var source = state.Enemies[index];
        var legacy = state.Room.TwinGate ? source.Type.Legacy : null;
        TurnResolver? pyre = death.Pyre is int owner && state.Party?.Members[owner].Life > 0 ? Author(owner) : null;
        int explosion = alive ? death.Blast : 0;
        if (explosion == 0 && !outbreak && !trail && !wildfire && !death.SpreadShock && legacy == null && pyre == null) return;
        for (int i = 0; i < state.Enemies.Count; i++)
        {
            var enemy = state.Enemies[i];
            if (!enemy.Alive) continue;
            if (legacy != null)
            {
                enemy.Inherited = legacy;
                _events.Add(new(EventKind.Inherit, i, Status: legacy));
            }
            if (outbreak || trail) Spread(source, enemy, i, Status.Poison, trail);
            trail = false;
            if (wildfire) Spread(source, enemy, i, Status.Burn);
            if (alive && death.SpreadShock && enemy.Effects.Apply(Status.Shock, 0, 2, owner: state.Seat))
                _events.Add(new(EventKind.Afflicted, i, Status: Status.Shock) { Owner = state.Seat });
            if (explosion != 0) Explode(source, i, explosion);
            if (enemy.Alive && pyre != null) pyre.Explode(source, i);
        }
    }

    private void Explode(Enemy source, int index, int? percent = null)
    {
        var enemy = state.Enemies[index];
        int damage = DamageCalculation.Dealt(source.MaxHealth * (percent ?? stats.Blast.Pyre) / 100,
            DamageType.ChaosDamage, enemy.Defense, enemy.Effects);
        HurtEnemy(index, damage, EventKind.Explosion);
    }

    private void Spread(Enemy source, Enemy target, int index, Status status, bool extend = false)
    {
        foreach (var effect in source.Effects.Active)
        {
            if (effect.Kind != status) continue;
            // The killing tick has already been paid. It must not hit a second
            // enemy immediately just because its roster position comes later.
            bool paid = state.Tactical && effect.NextAt == state.Time;
            int turns = effect.Turns - (paid ? 1 : 0);
            if (turns <= 0) continue;
            if (extend && turns < Infusions.ExtensionLimit) turns++;
            int due = paid ? effect.NextAt + Initiative.Tick : effect.NextAt;
            if (target.Effects.Apply(status, effect.Power, turns, effect.Explosive, effect.ChaosBurn, due, effect.Owner))
                _events.Add(new(EventKind.Afflicted, index, Status: status) { Owner = effect.Owner });
        }
    }

    private void Respond(int interrupted)
    {
        for (int i = 0; i < state.Enemies.Count && state.Life > 0; i++)
        {
            var enemy = state.Enemies[i];
            if (!enemy.Alive) continue;
            var intent = Intent.Read(enemy, state.Wounds);
            if (i == interrupted) _events.Add(new(EventKind.Interrupted, i, InterruptedMove: intent.Kind));
            else if (intent.Power == 0) _events.Add(new(EventKind.EnemyBlocked, i));
            else EnemyAttack(i, enemy, intent);
            if (enemy.Alive && enemy.Advance()) _events.Add(new(EventKind.Enrage, i));
        }
    }

    private void EnemyAttack(int index, Enemy enemy, Intent intent)
    {
        int power = intent.Damage(stats.Defense, state.Wounds, state.Guarded);
        int lost = HurtHero(power, EventKind.EnemyStrike, index);
        if (state.Tactical) DrainAid(index, enemy, lost);
        if (state.Life <= 0) return;
        if (enemy.CanFeed(state.Wounds, intent.Kind) && lost >= 2)
        {
            int heal = Math.Min(lost / 2, enemy.MaxHealth - enemy.Health);
            if (state.Tactical) heal = enemy.Heal(heal, state.TicksFinished);
            else enemy.Health += heal;
            if (heal > 0) _events.Add(new(EventKind.EnemyHeal, index, heal));
        }
        if (state.Guarded)
        {
            if (stats.Has(UniqueId.Reprisal) && enemy.Effects.Apply(Status.Shock, 0, 2, owner: state.Seat))
                _events.Add(new(EventKind.Afflicted, index, Status: Status.Shock) { Owner = state.Seat });
            if (enemy.BreaksOnGuardFor(intent.Kind) && enemy.Effects.Apply(Status.Fracture, 0, 2, owner: state.Seat))
                _events.Add(new(EventKind.Afflicted, index, Status: Status.Fracture) { Owner = state.Seat });
            if (intent.Kind == Move.Cast && enemy.Effects.Apply(Status.Burn, enemy.Strength / 2, 3, owner: state.Seat))
                _events.Add(new(EventKind.Afflicted, index, Status: Status.Burn) { Owner = state.Seat });
            double ratio = hero.Path == Ascendancy.Guardian ? .7 : hero.Has(Discipline.Reprisal) ? .55 : 0;
            if (hero.Has(Discipline.Discharge) && enemy.Effects.Has(Status.Shock)) ratio += .25;
            if (hero.Has(Talent.Retribution)) ratio += .45;
            if (ratio > 0)
            {
                int bonus = stats.Has(UniqueId.IronEcho) ? stats.Defense.Armor * 35 / 100 : 0;
                int reflected = HurtEnemy(index, DamageCalculation.Round(intent.Power * ratio) + bonus, EventKind.Reflection);
                if (hero.Has(Discipline.Mirror)) GrantBarrier(reflected * 30 / 100);
                ResolveDeaths();
            }
            return;
        }
        if (intent.Kind == Move.Oblivion)
        {
            _events.Add(new(EventKind.Forget, index, state.Charge));
            state.Charge = 0;
        }
        if (intent.Kind is Move.Siphon or Move.Eclipse && state.Mana > 0)
        {
            int drained = Math.Min(intent.Kind == Move.Siphon ? 2 : 3, state.Mana);
            state.Mana -= drained;
            if (state.Tactical || intent.Kind == Move.Eclipse)
                _events.Add(new(EventKind.DrainMana, index, drained));
        }
        if (intent.Effect is { } effect) Wound(index, enemy, effect);
        if (enemy.Inherited is { } legacy) Wound(index, enemy, legacy);
    }

    private void Wound(int index, Enemy enemy, Status status)
    {
        int dot = status is Status.Shock or Status.Fracture ? 0 : DamageCalculation.Round(enemy.Strength * .22);
        if (!state.Wounds.Apply(status, dot, 3)) return;
        _events.Add(new(EventKind.Wound, index, Status: status));
        if (state is { Prayer: Prayer.Cleansing, PrayerTriggered: false, Life: > 0 } &&
            state.Wounds.Has(Status.Bleed) && state.Wounds.Has(Status.Burn) && state.Wounds.Has(Status.Poison))
        {
            int before = state.Wounds.Active.Count;
            state.Wounds.ConsumeDamage();
            _events.Add(state.InvokePrayer(before - state.Wounds.Active.Count));
        }
    }

    internal int HurtHero(int amount, EventKind cause, int subject = -1)
    {
        if (amount <= 0) return 0;
        int absorbed = Math.Min(amount, state.Barrier);
        state.Barrier -= absorbed;
        int loss = Math.Min(state.Life, amount - absorbed);
        state.Life -= loss;
        _events.Add(new(cause, subject, loss + absorbed));
        if (cause == EventKind.EnemyStrike && state is { Prayer: Prayer.Protection, PrayerTriggered: false, Life: > 0 }
            && 4 * state.Life <= stats.Life && 4 * (state.Life + loss) > stats.Life)
        {
            int gain = GrantBarrier(stats.Life * Battle.BarrierPercentPerTurn / 100, report: false);
            _events.Add(state.InvokePrayer(gain));
        }
        return loss;
    }

    internal int Recover(int amount)
    {
        int remaining = stats.Life * Battle.HealingPercentPerTurn / 100 - state.Healed;
        int gain = Math.Min(remaining, Math.Min(amount, stats.Life - state.Life));
        if (gain <= 0) return 0;
        state.Healed += gain;
        state.Life += gain;
        _events.Add(new BattleEvent(EventKind.Leech, Amount: gain) { Owner = state.Seat });
        return gain;
    }
}
