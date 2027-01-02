namespace BossOfTheDungeons.Domain.Battles.Resolution;

internal sealed partial class TurnResolver
{
    private void Mark(int target)
    {
        state.Enemies[target].Marked = true;
        _events.Add(new(EventKind.Marked, target));
    }

    private void Disconnect(int index)
    {
        if (state.Provoker == index) state.Provoker = null;
        var dead = state.Enemies[index];
        dead.Marked = false;
        dead.BoostUntil = 0;
        dead.BreakAid();
        foreach (var ally in state.Enemies)
            if (ally.AllySource == index) ally.BreakAid();
    }

    // Evaluate the same effects as a real action, ignoring pending interrupts.
    // Enemy actions use no hit rolls; only the final weighted choice consumes random input.
    internal Battle ProjectEnemyAction(int index, EnemyAction action)
    {
        var copy = state.Copy();
        new TurnResolver(hero, stats, copy, dice).Apply(index, action);
        return copy;
    }

    internal IReadOnlyList<EnemyOption> Evaluate(int index, bool allowAttack = true)
    {
        var options = new List<EnemyOption>();
        Battle? strike = null;
        foreach (var action in EnemyAction.Legal(hero, state, index))
        {
            if (!allowAttack && action.Attacks) continue;
            var copy = ProjectEnemyAction(index, action);
            // Strike is first in the stable move order. Reuse its projection, including reflection.
            if (action.Kind == Move.Strike) strike = copy;
            else if (strike != null && EnemyOption.WastedWound(action.Kind, index, strike, copy)) continue;
            if (EnemyOption.ScorePosition(state, copy, index, action) is int score)
                options.Add(new(action, score));
        }
        return options;
    }

    internal void EnemyTurn(int index, EnemyAction action)
    {
        var actor = state.Enemies[index];
        actor.Blocking = false;
        bool interrupted = actor.Marked && Intent.IsHeavy(action.Kind);
        if (interrupted)
        {
            state.InterruptedThisTick = true;
            _events.Add(new(EventKind.Interrupted, index, InterruptedMove: action.Kind));
        }
        else
        {
            if (actor.Marked) _events.Add(new(EventKind.MissedInterrupt, index));
            _events.Add(new(EventKind.EnemyMove, index, action.Target, ExecutedMove: action.Kind));
            Apply(index, action);
        }

        actor.Marked = false;
        // Even a guarded or interrupted Oblivion spends its place in the cycle.
        if (action.Kind == Move.Oblivion && state.Room.Visit is { Trial: true }) actor.Oblivions++;
        actor.BreakAid();
        actor.Resonated = false;
        if (action.Kind is Move.Flare or Move.Toll) actor.BoostUntil = 0;
        actor.Energy = action.Kind == Move.Strike
            ? Math.Min(Enemy.MaxEnergy, actor.Energy + 2)
            : actor.Energy - action.Cost;
        actor.TurnsTaken++;
        if (!actor.Alive || !actor.Boss) return;
        if (!actor.Enraged && actor.Health * 2 <= actor.MaxHealth)
        {
            actor.Enraged = true;
            _events.Add(new(EventKind.Enrage, index));
        }
        else if (actor.Enraged && !actor.ThirdPhase && actor.Kind is EnemyKind.Kiln or EnemyKind.Ringer &&
            actor.Health * 4 <= actor.MaxHealth)
        {
            actor.ThirdPhase = true;
            _events.Add(new(EventKind.ThirdPhase, index));
        }
    }

    private void Apply(int index, EnemyAction action)
    {
        var actor = state.Enemies[index];
        actor.Blocking = action.Kind == Move.Block;
        if (action.Target >= 0)
        {
            var ally = state.Enemies[action.Target];
            actor.AidReady = actor.TurnsTaken + 3;
            switch (action.Kind)
            {
                case Move.Aid:
                    ally.AllySource = index;
                    ally.AidUntil = state.Time + 2 * Initiative.Tick;
                    break;
                case Move.Restore:
                    int gain = ally.Heal(ally.MaxHealth * Battle.HealingPercentPerTurn / 100, state.TicksFinished);
                    if (gain > 0) _events.Add(new(EventKind.EnemyHeal, action.Target, gain));
                    break;
                case Move.Cleanse:
                    ally.Effects.Cleanse();
                    ally.Slows.Cleanse();
                    _events.Add(new(EventKind.AllyCleanse, action.Target));
                    break;
            }
            return;
        }

        switch (action.Kind)
        {
            case Move.Block:
                _events.Add(new(EventKind.EnemyBlocked, index));
                return;
            case Move.Taunt:
                actor.TauntReady = actor.TurnsTaken + 2;
                state.Provoker = index;
                _events.Add(new(EventKind.Provoked, index));
                return;
            case Move.Slow:
                if (state.Slows.Apply(20, state.Time + 2 * Initiative.Tick))
                    _events.Add(new(EventKind.Slowed, Amount: (int)stats.EffectiveSlow(20)));
                return;
        }

        double multiplier = actor.BoostUntil > state.Time && action.Kind is Move.Flare or Move.Toll ? 1.25 : 1;
        if (!state.Guarded && state.Room.Visit is { Trial: true } trial && Intent.IsHeavy(action.Kind))
            multiplier *= TrialEffect(index, trial);
        if (!state.Guarded && actor.AllySource is int source && state.Enemies[source].Kind == EnemyKind.Oracle)
        {
            multiplier *= 1.25;
            _events.Add(new(EventKind.AidPower, index));
        }
        EnemyAttack(index, actor, Intent.Read(actor, state.Wounds, action.Kind, multiplier), action.ProtectedSeat);
        if (!actor.ThirdPhase || !actor.Alive) return;
        if (action.Kind == Move.Burn && !state.Guarded || action.Kind == Move.Siphon && actor.Resonated)
        {
            actor.BoostUntil = state.Time + 2 * Initiative.Tick;
            _events.Add(new(EventKind.Boost, index));
        }
    }

    private double TrialEffect(int index, Crossing trial)
    {
        var actor = state.Enemies[index];
        var source = trial.District == District.Heart
            ? trial.TrialOrder[^(1 + actor.Oblivions % trial.TrialOrder.Length)]
            : trial.District;
        switch (source)
        {
            case District.Foundry when !actor.Effects.Has(Status.Fracture) && state.Barrier >= 2:
                int lost = state.Barrier / 2;
                state.Barrier -= lost;
                _events.Add(new(EventKind.TrialBarrier, index, lost));
                break;
            case District.Gardens when state.Wounds.Has(Status.Poison) && state.Flasks > 0:
                state.Flasks--;
                _events.Add(new(EventKind.TrialFlask, index, 1));
                break;
            case District.Observatory when state.Mana < 3:
                _events.Add(new(EventKind.TrialPower, index));
                return 1.25;
        }
        return 1;
    }

    private void DrainAid(int index, Enemy actor, int lost)
    {
        if (state.Guarded || lost == 0 || state.Mana == 0 || actor.AllySource is not int source ||
            state.Enemies[source].Kind != EnemyKind.Leech) return;
        int drain = Math.Min(state.Mana, 2);
        state.Mana -= drain;
        _events.Add(new(EventKind.AidDrain, index, drain));
    }
}
