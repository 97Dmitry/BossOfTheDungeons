namespace BossOfTheDungeons.Domain.Battles;

public sealed partial class PartyBattle
{
    // Store doubled amounts so two small assists count exactly as much as one large one.
    private readonly record struct Threat(int Time, int Seat, int? Enemy, int Twice);
    private readonly List<Threat> _threat = [];

    internal void Report(int seat, IReadOnlyList<BattleEvent> events)
    {
        foreach (var entry in events)
        {
            int owner = entry.Owner ?? seat;
            _events.Add(new(Time, owner, entry));
            if (entry.Kind is EventKind.Strike or EventKind.Ailment or EventKind.Harvest or
                EventKind.Reflection or EventKind.Explosion or EventKind.Execution or EventKind.Discharge)
                _threat.Add(new(Time, owner, entry.Subject, 2 * entry.Amount));
            if (entry.Kind is EventKind.EnemyStrike or EventKind.Ailment or EventKind.Death or EventKind.Afflicted)
            {
                var member = Members[owner];
                member.SinceLastAction = member.SinceLastAction.Add(entry);
            }
        }
    }

    private void EnemyTurn(int index)
    {
        var enemy = Enemies[index];
        var random = _random.BattleEvent(StreamId.Tactics, Room.Depth, index, enemy.TurnsTaken);
        var action = EnemyOption.Select(Options(index), random);
        // The enemy chooses its intended victim before a guardian can step in.
        // A stopped heavy blow spends no interception and keeps its original target.
        if (action.Attacks && !Members[action.Victim].Guarded && !(enemy.Marked && Intent.IsHeavy(action.Kind)))
        {
            for (int seat = 0; seat < Members.Count; seat++)
            {
                if (!Members[seat].CanIntercept(Heroes[seat])) continue;
                action = action with { ProtectedSeat = action.Victim, Victim = seat };
                break;
            }
        }
        var resolver = Resolver(action.Victim);
        resolver.EnemyTurn(index, action);
        enemy.Readiness -= Initiative.Threshold;
        _provokers[index] = null;
        Report(action.Victim, resolver.Events);
    }

    internal int[] ThreatBySeat(int index)
    {
        var threat = new int[Members.Count];
        foreach (var entry in _threat)
            if (entry.Enemy == null || entry.Enemy == index) threat[entry.Seat] += entry.Twice;
        return threat;
    }

    internal IReadOnlyList<EnemyOption> Options(int index)
    {
        var options = new List<EnemyOption>();
        var threat = ThreatBySeat(index);
        int highest = Living().Max(i => threat[i]);
        int first = Living().First();
        foreach (int seat in Living())
        {
            bool forcedElsewhere = _provokers[index] is int source && source != seat;
            foreach (var option in Resolver(seat).Evaluate(index, allowAttack: !forcedElsewhere))
            {
                var action = option.Action;
                // An enemy's self-defence and aid to another enemy have no hero target.
                if (seat != first && (action.Target >= 0 || action.Kind == Move.Block)) continue;
                int bonus = action.Attacks && highest > 0 && threat[seat] == highest ? 5 : 0;
                options.Add(new(action with { Victim = seat }, Math.Min(100, option.Score + bonus)));
            }
        }
        return options.OrderBy(o => o.Action.Kind).ThenBy(o => o.Action.Target).ThenBy(o => o.Action.Victim).ToArray();
    }
}
