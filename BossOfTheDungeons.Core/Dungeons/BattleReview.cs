namespace BossOfTheDungeons.Dungeons;

public sealed record PlayedTurn(Battle Before, Command Command, Forecast Result);

// Build one encounter on demand. The copy stops at the entrance so later rewards,
// level-ups and equipment changes cannot influence a historical preview.
public sealed class BattleReview
{
    public Character Hero { get; }
    public Battle Opening { get; }
    public IReadOnlyList<PlayedTurn> Turns { get; }
    public DefeatAnalysis? Defeat { get; }
    public int Seed { get; }

    public BattleReview(Campaign source, int depth)
    {
        if (depth <= 0 || depth > source.Depth) throw new ArgumentOutOfRangeException(nameof(depth));
        var copy = source.Restart();
        int next = 0;
        while (copy.Depth != depth || copy.Battle == null && copy.OpeningDefeat == null)
        {
            if (next >= source.History.Count) throw new ArgumentOutOfRangeException(nameof(depth));
            if (!copy.Play(source.History[next++]))
                throw new InvalidOperationException("Не удалось восстановить историю похода.");
        }
        Hero = copy.Hero;
        Seed = source.Seed;
        Opening = copy.Battle ?? copy.OpeningDefeat!;
        var turns = new List<PlayedTurn>();
        var before = Opening;
        while (next < source.History.Count && source.History[next++] is Decision.Act action)
        {
            var result = new Combat(Hero, before, Seed).Commit(action.Command)
                ?? throw new InvalidOperationException("Не удалось восстановить ход.");
            turns.Add(new PlayedTurn(before, action.Command, result));
            before = result.Next;
            if (before.Over) break;
        }
        Turns = turns.AsReadOnly();
        if (before.Life == 0 && turns.Count > 0) Defeat = DefeatAnalysis.Analyze(Hero, Turns, Seed);
    }
}
