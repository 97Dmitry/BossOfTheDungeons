namespace BossOfTheDungeons.Domain.Parties;

public sealed partial class PartyCampaign
{
    // Only the owner of the fallen hero may consent on their behalf. They
    // are not required to vote on other proposals, including new fights.
    public Revival? Preview(PartyDecision.Revive request)
    {
        if (Pending?.Decision is PartyDecision.Brace || !Alive(request.Seat) ||
            request.To < 0 || request.To >= Heroes.Count || Alive(request.To) ||
            Heroes[request.Seat].Count(request.Item) == 0) return null;
        var target = Heroes[request.To];
        if (request.Item == Rescue.Seal && State is CampaignState.Camp or CampaignState.Crossroads)
            return target.PreviewSeal();
        if (request.Item == Rescue.Spark && Battle?.ActiveSeat == request.Seat &&
            _entrants.Contains(request.To) && !Battle.Members[request.To].Raised)
        {
            var stats = Battle.StatsFor(request.To);
            return new(Math.Max(1, stats.Life / 4), stats, stats, target.Resurrections);
        }
        return null;
    }

    private void Revive(PartyDecision.Revive request)
    {
        Heroes[request.Seat].AddRescue(request.Item, -1);
        if (request.Item == Rescue.Seal)
            Heroes[request.To].Resurrect();
        else
        {
            var battle = Battle!;
            battle.Raise(request.Seat, request.To);
            Resolve(battle, drank: false);
        }
    }
}
