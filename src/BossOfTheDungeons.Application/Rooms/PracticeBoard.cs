namespace BossOfTheDungeons.Application.Rooms;

// Local players and remote guests choose the same orders. Only the controller
// of the seat asked to vote sees a confirmation button.
internal sealed class PracticeBoard(PartyPractice practice, IPartyBoard board)
{
    public PartyPractice Practice => practice;
    public PartyCampaign Run => practice.Run;

    public IReadOnlyList<BoardChoice> Choices(int seat)
    {
        if (practice.Finished) return [];
        if (Run.Pending is not { } proposal) return board.Choices(Run, seat, 0, null);
        var choices = new List<BoardChoice>();
        if (proposal.Waiting.Contains(seat))
            choices.Add(new("yes", "Подтвердить", new PartyDecision.Confirm(seat, proposal.Number)));
        if (proposal.Required.Contains(seat) || proposal.Decision.Seat == seat)
            choices.Add(new("no", "Отказаться", new PartyDecision.Decline(seat, proposal.Number)));
        return choices;
    }

    public string[]? Preview(int seat, string action) =>
        Run.Pending == null && Choices(seat).FirstOrDefault(c => c.Id == action) is { } choice
            ? board.Preview(Run, seat, choice, 0, null) : null;

    public bool Play(int seat, string action) =>
        Choices(seat).FirstOrDefault(c => c.Id == action) is { } choice && practice.Play(seat, choice.Decision);

    public string[] Lines(int seat) =>
        practice.Finished ? practice.Comparison() : board.Describe(Run, seat, 0, null);

    public RoomBattle? Battle(Func<int, bool> present)
    {
        if (Run.Battle is not { } battle) return null;
        var frame = RoomBattle.Capture(battle, present, Run.ResolvedCombat);
        if (Run.Pending?.Decision is not PartyDecision.Brace pair || Run.Preview(pair) is not { } plan)
            return frame;
        return frame with { Brace = new(plan.Seat, plan.Partner, plan.Cost, plan.ActorBarrier, plan.PartnerBarrier) };
    }

    public RoomBattle? FinalBattle(Func<int, bool> present) =>
        practice.Finished ? RoomBattle.Capture(Run.LastBattle!, present) : null;
}
