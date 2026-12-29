namespace BossOfTheDungeons.Dungeons;

public sealed partial class Campaign
{
    private readonly HashSet<EnemyKind> _encountered = [];
    private readonly HashSet<EventKind> _witnessed = [];
    private readonly HashSet<UniqueId> _collected = [];
    private int _finishedTicks;

    public IReadOnlySet<EnemyKind> Encountered { get; }
    public IReadOnlySet<EventKind> Witnessed { get; }
    public IReadOnlySet<UniqueId> Collected { get; }
    public int ElapsedTicks => _finishedTicks + (Battle?.Round ?? 0);

    // Recomputed from accepted decisions only. A preview or a lost stake is never a discovery.
    private void Observe(Decision decision)
    {
        Battle? finished = null;
        switch (decision)
        {
            case Decision.Enter or Decision.Venture or Decision.Trial:
                var opening = Battle ?? OpeningDefeat!;
                foreach (var enemy in opening.Enemies) _encountered.Add(enemy.Kind);
                foreach (var entry in opening.OpeningEvents) _witnessed.Add(entry.Kind);
                finished = OpeningDefeat;
                break;
            case Decision.Act:
                foreach (var entry in LastTurn!.Events) _witnessed.Add(entry.Kind);
                if (LastTurn.Next.Over) finished = LastTurn.Next;
                break;
            case Decision.Extract:
                Collect(Atlas!.LastReturn!.Cargo);
                break;
        }
        if (finished == null) return;
        _finishedTicks += finished.Round;
        if (!finished.Won) return;
        if (Atlas == null) Collect(LastRewards!);
        else if (Atlas.LastReturn is { } trip) Collect(trip.Cargo);
    }

    private void Collect(Rewards rewards)
    {
        foreach (var item in rewards.Drops)
            if (item.Unique != UniqueId.None) _collected.Add(item.Unique);
    }
}
