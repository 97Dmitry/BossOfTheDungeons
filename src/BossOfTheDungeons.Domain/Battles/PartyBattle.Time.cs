using BossOfTheDungeons.Domain.Battles.Resolution;

namespace BossOfTheDungeons.Domain.Battles;

public sealed partial class PartyBattle
{
    private readonly record struct Actor(bool Hero, int Index);
    private readonly Queue<Actor> _pending = new();
    private int _groups;

    // Pause on a hero, leaving the rest of a tie in the queue. A flask never calls Advance.
    private void Advance()
    {
        while (!Over)
        {
            if (_pending.TryDequeue(out var actor))
            {
                if (actor.Hero)
                {
                    // A hero raised during a tie must earn fresh readiness.
                    if (Members[actor.Index].Life == 0 || Members[actor.Index].HeroReadiness < Initiative.Threshold) continue;
                    ActiveSeat = actor.Index;
                    return;
                }
                if (!Enemies[actor.Index].Alive) continue;
                EnemyTurn(actor.Index);
            }
            else if (Time == (Members[0].TicksFinished + 1) * Initiative.Tick)
                FinishTick();
            else
            {
                Jump();
                ResolveWounds();
                if (!Over) Gather();
            }
            Refresh();
        }
    }

    private void Refresh()
    {
        for (int i = 0; i < Members.Count; i++)
        {
            var member = Members[i];
            // A later wound can heal its author before the next pause for input.
            if (Heroes[i].Alive && member.Life < EchoContract.MinimumLife(_stats[i].Life))
                BelowContractMinimum = true;
            if (member.Life == 0) member.HeroReadiness = 0;
            if (member.Provoker is int source && !Enemies[source].Alive) member.Provoker = null;
            member.HeroInitiative = _stats[i].InitiativeAt(member.Barrier, member.Slows.Percent);
        }
        for (int i = 0; i < Enemies.Count; i++)
            if (!Enemies[i].Alive || _provokers[i] is int seat && Members[seat].Life == 0) _provokers[i] = null;
        _threat.RemoveAll(t => t.Time <= Time - 2 * Initiative.Tick);
    }

    private void Jump()
    {
        int now = Time;
        int next = (Members[0].TicksFinished + 1) * Initiative.Tick;
        foreach (var member in Members)
        {
            if (member.Life == 0) continue;
            next = Math.Min(next, now + Initiative.Wait(member.HeroReadiness, Initiative.Rate(member.HeroInitiative)));
            next = Math.Min(next, Math.Min(member.Slows.NextExpiry, member.Wounds.NextEvent));
        }
        foreach (var enemy in Enemies)
        {
            if (!enemy.Alive) continue;
            next = Math.Min(next, now + Initiative.Wait(enemy.Readiness, Initiative.Rate(enemy.Initiative)));
            next = Math.Min(next, Math.Min(enemy.Slows.NextExpiry, enemy.Effects.NextEvent));
        }
        foreach (var member in Members)
        {
            member.Time = next;
            member.Round = member.TicksFinished + 1;
            if (member.Life == 0) continue;
            member.HeroReadiness += (next - now) * Initiative.Rate(member.HeroInitiative);
            member.Slows.Expire(next);
            member.Wounds.Time = next;
        }
        foreach (var enemy in Enemies)
        {
            if (!enemy.Alive) continue;
            enemy.Readiness += (next - now) * Initiative.Rate(enemy.Initiative);
            enemy.Slows.Expire(next);
            enemy.Effects.Time = next;
        }
        Members[0].ExpireTactics();
    }

    private void ResolveWounds()
    {
        // Pay every wound due at this instant before deciding whether either side survived.
        foreach (int seat in Living().Where(i => Members[i].Wounds.NextEvent == Time).ToArray())
        {
            var wounds = Members[seat].Wounds;
            var resolver = Resolver(seat);
            resolver.HurtHero(wounds.DueDamage(_stats[seat].Defense), EventKind.WoundDamage);
            Report(seat, resolver.Events);
            wounds.Elapse(timed: true);
        }
        if (Enemies.Any(e => e.Alive && e.Effects.NextEvent == Time)) TurnResolver.TickPartyEnemies(this);
    }

    private void Gather()
    {
        var ready = new List<Actor>();
        foreach (int i in Living())
            if (Members[i].HeroReadiness >= Initiative.Threshold) ready.Add(new(true, i));
        for (int i = 0; i < Enemies.Count; i++)
            if (Enemies[i] is { Alive: true, Readiness: >= Initiative.Threshold }) ready.Add(new(false, i));
        if (ready.Count == 0) return;
        var order = ready.ToArray();
        if (order.Length > 1)
            _random.BattleEvent(StreamId.Initiative, Room.Depth, Time, _groups).Shuffle(order);
        foreach (var actor in order) _pending.Enqueue(actor);
        _groups++;
    }

    private void FinishTick()
    {
        bool stopped = Members.Any(m => m.InterruptedThisTick);
        foreach (var member in Members)
        {
            member.TicksFinished++;
            member.InterruptedThisTick = false;
            member.Healed = member.BarrierGained = 0;
        }
        if (Members[0].NextWave == Members[0].TicksFinished)
        {
            foreach (int seat in Living().ToArray())
            {
                if (stopped || Members[seat].Guarded)
                    _events.Add(new(Time, seat, new(EventKind.WaveStopped)));
                else
                {
                    var resolver = Resolver(seat);
                    resolver.HurtHero(Crossing.WaveDamage(_stats[seat].Life), EventKind.Wave);
                    Report(seat, resolver.Events);
                }
            }
        }
        if (Members[0].TicksFinished != Battle.RoundLimit) return;
        foreach (int seat in Living().ToArray())
        {
            Members[seat].Life = 0;
            _events.Add(new(Time, seat, new(EventKind.Collapse)));
        }
    }
}
