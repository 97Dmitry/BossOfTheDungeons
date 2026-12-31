namespace BossOfTheDungeons.Application.Rooms;

public sealed partial class PartyRoom
{
    // One public mark per seat, valid for this decision window only.
    // These hints never imply consent and don't belong to the replay.
    private int? _declinedBy;
    private IEnumerable<RoomSignal> Marks => _seats.Select(s => s.Signal).OfType<RoomSignal>();

    private void ClearSignals()
    {
        foreach (var member in _seats) member.Signal = null;
        _declinedBy = null;
    }

    private IEnumerable<SignalOption> SignalChoices(PartyCampaign run, int seat)
    {
        if (run.Battle is not { } battle || run.Pending != null || !run.Alive(seat)) yield break;
        var current = _seats[seat].Signal;
        for (int i = 0; i < battle.Enemies.Count; i++)
            if (battle.Enemies[i].Alive && current?.Enemy != i)
                yield return new($"signal:{i}", SignalKind.Target, i, battle.Enemies[i].Name);
        if (current?.Enemy != null) yield return new("signal:clear", SignalKind.Clear);
        yield return current?.Ready == true
            ? new("signal:wait", SignalKind.Wait)
            : new("signal:ready", SignalKind.Ready);
    }

    private bool Signal(PartyCampaign run, int seat, string key)
    {
        var option = SignalChoices(run, seat).FirstOrDefault(c => c.Key == key);
        if (option == null) return false;
        var member = _seats[seat];
        member.Signal = option.Kind switch
        {
            SignalKind.Target => new(seat, option.Enemy, false),
            SignalKind.Ready => new(seat, member.Signal?.Enemy, true),
            SignalKind.Wait when member.Signal?.Enemy is int enemy => new(seat, enemy, false),
            _ => null
        };
        _declinedBy = null;
        return true;
    }
}
