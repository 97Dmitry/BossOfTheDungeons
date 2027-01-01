namespace BossOfTheDungeons.Application.Rooms;

public sealed class LocalPartyPractice
{
    private readonly PracticeBoard _board;
    private readonly Guid _id = Guid.NewGuid();
    private int _generation = 1;
    private long _sequence;
    private RoomView? _view;

    public LocalPartyPractice(PartyPracticePoint point, bool continueBattle, IPartyBoard board) =>
        _board = new(point.Start(continueBattle), board);

    public PartyPractice Practice => _board.Practice;
    public RoomView View => _view ??= Current();

    private RoomView Current()
    {
        var run = Practice.Run;
        int seat = run.Pending?.Waiting.First() ?? run.Battle?.ActiveSeat ?? run.Leader;
        return new(_id, _generation, Practice.Count, ++_sequence, seat,
            _board.Lines(seat), [.. _board.Choices(seat).Select(c => new MenuChoice(c.Id, c.Label))],
            Battle: _board.Battle(_ => true), FinalBattle: _board.FinalBattle(_ => true), IsPractice: true);
    }

    public int SuggestedIndex(PartyDecision? order)
    {
        if (order == null || Practice.Run.Pending != null) return 0;
        var choices = _board.Choices(View.Seat);
        for (int i = 0; i < choices.Count; i++)
            if (choices[i].Decision == order) return i;
        return 0;
    }

    public Reply Send(string action, bool preview = false)
    {
        if (preview)
            return _board.Preview(View.Seat, action) is { } lines
                ? new(true, "Прогноз", View, Preview: lines) : new(false, "У этого действия нет прогноза.", View);
        if (!_board.Play(View.Seat, action)) return new(false, "Сейчас это действие недоступно.", View);
        _view = null;
        return new(true, "Принято.", View);
    }

    public bool Undo()
    {
        if (!Practice.Undo()) return false;
        _generation++;
        _view = null;
        return true;
    }

    public void Retry()
    {
        Practice.Retry();
        _generation++;
        _view = null;
    }
}
