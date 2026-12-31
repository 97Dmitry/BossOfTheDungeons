using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Domain.Battles;

namespace BossOfTheDungeons.Desktop.Play;

// Browsing never moves the hero. A test always starts at the declared entrance
// and keeps its pack until the player returns to the graph.
internal sealed class HallBrowser(WorkshopSession session, bool recording = false) : IBattleInput
{
    private Hall _preview = session.Pack.Start;
    private ActionKind _mode;
    public HallPack Pack => session.Pack;
    public bool Exporting => recording;
    public WorkshopJournal? Recording => session.Recording;
    public int Seed => session.Seed;
    public WorkshopRun? Run => session.Run;
    public Hall Current => Run?.Current ?? _preview;
    public BattleOrders? Orders { get; private set; }
    public int Selected { get; private set; }
    public bool Exiting { get; private set; }
    public string? Message { get; private set; }
    public bool LoadFailed { get; private set; }

    public void Reload()
    {
        if (Run != null) return;
        var error = session.Reload();
        LoadFailed = error != null;
        Message = error == null ? "Набор обновлён." : $"Осталась предыдущая версия. {error}";
        if (LoadFailed) return;
        _preview = Pack.Start;
        Selected = 0;
    }

    public void Back()
    {
        if (Run == null) { Exiting = true; return; }
        session.Reset();
        _preview = Pack.Start;
        Orders = null;
        Selected = 0;
        Message = null;
    }

    private int Count => Orders?.Choices.Count ?? Current.Exits.Length;

    public void Select(int index)
    {
        if ((uint)index < Count && Run?.Finished != true) Selected = index;
    }

    public void Move(int delta) => Select((Selected + delta % Count + Count) % Count);

    public void Adjust(int delta)
    {
        if (Orders != null) Aim(Orders.Shift(delta));
        else if (Run == null)
        {
            var halls = Pack.Halls;
            _preview = halls[(halls.IndexOf(_preview) + delta % halls.Length + halls.Length) % halls.Length];
            Selected = 0;
        }
    }

    public void Aim(int index)
    {
        if (Orders is not { Battle: var battle } board || board.Target == index || battle.Provoker != null ||
            (uint)index >= battle.Enemies.Count || !battle.Enemies[index].Alive) return;
        if (_mode == ActionKind.Interrupt && !battle.CanInterrupt(index)) _mode = ActionKind.Attack;
        Orders = BattleOrders.For(board.Hero, battle, Seed, index, _mode);
    }

    public void Interrupt()
    {
        if (Orders is { } board && board.Battle.CanInterrupt(board.Target)) Toggle(ActionKind.Interrupt);
    }

    public void Empower()
    {
        if (Orders is { } board && board.Battle.CanEmpower(board.Hero)) Toggle(ActionKind.Empower);
    }

    private void Toggle(ActionKind mode)
    {
        var board = Orders!;
        _mode = _mode == mode ? ActionKind.Attack : mode;
        if (Selected > board.Hero.Skills.Count) Selected = 0;
        Orders = BattleOrders.For(board.Hero, board.Battle, Seed, board.Target, _mode);
    }

    public void Confirm()
    {
        int target = 0, selected = 0;
        if (Run == null)
        {
            Message = null;
            session.Start();
        }
        else if (Run.Finished) { Back(); return; }
        else if (Orders is { } board)
        {
            var command = board.Action(Selected);
            if (board.Choices[Selected].Blocked != null || !Run.Play(command)) return;
            target = board.Target;
            if (command.TargetsEnemy()) selected = Selected;
        }
        else if (!Run.Take(Current.Exits[Selected].Id)) return;

        _mode = ActionKind.Attack;
        var run = Run!;
        Orders = run.Battle.Over ? null : BattleOrders.For(run.Hero, run.Battle, Seed, target, _mode);
        Selected = Orders == null ? 0 : selected;
    }
}
