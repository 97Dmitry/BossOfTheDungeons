namespace BossOfTheDungeons.Domain.Campaigns;

// Only accepted turns are observed. A return discards the whole encounter,
// including events seen before the first player action.
internal sealed class RunDiscoveries
{
    private readonly HashSet<EnemyKind> _encountered = [];
    private readonly HashSet<EventKind> _witnessed = [];
    private readonly HashSet<UniqueId> _collected = [];
    private readonly HashSet<EventKind> _pending = [];

    public IReadOnlySet<EnemyKind> Encountered { get; }
    public IReadOnlySet<EventKind> Witnessed { get; }
    public IReadOnlySet<UniqueId> Collected { get; }

    public RunDiscoveries()
    {
        Encountered = new ReadOnlySet<EnemyKind>(_encountered);
        Witnessed = new ReadOnlySet<EventKind>(_witnessed);
        Collected = new ReadOnlySet<UniqueId>(_collected);
    }

    public void Observe(Dungeon room, IEnumerable<BattleEvent> events, Prayer prayer, bool over, bool won)
    {
        if (prayer == Prayer.Return)
        {
            foreach (var entry in events) _pending.Add(entry.Kind);
            if (!over) return;
            if (won) _witnessed.UnionWith(_pending);
            _pending.Clear();
            if (!won) return;
        }
        else foreach (var entry in events) _witnessed.Add(entry.Kind);
        foreach (var enemy in room.Enemies) _encountered.Add(enemy.Kind);
    }

    public void Collect(Rewards rewards)
    {
        foreach (var item in rewards.Drops)
            if (item.Unique != UniqueId.None) _collected.Add(item.Unique);
    }
}

public sealed partial class Campaign
{
    private int _finishedTicks;
    private readonly RunDiscoveries _discoveries = new();
    public IReadOnlySet<EnemyKind> Encountered => _discoveries.Encountered;
    public IReadOnlySet<EventKind> Witnessed => _discoveries.Witnessed;
    public IReadOnlySet<UniqueId> Collected => _discoveries.Collected;
    public int ElapsedTicks => _finishedTicks + (Battle?.Round ?? 0);

    private void Observe(Decision decision)
    {
        if (decision is Decision.Extract) _discoveries.Collect(Atlas!.LastReturn!.Cargo);
        if (decision is not (Decision.Encounter or Decision.Act)) return;
        var battle = Battle ?? OpeningDefeat ?? LastTurn!.Next;
        var events = decision is Decision.Act ? LastTurn!.Events : battle.OpeningEvents;
        _discoveries.Observe(battle.Room, events, battle.Prayer, battle.Over, battle.Won);
        if (!battle.Over || LastReturned) return;
        _finishedTicks += battle.Round;
        if (!battle.Won) return;
        if (Atlas == null) _discoveries.Collect(LastRewards!);
        else if (Atlas.LastReturn is { } trip) _discoveries.Collect(trip.Cargo);
    }
}
