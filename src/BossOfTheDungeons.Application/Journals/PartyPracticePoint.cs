namespace BossOfTheDungeons.Application.Journals;

public sealed class PartyPracticePoint
{
    private readonly PartyCampaign _source;
    private readonly int _start;
    public PartyDecision? Suggested { get; }
    public bool CanContinue { get; }

    private PartyPracticePoint(PartyCampaign source, int start, PartyDecision? suggested, bool canContinue)
    {
        _source = source;
        _start = start;
        Suggested = suggested;
        CanContinue = canContinue;
    }

    private static bool CombatOrder(PartyDecision decision) =>
        decision is PartyDecision.Act or PartyDecision.Brace or PartyDecision.Revive { Item: Rescue.Spark };

    // SQLite shows every vote. A recording only shows the last one. Both
    // must reopen a joint action before the offer, with no votes cast.
    public static PartyPracticePoint? At(PartyCampaign source, int position)
    {
        var orders = source.History;
        if ((uint)position >= orders.Count || source.CurrentHall != null) return null;
        int first = orders[position] is PartyDecision.Confirm reply ? reply.Proposal - 1 : position;
        var order = orders[first];
        int after = first + 1;
        while (after < orders.Count && orders[after] is PartyDecision.Confirm) after++;
        if (source.Pending?.Number == first + 1 || after < orders.Count && orders[after] is PartyDecision.Decline)
            return null;

        if (order is PartyDecision.Propose { Action: Decision.Encounter })
        {
            // The entrance includes the ambush. If it ended the fight the
            // next entry belongs to camp, even on a return to the same floor.
            if (after == first + 1 || (after < orders.Count ? !CombatOrder(orders[after]) : source.Battle == null))
                return null;
            return new(source, after, null, false);
        }
        return CombatOrder(order) ? new(source, first, order, after == orders.Count && source.Battle != null) : null;
    }

    public PartyPractice Start(bool continueBattle = false)
    {
        if (continueBattle && !CanContinue)
            throw new InvalidOperationException("Продолжить можно только с последнего действия незавершённого боя.");

        // Resolve the end only on selection. Browsing a long campaign should
        // never replay the entire party for every row of its journal.
        int end = _start;
        var history = _source.History;
        while (end < history.Count && (CombatOrder(history[end]) || history[end] is PartyDecision.Confirm))
            end++;
        var original = new PartyReviewCursor(_source).Through(end);
        return new(original, continueBattle ? end : _start);
    }
}
