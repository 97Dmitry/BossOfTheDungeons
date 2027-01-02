namespace BossOfTheDungeons.Domain.Battles.Resolution;

internal sealed partial class TurnResolver
{
    // Explain the change separately from the damage, mana or status event.
    private void PathEffect(Discipline source, int index, int amount, int? protectedSeat = null) =>
        _events.Add(new(EventKind.PathEffect, index, amount)
        {
            Owner = state.Seat,
            Source = source,
            ProtectedSeat = protectedSeat
        });

    private void RestoreGuardMana(Discipline source, int index)
    {
        if (!hero.Has(source)) return;
        int gain = GainMana(2, report: true);
        if (gain > 0) PathEffect(source, index, gain);
    }

    private void ThunderGuard(int index, Enemy enemy)
    {
        bool longShock = hero.Has(Discipline.Thunderclap);
        int previous = longShock ? enemy.Effects.Active.FirstOrDefault(e => e.Kind == Status.Shock)?.Turns ?? 0 : 0;
        if (!enemy.Effects.Apply(Status.Shock, 0, longShock ? 4 : 2, owner: state.Seat)) return;
        _events.Add(new(EventKind.Afflicted, index, Status: Status.Shock) { Owner = state.Seat });
        if (longShock && previous < 4) PathEffect(Discipline.Thunderclap, index, 4 - Math.Max(previous, 2));
    }

    private void Reflect(int index, Enemy enemy, Intent intent)
    {
        double ratio = hero.Path == Ascendancy.Guardian ? .7 : hero.Has(Discipline.Reprisal) ? .55 : 0;
        bool charged = hero.Has(Discipline.Discharge) && enemy.Effects.Has(Status.Shock);
        if (charged) ratio += .25;
        if (hero.Has(Talent.Retribution)) ratio += .45;
        if (ratio <= 0) return;

        int bonus = stats.Has(UniqueId.IronEcho) ? stats.Defense.Armor * 35 / 100 : 0;
        int baseDamage = DamageCalculation.Round(intent.Power * ratio) + bonus;
        int afterShock = charged && hero.Has(Discipline.Aftershock)
            ? DamageCalculation.Round(intent.Power * (ratio + .2)) + bonus
            : baseDamage;
        int rim = stats.HasShield && hero.Has(Discipline.IronRim) ? stats.Defense.Armor / 4 : 0;
        int reflected = HurtEnemy(index, afterShock + rim, EventKind.Reflection);
        int shockBonus = Math.Min(reflected, afterShock) - baseDamage;
        if (shockBonus > 0) PathEffect(Discipline.Aftershock, index, shockBonus);
        if (reflected > afterShock) PathEffect(Discipline.IronRim, index, reflected - afterShock);
        if (charged) RestoreGuardMana(Discipline.LightningRod, index);
        if (hero.Has(Discipline.Mirror)) GrantBarrier(reflected * 30 / 100);
        ResolveDeaths();
    }
}
