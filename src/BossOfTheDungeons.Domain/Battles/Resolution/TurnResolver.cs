namespace BossOfTheDungeons.Domain.Battles.Resolution;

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
}
