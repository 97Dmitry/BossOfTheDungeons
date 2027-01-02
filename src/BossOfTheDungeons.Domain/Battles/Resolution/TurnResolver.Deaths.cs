namespace BossOfTheDungeons.Domain.Battles.Resolution;

internal sealed partial class TurnResolver
{
    private int HurtEnemy(int i, int damage, EventKind cause, ReadOnlySpan<Effect> spent = default) =>
        HurtEnemy(new BattleEvent(cause, i, damage).By(state.Seat, spent));

    private int HurtEnemy(BattleEvent cause)
    {
        int i = cause.Subject;
        var target = state.Enemies[i];
        if (!target.Alive) return 0;
        int dealt = target.Hurt(cause.Amount);
        _events.Add(cause with { Amount = dealt });
        // Effects can expire before the queue is drained. Evaluate death conditions now.
        if (!target.Alive)
        {
            Disconnect(i);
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
            bool paid = effect.NextAt == state.Time;
            int turns = effect.Turns - (paid ? 1 : 0);
            if (turns <= 0) continue;
            if (extend && turns < Infusions.ExtensionLimit) turns++;
            int due = paid ? effect.NextAt + Initiative.Tick : effect.NextAt;
            if (target.Effects.Apply(status, effect.Power, turns, effect.Explosive, effect.ChaosBurn, due, effect.Owner))
                _events.Add(new(EventKind.Afflicted, index, Status: status) { Owner = effect.Owner });
        }
    }
}
