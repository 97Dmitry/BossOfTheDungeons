using BossOfTheDungeons.Domain.Battles.Resolution;

namespace BossOfTheDungeons.Domain.Battles;

public sealed record BracePlan(int Seat, int Partner, int Cost, int ActorBarrier, int PartnerBarrier)
{
    public const int ManaCost = 1;
    public const int BarrierPercent = 15;
}

public sealed partial class PartyBattle
{
    private int BraceAmount(int seat) => _stats[seat].Life * BracePlan.BarrierPercent / 100;

    // Both gains are net of barriers already granted this tick. Only the
    // proposer begins a turn, so only their Paladin's Vow can precede the gain.
    public BracePlan? Brace(int seat, int partner)
    {
        if (Over || ActiveSeat != seat || seat == partner || (uint)partner >= Members.Count ||
            Members[seat].Life <= 0 || Members[partner].Life <= 0 ||
            Members[seat].Mana < BracePlan.ManaCost || Members[partner].Mana < BracePlan.ManaCost) return null;

        int Gain(int recipient)
        {
            int life = _stats[recipient].Life;
            int capacity = Members[recipient].BarrierCapacity(life);
            if (recipient == seat)
                capacity -= TurnResolver.VowBarrier(Heroes[seat], Members[seat], life, ActionKind.Brace);
            return Math.Min(BraceAmount(recipient), capacity);
        }

        int mine = Gain(seat), theirs = Gain(partner);
        return mine > 0 && theirs > 0 ? new(seat, partner, BracePlan.ManaCost, mine, theirs) : null;
    }

    // PartyCampaign has revalidated the same two seats on confirmation.
    // The partner pays mana without losing readiness, buffs or a pending turn.
    internal void ApplyBrace(int seat, int partner)
    {
        ActiveSeat = null;
        _events = [new(Time, seat, new(EventKind.Braced, partner, BracePlan.ManaCost))];
        Events = _events.AsReadOnly();
        var action = new Command(ActionKind.Brace, Target: partner);
        var caster = Resolver(seat);
        caster.BeginAction(action);
        Members[seat].Guarded = false;
        Members[seat].Mana -= BracePlan.ManaCost;
        Members[partner].Mana -= BracePlan.ManaCost;
        caster.GrantBarrier(BraceAmount(seat));
        Report(seat, caster.Events);
        int before = caster.Events.Count;

        GrantAid(seat, partner, action.Skill, BraceAmount(partner));

        caster.FinishAction(action, BracePlan.ManaCost);
        if (caster.Events.Count > before) Report(seat, caster.Events.Skip(before).ToArray());
        Refresh();
        Advance();
    }
}
