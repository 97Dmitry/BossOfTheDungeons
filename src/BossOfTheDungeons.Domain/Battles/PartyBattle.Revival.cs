namespace BossOfTheDungeons.Domain.Battles;

public sealed partial class PartyBattle
{
    // Both consents are checked by PartyCampaign before entering this method.
    // The usual personal turn costs and passives apply without rolling an attack.
    internal void Raise(int seat, int target)
    {
        ActiveSeat = null;
        _events = [];
        Events = _events.AsReadOnly();
        var action = new Command(ActionKind.Revive, Target: target);
        var caster = Resolver(seat);
        caster.BeginAction(action);
        Members[seat].Guarded = false;
        caster.FinishAction(action, 0);
        Report(seat, caster.Events);

        var member = Members[target];
        member.Raised = true;
        member.Life = Math.Max(1, _stats[target].Life / 4);
        member.HeroReadiness = member.Barrier = member.BuffTurns = 0;
        member.Guarded = false;
        member.Provoker = null;
        member.Wounds.Cleanse();
        member.Wounds.Time = Time;
        member.Slows.Cleanse();
        _events.Add(new(Time, target, new BattleEvent(EventKind.Revived, Amount: member.Life) { Owner = seat }));
        Refresh();
        Advance();
    }
}
