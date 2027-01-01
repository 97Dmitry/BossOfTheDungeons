namespace BossOfTheDungeons.Domain.Battles;

public sealed record PlayedTurn(Battle Before, Command Command, Forecast Result);

// Build one encounter on demand. The copy stops at the entrance so later rewards,
// level-ups and equipment changes cannot influence a historical preview.
public sealed class BattleReview
{
    private readonly Campaign _entrance;
    public Character Hero => _entrance.Hero;
    public Battle Opening { get; }
    public Battle Final => Turns.Count == 0 ? Opening : Turns[^1].Result.Next;
    public IReadOnlyList<PlayedTurn> Turns { get; }
    public DefeatAnalysis? Defeat { get; }
    public int Seed => _entrance.Seed;

    public bool Returned { get; }

    public BattleReview(Campaign source, int depth) : this(source,
        source.Encounters.LastOrDefault(e => e.Room.Depth == depth) ??
        throw new ArgumentOutOfRangeException(nameof(depth)))
    { }

    public BattleReview(Campaign source, EncounterLog entry)
    {
        if (!source.Encounters.Contains(entry)) throw new ArgumentException("Нет такой встречи.", nameof(entry));
        Returned = entry.Returned;
        int next = entry.Position + 1;
        _entrance = Replay(source, next);
        Opening = _entrance.Battle ?? _entrance.OpeningDefeat!;
        var turns = new List<PlayedTurn>();
        var before = Opening;
        while (next < source.History.Count && source.History[next++] is Decision.Act action)
        {
            var result = new Combat(Hero, before, Seed).Commit(action.Command)
                ?? throw new InvalidOperationException("Не удалось восстановить ход.");
            if (result.Next.Over && entry.FinalPrayer is { } prayer)
            {
                result.Next.PrayerTriggered = true;
                result = result with { Events = [.. result.Events, prayer] };
            }
            turns.Add(new PlayedTurn(before, action.Command, result));
            before = result.Next;
            if (before.Over) break;
        }
        Turns = turns.AsReadOnly();
        if (before.Life == 0 && turns.Count > 0) Defeat = DefeatAnalysis.Analyze(turns[^1]);
    }

    // Positions count accepted commands, including free actions such as a flask.
    public bool CanPractice(int position) => position >= 0 &&
        (position < Turns.Count || position == Turns.Count && !Final.Over);

    public BattlePractice? Practice(int position) =>
        CanPractice(position) ? new BattlePractice(this, position) : null;

    internal Campaign ResumeAt(int position)
    {
        var copy = Replay(_entrance, _entrance.History.Count);
        for (int i = 0; i < position; i++)
            if (!copy.Play(new Decision.Act(Turns[i].Command)))
                throw new InvalidOperationException("Не удалось восстановить ход.");
        return copy;
    }

    private static Campaign Replay(Campaign source, int count)
    {
        var copy = source.Restart();
        for (int i = 0; i < count; i++)
            if (!copy.Play(source.History[i]))
                throw new InvalidOperationException("Не удалось восстановить историю похода.");
        return copy;
    }
}
