namespace BossOfTheDungeons.Domain.Watch;

public sealed record WatchScore(int Floors, int Seals, int Ticks, int Points, int Damage);

// Only the highest damage per player counts toward the community objective.
// The ranking tracks points independently. The clock comes from the game, never the PC.
public sealed class DailyWatch
{
    public const int Limit = 512;
    public const int Target = Dungeon.BossInterval;
    public const int BossLife = 24;
    public DateOnly Day { get; }
    public int Seed { get; }
    public CharacterClassEnum HeroClass { get; }
    public ImmutableArray<Route> Order { get; }

    public DailyWatch(DateOnly day)
    {
        Day = day;
        var random = new RunRandom(day.DayNumber).For(StreamId.Watch);
        Seed = random.Next(int.MaxValue);
        HeroClass = (CharacterClassEnum)(day.DayNumber % Enum.GetValues<CharacterClassEnum>().Length);
        Route[] routes = [Route.Shelter, Route.Treasury, Route.Altar];
        random.Shuffle(routes);
        Order = [.. routes, Route.Boss];
    }

    public bool Matches(Campaign run) =>
        run.Seed == Seed && run.Hero.Class == HeroClass && run.Rules == default &&
        !run.History.Any(action => action is Decision.Cache or Decision.Bargain or Decision.Testimony or Decision.Enter { Route: Route.Secret });

    // Both clients bind a new or restored attempt before showing the camp.
    // A regular campaign with the same seed remains free to visit the well.
    public void Bind(Campaign run)
    {
        if (!Matches(run)) throw new InvalidDataException("Поход не относится к этому Дозору.");
        run.BindWatch();
    }

    public static bool Finished(Campaign run) =>
        run.State == CampaignState.Fallen || run.Cleared >= Target || run.History.Count >= Limit;

    public WatchScore? Evaluate(Guid attempt, IReadOnlyList<Decision> decisions, CancellationToken token = default)
    {
        if (attempt == Guid.Empty || decisions.Count is 0 or > Limit) return null;
        var run = Campaign.Start("Дозор", HeroClass, Seed, default, attempt);
        Bind(run);
        foreach (var decision in decisions)
        {
            token.ThrowIfCancellationRequested();
            if (decision is null || Finished(run) || !run.Play(decision)) return null;
        }
        return Finished(run) ? Score(run) : null;
    }

    public WatchScore Score(Campaign run)
    {
        if (!Matches(run) || run.Cleared > Target)
            throw new ArgumentException("Поход не относится к этому Дозору.", nameof(run));
        int seals = run.History.OfType<Decision.Enter>().Take(Math.Min(run.Cleared, Target - 1))
            .Where((entry, i) => entry.Route == Order[i]).Count();
        int tempo = run.Cleared == 0 ? 0 : Math.Max(0, 999 - run.ElapsedTicks);
        int points = 10_000 * run.Cleared + 1_000 * seals + tempo;
        return new(run.Cleared, seals, run.ElapsedTicks, points, run.Cleared + seals);
    }
}
