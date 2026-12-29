namespace BossOfTheDungeons.Domain.Campaigns;

// Position is the entrance decision in the immutable part of History. A return can
// give two encounters the same depth, but never the same journal position.
public sealed record EncounterLog(int Position, Dungeon Room, Prayer Prayer, bool Returned)
{
    internal BattleEvent? FinalPrayer { get; init; }
}

public sealed partial class Campaign
{
    private readonly List<EncounterLog> _encounters = [];
    public IReadOnlyList<EncounterLog> Encounters { get; }
    public int Returns { get; private set; }
    public int PrayersTriggered { get; private set; }
    public bool LastReturned => _encounters.Count > 0 && _encounters[^1].Returned;

    // During combat health and flasks are held by Battle until FinishFight.
    // Only direct-route recovery can change the hero before that boundary.
    private sealed record Entrance(decimal Life, int Turns, int Kills, EchoContract? Contract,
        Atlas.Entrance? Map, Rewards? Rewards);
    private Entrance? _entrance;

    private bool PreparePrayer(Dungeon room, Prayer prayer)
    {
        if (prayer != Prayer.None)
        {
            int reserve = 1 + 2 * Initiative.MaxActions + (room.Visit == null ? 0 : 1);
            if (Rules.HasGoal || Hero.Count(prayer) == 0 || DecisionsLeft < reserve) return false;
            Hero.AddPrayer(prayer, -1);
        }
        _entrance = prayer == Prayer.Return
            ? new(Hero.LifeFraction, Turns, Kills, Contract, Atlas?.BeforeDeparture(), LastRewards) : null;
        _encounters.Add(new(History.Count, room, prayer, false));
        return true;
    }

    private void FinalPrayer(Battle battle, int amount)
    {
        var entry = battle.InvokePrayer(amount);
        if (LastAction is { } turn)
            LastAction = turn with { Result = new Forecast(battle, [.. turn.Result.Events, entry]) };
        else battle.OpeningEvents = [.. battle.OpeningEvents, entry];
        _encounters[^1] = _encounters[^1] with { Returned = battle.Prayer == Prayer.Return, FinalPrayer = entry };
    }

    private bool ReturnOnDefeat(Battle battle)
    {
        var start = _entrance;
        _entrance = null;
        if (start == null || battle.Won) return false;
        if (start.Map is { } map) Atlas!.UndoDeparture(map);
        Hero.RestoreLife(start.Life);
        Turns = start.Turns;
        Kills = start.Kills;
        Contract = start.Contract;
        LastRewards = start.Rewards;
        Returns++;
        FinalPrayer(battle, 0);
        Battle = null;
        return true;
    }

    private void FinishPrayer(Battle battle)
    {
        if (battle is { Won: true, Prayer: Prayer.Respite, DrankLastFlask: true } && Hero.Flasks < Character.MaxFlasks)
        {
            Hero.Flasks++;
            FinalPrayer(battle, 1);
        }
        if (battle.PrayerTriggered) PrayersTriggered++;
    }
}
