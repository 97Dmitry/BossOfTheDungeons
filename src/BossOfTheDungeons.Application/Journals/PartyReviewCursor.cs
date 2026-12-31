namespace BossOfTheDungeons.Application.Journals;

// Move forward on a private copy. Going back requires a fresh party because
// a turn may have spent a rescue item or changed who leads the expedition.
public sealed class PartyReviewCursor(PartyCampaign source)
{
    private PartyCampaign? _run;

    public PartyCampaign Through(int count)
    {
        if ((uint)count > source.History.Count) throw new ArgumentOutOfRangeException(nameof(count));
        if (_run == null || _run.History.Count > count)
            _run = PartyCampaign.Start(source.Roster, source.Seed, source.AttemptId);
        while (_run.History.Count < count)
        {
            var order = source.History[_run.History.Count];
            if (!_run.Play(order.Seat, order))
                throw new InvalidDataException("Не удалось восстановить историю отряда.");
        }
        return _run;
    }

    // The last voter may be the hero receiving aid. Credit the action to the proposer.
    public PartyDecision OrderAt(int position) => source.History[position] switch
    {
        PartyDecision.Confirm reply => source.History[reply.Proposal - 1],
        var order => order
    };
}
