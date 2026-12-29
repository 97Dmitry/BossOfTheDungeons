namespace BossOfTheDungeons.Domain.Battles.Resolution;

internal sealed partial class TurnResolver
{
    private const int HeroPosition = -1;

    // Run only on entry or after a committed action. A ready group is shuffled
    // once, including when a player pauses halfway through it to use a flask.
    internal Forecast Advance(RunRandom random, Func<Battle, int, Dice, EnemyAction>? policy = null)
    {
        while (!state.Over)
        {
            if (!state.Pending.IsEmpty)
            {
                int actor = state.Pending[0];
                state.Pending = state.Pending.RemoveAt(0);
                if (actor == HeroPosition)
                {
                    state.Contract = state.Contract?.Observe(state, stats.Life, awaitingInput: true);
                    break;
                }
                var enemy = state.Enemies[actor];
                if (!enemy.Alive) continue;
                var choice = random.BattleEvent(StreamId.Tactics, state.Room.Depth, actor, enemy.TurnsTaken);
                var action = policy?.Invoke(state, actor, choice) ?? EnemyOption.Select(Evaluate(actor), choice);
                EnemyTurn(actor, action);
                enemy.Readiness -= Initiative.Threshold;
                CheckContract();
            }
            else if (state.Time == (state.TicksFinished + 1) * Initiative.Tick)
            {
                FinishTick();
                CheckContract();
            }
            else
            {
                Jump();
                ResolveEffects();
                if (!state.Over) Gather(random);
            }
        }
        state.HeroInitiative = stats.InitiativeAt(state.Barrier, state.Slows.Percent);
        state.SinceLastAction = [.. _events];
        return new Forecast(state, _events.AsReadOnly());
    }

    private void CheckContract() => state.Contract = state.Contract?.Observe(state, stats.Life);

    private void Jump()
    {
        int rate = Initiative.Rate(stats.InitiativeAt(state.Barrier, state.Slows.Percent));
        int next = Math.Min((state.TicksFinished + 1) * Initiative.Tick,
            state.Time + Initiative.Wait(state.HeroReadiness, rate));
        next = Math.Min(next, Math.Min(state.Slows.NextExpiry, state.Wounds.NextEvent));
        foreach (var enemy in state.Enemies)
        {
            if (!enemy.Alive) continue;
            next = Math.Min(next, state.Time + Initiative.Wait(enemy.Readiness, Initiative.Rate(enemy.Initiative)));
            next = Math.Min(next, Math.Min(enemy.Slows.NextExpiry, enemy.Effects.NextEvent));
        }

        int elapsed = next - state.Time;
        state.HeroReadiness += elapsed * rate;
        state.Slows.Expire(next);
        state.Wounds.Time = next;
        foreach (var enemy in state.Enemies)
        {
            if (!enemy.Alive) continue;
            enemy.Readiness += elapsed * Initiative.Rate(enemy.Initiative);
            enemy.Slows.Expire(next);
            enemy.Effects.Time = next;
        }
        state.Time = next;
        state.Round = state.TicksFinished + 1;
        state.ExpireTactics();
    }

    private void ResolveEffects()
    {
        // Shock and fracture are still present for damage due at their expiry.
        if (state.Enemies.Any(e => e.Alive && e.Effects.NextEvent == state.Time))
        {
            TickEnemies();
            CheckContract();
        }
        if (!state.Over && state.Wounds.NextEvent == state.Time)
        {
            HurtHero(state.Wounds.DueDamage(stats.Defense), EventKind.WoundDamage);
            CheckContract();
        }
        foreach (var enemy in state.Enemies) enemy.Effects.Elapse(timed: true);
        state.Wounds.Elapse(timed: true);
    }

    private void Gather(RunRandom random)
    {
        var ready = new List<int>();
        if (state.HeroReadiness >= Initiative.Threshold) ready.Add(HeroPosition);
        for (int i = 0; i < state.Enemies.Count; i++)
            if (state.Enemies[i] is { Alive: true, Readiness: >= Initiative.Threshold })
                ready.Add(i);
        if (ready.Count == 0) return;
        var order = ready.ToArray();
        if (order.Length > 1)
            random.BattleEvent(StreamId.Initiative, state.Room.Depth, state.Time, state.Groups).Shuffle(order);
        state.Pending = [.. order];
        state.Groups++;
    }

    private void FinishTick()
    {
        state.TicksFinished++;
        if (state.NextWave == state.TicksFinished)
        {
            if (state.Guarded || state.InterruptedThisTick) _events.Add(new(EventKind.WaveStopped));
            else HurtHero(Crossing.WaveDamage(stats.Life), EventKind.Wave);
        }
        if (!state.Over && state.TicksFinished == Battle.RoundLimit)
        {
            state.Life = 0;
            _events.Add(new(EventKind.Collapse));
        }
        state.InterruptedThisTick = false;
        state.Healed = state.BarrierGained = 0;
    }
}
