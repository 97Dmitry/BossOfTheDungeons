namespace BossOfTheDungeons.Domain.Battles;

public sealed class BattlePractice
{
    private readonly List<PlayedTurn> _turns = [];
    private Campaign _run;

    public BattleReview Review { get; }
    public int Start { get; }
    public Character Hero => _run.Hero;
    public int Seed => _run.Seed;
    public IReadOnlyList<PlayedTurn> Turns { get; }
    public int Count => _turns.Count;
    public PlayedTurn? LastAction => Count == 0 ? null : _turns[^1];
    public bool Finished => _run.Battle == null;
    public bool Returned => _run.LastReturned;

    // At victory the campaign already applied the rewards. Compare the two
    // encounters at the last blow, before any healing or level-up.
    public Battle Battle => _run.Battle ?? LastAction!.Result.Next;

    internal BattlePractice(BattleReview review, int position)
    {
        Review = review;
        Start = position;
        Turns = _turns.AsReadOnly();
        _run = review.ResumeAt(position);
    }

    public bool Play(Command command)
    {
        if (Finished || !_run.Play(new Decision.Act(command))) return false;
        _turns.Add(_run.LastAction!);
        return true;
    }

    public void Retry()
    {
        _run = Review.ResumeAt(Start);
        _turns.Clear();
    }

    public bool Undo()
    {
        if (Count == 0) return false;
        // Recreate the campaign too. Restoring just the board would keep
        // the loot, prayer or Atlas transition from a discarded last blow.
        var copy = Review.ResumeAt(Start);
        for (int i = 0; i < Count - 1; i++)
            if (!copy.Play(new Decision.Act(_turns[i].Command)))
                throw new InvalidOperationException("Не удалось повторить пробный ход.");
        _run = copy;
        _turns.RemoveAt(Count - 1);
        return true;
    }
}
