namespace BossOfTheDungeons.Domain.Parties;

public sealed record PartyMember(string Name, CharacterClassEnum Class);

// A seat identifies the actor throughout the expedition, including while dead.
public abstract record PartyDecision(int Seat)
{
    public sealed record Personal(int Seat, Decision Action) : PartyDecision(Seat);
    public sealed record Act(int Seat, Command Action) : PartyDecision(Seat);
    public sealed record Propose(int Seat, Decision Action, int? Payer = null) : PartyDecision(Seat);
    public sealed record Confirm(int Seat, int Proposal) : PartyDecision(Seat);
    public sealed record Decline(int Seat, int Proposal) : PartyDecision(Seat);
    public sealed record PassLead(int Seat, int To) : PartyDecision(Seat);
    public sealed record Revive(int Seat, int To, Rescue Item) : PartyDecision(Seat);
    public sealed record Brace(int Seat, int Partner) : PartyDecision(Seat);
    // Workshop votes never enter the official campaign or its file format.
    public sealed record Passage(int Seat, string HallId, string ExitId) : PartyDecision(Seat);
    public sealed record OfferGift(int Seat, int To, int ItemId) : PartyDecision(Seat);
}

public sealed record PartyProposal(int Number, PartyDecision Decision, ImmutableArray<int> Required,
    ImmutableArray<int> Confirmed)
{
    public IEnumerable<int> Waiting => Required.Except(Confirmed);
}
