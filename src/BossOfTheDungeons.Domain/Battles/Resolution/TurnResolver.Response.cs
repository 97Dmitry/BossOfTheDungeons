namespace BossOfTheDungeons.Domain.Battles.Resolution;

internal sealed partial class TurnResolver
{
    private void EnemyAttack(int index, Enemy enemy, Intent intent, int? protectedSeat)
    {
        int power = intent.Damage(stats.Defense, state.Wounds, state.Guarded);
        bool intercepted = state.CanIntercept(hero);
        if (intercepted)
        {
            state.InterceptSpent = true;
            bool steady = hero.Has(Discipline.StandFirm);
            int prevented = power / (steady ? 2 : 4);
            power -= prevented;
            PathEffect(steady ? Discipline.StandFirm : Discipline.Intercept, index, prevented, protectedSeat);
        }
        if (state.Guarded && stats.HasShield && hero.Has(Discipline.ShieldRim))
        {
            int prevented = power / 5;
            power -= prevented;
            if (prevented > 0) PathEffect(Discipline.ShieldRim, index, prevented);
        }
        if (state.Guarded && !state.AntidoteSpent && power > state.Barrier && hero.Has(Discipline.Antidote))
            Antidote(index, enemy, power - state.Barrier);
        int lost = HurtHero(power, EventKind.EnemyStrike, index);
        DrainAid(index, enemy, lost);
        if (state.Life <= 0) return;
        if (enemy.CanFeed(state.Wounds, intent.Kind) && lost >= 2)
        {
            int heal = Math.Min(lost / 2, enemy.MaxHealth - enemy.Health);
            heal = enemy.Heal(heal, state.TicksFinished);
            if (heal > 0) _events.Add(new(EventKind.EnemyHeal, index, heal));
        }
        if (state.Guarded)
        {
            int shock = intent.Kind == Move.Collect ? 3 : stats.Has(UniqueId.Reprisal) ? 2 : 0;
            if (shock > 0 && enemy.Effects.Apply(Status.Shock, 0, shock, owner: state.Seat))
                _events.Add(new(EventKind.Afflicted, index, Status: Status.Shock) { Owner = state.Seat });
            if (enemy.BreaksOnGuardFor(intent.Kind) && enemy.Effects.Apply(Status.Fracture, 0, 2, owner: state.Seat))
                _events.Add(new(EventKind.Afflicted, index, Status: Status.Fracture) { Owner = state.Seat });
            if (intent.Kind == Move.Cast && enemy.Effects.Apply(Status.Burn, enemy.Strength / 2, 3, owner: state.Seat))
                _events.Add(new(EventKind.Afflicted, index, Status: Status.Burn) { Owner = state.Seat });
            if (intercepted) RestoreGuardMana(Discipline.Relief, index);
            Reflect(index, enemy, intent);
            return;
        }
        if (intent.Kind == Move.Oblivion)
        {
            _events.Add(new(EventKind.Forget, index, state.Charge));
            state.Charge = 0;
        }
        if (intent.Kind is Move.Siphon or Move.Eclipse or Move.Collect && state.Mana > 0)
        {
            int drained = Math.Min(intent.Kind == Move.Eclipse ? 3 : 2, state.Mana);
            state.Mana -= drained;
            _events.Add(new(EventKind.DrainMana, index, drained));
        }
        if (intent.Effect is { } effect) Wound(index, enemy, effect);
        if (enemy.Inherited is { } legacy) Wound(index, enemy, legacy);
    }

    private void Antidote(int index, Enemy enemy, int exposed)
    {
        int needed = Math.Min(exposed, state.BarrierCapacity(stats.Life));
        if (needed <= 0 || !enemy.Effects.Has(Status.Poison) || state.Enemies.Count(e => e.Alive) != 1) return;
        int limit = needed <= stats.Life * 8 / 100 ? 1 : 2;
        var doses = enemy.Effects.TakeDoses(limit);
        state.AntidoteSpent = true;
        _events.Add(new BattleEvent(EventKind.Antidote, index, doses.Length).By(state.Seat, doses));
        GrantBarrier(stats.Life * 8 * doses.Length / 100);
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
