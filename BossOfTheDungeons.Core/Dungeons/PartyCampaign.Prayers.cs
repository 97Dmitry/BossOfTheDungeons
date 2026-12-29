namespace BossOfTheDungeons.Dungeons;

public sealed partial class PartyCampaign
{
    private sealed record Entrance(int Leader, decimal[] Life, int[] Sparks, EchoContract?[] Contracts,
        Atlas.Entrance? Map, Rewards?[] Rewards, ReturnTrip?[] Trips, Rewards?[] Prizes);

    private Entrance? _entrance;
    private readonly HashSet<int> _returns = [];
    public int Returns => _returns.Count;
    public bool ReturnedAt(int decision) => _returns.Contains(decision);
    public int PrayersTriggered { get; private set; }
    public bool LastReturned { get; private set; }
    public int ElapsedTicks { get; private set; }

    private bool ValidPrayer(PartyDecision.Propose offer) => offer.Action switch
    {
        Decision.Encounter { Prayer: not Prayer.None } entry => offer.Payer is int payer && Alive(payer) &&
            Heroes[payer].Count(entry.Prayer) > 0,
        _ => offer.Payer == null
    };

    private void Enter(PartyDecision.Propose offer)
    {
        var entry = (Decision.Encounter)offer.Action;
        LastReturned = false;
        // The last vote already rechecked the payer and the complete living roster.
        if (offer.Payer is int payer) Heroes[payer].AddPrayer(entry.Prayer, -1);
        _entrance = entry.Prayer != Prayer.Return ? null : new(Leader,
            [.. Heroes.Select(h => h.LifeFraction)], [.. Heroes.Select(h => h.Count(Rescue.Spark))],
            [.. _contracts], Atlas?.BeforeDeparture(), [.. _lastRewards], [.. _lastReturns], [.. _prizes]);
        var room = entry is Decision.Enter floor ? Floor(floor.Route) : Depart(entry);
        Begin(room, entry.Prayer, offer.Payer);
    }

    private bool ReturnOnDefeat(PartyBattle battle)
    {
        var start = _entrance;
        _entrance = null;
        if (start == null || battle.Won) return false;
        Leader = start.Leader;
        if (start.Map is { } map) Atlas!.UndoDeparture(map);
        for (int i = 0; i < Heroes.Count; i++)
        {
            var hero = Heroes[i];
            hero.RestoreLife(start.Life[i]);
            hero.AddRescue(Rescue.Spark, start.Sparks[i] - hero.Count(Rescue.Spark));
        }
        start.Contracts.CopyTo(_contracts, 0);
        start.Rewards.CopyTo(_lastRewards, 0);
        start.Trips.CopyTo(_lastReturns, 0);
        start.Prizes.CopyTo(_prizes, 0);
        battle.InvokePrayer(battle.PrayerPayer!.Value);
        _returns.Add(History.Count);
        LastReturned = true;
        return true;
    }

    private void FinishPrayer(PartyBattle battle)
    {
        if (battle is { Won: true, Prayer: Prayer.Respite })
            foreach (int i in Living)
            {
                if (!battle.Members[i].DrankLastFlask || Heroes[i].Flasks == Character.MaxFlasks) continue;
                Heroes[i].Flasks++;
                battle.InvokePrayer(i, 1);
            }
        if (battle.PrayerTriggered) PrayersTriggered++;
    }
}
