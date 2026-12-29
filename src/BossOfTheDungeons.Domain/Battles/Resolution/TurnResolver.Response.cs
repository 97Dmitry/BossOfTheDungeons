namespace BossOfTheDungeons.Domain.Battles.Resolution;

internal sealed partial class TurnResolver
{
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
