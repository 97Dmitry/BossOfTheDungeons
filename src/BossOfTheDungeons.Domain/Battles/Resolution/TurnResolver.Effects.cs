namespace BossOfTheDungeons.Domain.Battles.Resolution;

internal sealed partial class TurnResolver
{
    private void TickEnemies()
    {
        int purifier = -1;
        bool ticked = false;
        for (int i = 0; i < state.Enemies.Count; i++)
        {
            var enemy = state.Enemies[i];
            if (!enemy.Alive) continue;
            if (enemy.Catalyst == Catalyst.Purifier && !enemy.Effects.Has(Status.Shock)) purifier = i;
            ticked |= enemy.Effects.Active.Any(e => e.Damaging && e.NextAt == state.Time);
            PeriodicDamage(i, enemy, harvest: false);
        }
        // Settle all damage at this instant before deaths spread wounds. Compare
        // new doses against unpaid ticks only. Shock and fracture still apply to blasts.
        if (_deaths.Count > 0)
            foreach (var enemy in state.Enemies)
                if (enemy.Alive) enemy.Effects.Elapse(damageOnly: true);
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
        int power = !harvest ? enemy.Effects.DueDamage(enemy.Defense)
            : bleed == null ? enemy.Effects.Damage(enemy.Defense, remaining: harvest)
            : enemy.Effects.DamagePerTurn(bleed, enemy.Defense) * bleed.Turns;
        if (power == 0) return;
        Effect[] spent = state.Seat == null || !harvest ? [] :
            bleed == null ? [.. enemy.Effects.Active.Where(e => e.Damaging)] : [bleed];
        int damage = HurtEnemy(index, WoundPower(enemy, power), harvest ? EventKind.Harvest : EventKind.Ailment, spent: spent);
        WoundBenefits(enemy, damage);
    }

    // Value the wound while it is still active. Remove it before the
    // lethal damage check so a spent burn cannot also trigger Pyre or spread on death.
    private void Discharge(SkillId skill, int index, Enemy enemy, Status kind)
    {
        var effects = enemy.Effects;
        var wound = effects.Weakest(kind);
        if (wound == null) return;
        int power = WoundPower(enemy, effects.DamagePerTurn(wound, enemy.Defense) * Math.Min(2, wound.Turns));
        effects.Remove(wound);
        var burst = new BattleEvent(EventKind.Discharge, index, power, kind, Skill: skill)
        {
            Remaining = effects.Active.Count(e => e.Kind == kind)
        };
        int damage = HurtEnemy(burst.By(state.Seat, wound));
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
        int gain = Math.Min(state.BarrierCapacity(stats.Life), amount);
        if (gain <= 0) return 0;
        state.BarrierGained += gain;
        state.Barrier += gain;
        if (report) _events.Add(new(EventKind.Barrier, Amount: gain) { Owner = state.Seat });
        return gain;
    }
}
