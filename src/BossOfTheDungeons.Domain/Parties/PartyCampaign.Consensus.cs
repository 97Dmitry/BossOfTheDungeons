namespace BossOfTheDungeons.Domain.Parties;

public sealed partial class PartyCampaign
{
    private bool Valid(PartyDecision decision) => Alive(decision.Seat) && decision switch
    {
        PartyDecision.Propose { Action: Decision.RefundAtlas, Payer: int payer } refund =>
            refund.Seat == Leader && State == CampaignState.Camp && Atlas is { Talents.Count: > 0 } &&
            Alive(payer) && Heroes[payer].Gold >= Atlas.RefundPrice,
        PartyDecision.Propose p when p.Seat == Leader && ValidPrayer(p) => p.Action switch
        {
            Decision.Enter enter => State == CampaignState.Camp && Atlas == null &&
                Routes.Contains(enter.Route) && PartyBattle.CanBegin(Heroes),
            Decision.OpenAtlas => State == CampaignState.Completed,
            Decision.LearnAtlas learn => State == CampaignState.Camp && Atlas?.CanLearn(learn.Talent) == true,
            Decision.Venture or Decision.Trial => PartyBattle.CanBegin(Heroes) && AtlasRoom(Leader, p.Action) != null,
            Decision.Extract => State == CampaignState.Crossroads,
            Decision.EnterEcho => State == CampaignState.Crowned,
            Decision.Cache choice => Cache is { } cache && (!choice.Open || Living.All(i => cache.CanOpen(Heroes[i]))),
            Decision.Bargain deal => Trade is { } trade && (!deal.Accept || Living.All(i => trade.CanAccept(Heroes[i]))),
            Decision.Sign sign => OffersContracts && Living.All(i =>
                Heroes[i].Shards >= EchoContract.Price && Offer(i, sign) != null),
            _ => false
        },
        PartyDecision.Revive request => Preview(request) != null,
        PartyDecision.PassLead pass => pass.Seat == Leader && pass.To != Leader && Alive(pass.To),
        PartyDecision.OfferGift gift => State == CampaignState.Camp && gift.To != gift.Seat &&
            Alive(gift.To) && Gift(gift.Seat, gift.ItemId) != null,
        _ => false
    };

    private int ExitBudget => 1 + Living.Count();

    public bool CanProposeCache(bool open) => CanProposeVisit(new Decision.Cache(open));
    public bool CanProposeTrade(bool accept) => CanProposeVisit(new Decision.Bargain(accept));

    private bool CanProposeVisit(Decision action)
    {
        var proposal = new PartyDecision.Propose(Leader, action);
        return Pending?.Decision is not PartyDecision.Revive && Valid(proposal) &&
            DecisionsLeft >= ProposalBudget(proposal, Living.Count());
    }

    private int ProposalBudget(PartyDecision decision, int votes)
    {
        // Only reserve on proposal. Each reply consumes one reserved entry.
        // A camp visit must still leave room to choose and fight the next hall.
        bool visit = decision is PartyDecision.Propose { Action: Decision.Cache or Decision.Bargain };
        int fight = visit || decision is PartyDecision.Propose { Action: Decision.Encounter }
            ? 2 * Initiative.MaxActions * votes : 0;
        int reserve = visit || decision is PartyDecision.Propose { Action: Decision.Venture or Decision.Trial } ||
            State == CampaignState.Crossroads && decision is not PartyDecision.Propose { Action: Decision.Extract }
            ? ExitBudget : 0;
        if (decision is PartyDecision.Revive) reserve = RevivalBudget();
        return 1 + votes + fight + reserve;
    }

    private bool Propose(PartyDecision decision)
    {
        if (!Valid(decision)) return false;
        // An offer already expresses the consent of the giver. For a common
        // transition even the leader explicitly confirms the final terms.
        ImmutableArray<int> required = decision switch
        {
            PartyDecision.Revive request => [request.Seat, request.To],
            PartyDecision.PassLead pass => [pass.To],
            PartyDecision.OfferGift gift => [gift.To],
            _ => [.. Living]
        };
        if (DecisionsLeft < ProposalBudget(decision, required.Length)) return false;
        Pending = new PartyProposal(History.Count + 1, decision, required, []);
        return true;
    }

    private bool Confirm(PartyDecision.Confirm reply)
    {
        if (Pending is not { } proposal || proposal.Number != reply.Proposal ||
            !proposal.Waiting.Contains(reply.Seat) || !Valid(proposal.Decision) ||
            proposal.Decision is PartyDecision.Propose && !proposal.Required.SequenceEqual(Living)) return false;
        if (proposal.Confirmed.Length + 1 < proposal.Required.Length)
        {
            Pending = proposal with { Confirmed = proposal.Confirmed.Add(reply.Seat) };
            return true;
        }

        Pending = null;
        switch (proposal.Decision)
        {
            case PartyDecision.Revive request:
                Revive(request);
                break;
            case PartyDecision.PassLead pass:
                Leader = pass.To;
                break;
            case PartyDecision.OfferGift gift:
                TransferGift(gift);
                break;
            case PartyDecision.Propose { Action: Decision.Encounter } entry:
                if (Cache != null) ResolveCache(false);
                if (Trade != null) ResolveTrade(false);
                Enter(entry);
                break;
            case PartyDecision.Propose { Action: Decision.Cache choice }:
                ResolveCache(choice.Open);
                break;
            case PartyDecision.Propose { Action: Decision.Bargain deal }:
                ResolveTrade(deal.Accept);
                break;
            case PartyDecision.Propose { Action: Decision.EnterEcho }:
                foreach (var camp in _camps) camp.EnterEcho();
                break;
            case PartyDecision.Propose { Action: Decision.OpenAtlas }:
                var atlas = new Atlas();
                foreach (var camp in _camps) camp.OpenAtlas(atlas);
                break;
            case PartyDecision.Propose { Action: Decision.LearnAtlas learn }:
                Atlas!.Learn(learn.Talent);
                break;
            case PartyDecision.Propose { Action: Decision.RefundAtlas, Payer: int payer }:
                Atlas!.Refund(Heroes[payer]);
                break;
            case PartyDecision.Propose { Action: Decision.Extract }:
                Extract();
                break;
            case PartyDecision.Propose { Action: Decision.Sign sign }:
                Sign(sign);
                break;
        }
        return true;
    }

    private bool Decline(PartyDecision.Decline reply)
    {
        if (Pending is not { } proposal || proposal.Number != reply.Proposal ||
            reply.Seat != proposal.Decision.Seat && !proposal.Required.Contains(reply.Seat)) return false;
        Pending = null;
        return true;
    }

    // Loading an unfinished vote must neither execute it nor leave valid old replies.
    public void CancelPending()
    {
        if (Pending is { } proposal)
            Play(new PartyDecision.Decline(proposal.Decision.Seat, proposal.Number));
    }
}
