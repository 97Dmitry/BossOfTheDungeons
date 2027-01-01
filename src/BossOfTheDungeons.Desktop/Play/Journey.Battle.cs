using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Campaigns;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey : IBattleInput
{
    private ActionKind _mode = ActionKind.Attack;
    private (Screen Screen, int Selected) _beforeLog;

    public int Target { get; private set; }
    public BattleOrders? Orders { get; private set; }
    public Combat? Combat => Orders?.Combat;
    public Command? Action => (Choices[Selected].Order as Decision.Act)?.Command;
    public Forecast? Preview => Choices[Selected].Forecast;
    public bool HasLog => Practice != null ? Screen is Screen.Battle or Screen.PracticeResult :
        Run is { Encounters.Count: > 0 } &&
        (Screen is Screen.Battle or Screen.Defeat or Screen.Victory or Screen.Crowned or Screen.Completed ||
            Screen == Screen.Loot && Run.History[^1] is Decision.Act or Decision.Encounter or Decision.Extract);
    public PlayedTurn? LastTurn => Practice != null ? Practice.LastAction :
        HasLog || Screen == Screen.Log ? Run?.LastAction : null;

    private void BattleMenu(int selected = 0)
    {
        Orders = Practice is { } trial
            ? BattleOrders.For(trial.Hero, trial.Battle, trial.Seed, Target, _mode)
            : BattleOrders.For(Run!.Hero, Run.Battle!, Run.Seed, Target, _mode);
        Target = Orders.Target;
        var room = Orders.Battle.Room;
        Show(Screen.Battle, Practice == null ? room.Location : EncounterName(room), Orders.Choices, selected);
    }

    public void Aim(int enemyIndex)
    {
        if (Exiting || Screen != Screen.Battle || Target == enemyIndex) return;
        var battle = Orders!.Battle;
        if (battle.Provoker != null || (uint)enemyIndex >= battle.Enemies.Count || !battle.Enemies[enemyIndex].Alive) return;
        Target = enemyIndex;
        if (_mode == ActionKind.Interrupt && !battle.CanInterrupt(Target)) _mode = ActionKind.Attack;
        BattleMenu(Selected);
    }

    public void Interrupt()
    {
        if (Screen == Screen.Battle && Orders!.Battle.CanInterrupt(Target)) Toggle(ActionKind.Interrupt);
    }

    public void Empower()
    {
        if (Screen == Screen.Battle && Orders!.Battle.CanEmpower(Orders.Hero)) Toggle(ActionKind.Empower);
    }

    private void Toggle(ActionKind kind)
    {
        if (Exiting) return;
        _mode = _mode == kind ? ActionKind.Attack : kind;
        BattleMenu(Selected <= Orders!.Hero.Skills.Count ? Selected : 0);
    }

    public void Log()
    {
        if (Exiting) return;
        if (Screen == Screen.Log)
        {
            CloseLog();
            return;
        }
        if (!HasLog) return;
        _beforeLog = (Screen, Selected);
        if (Practice != null)
        {
            PracticeLog(Practice);
            return;
        }
        var review = new BattleReview(Run!, Run!.Encounters[^1]);
        Show(Screen.Log, "Журнал боя", ReviewRows(review));
    }

    private void CloseLog()
    {
        if (_beforeLog.Screen == Screen.Battle) BattleMenu(_beforeLog.Selected);
        else if (Practice != null) PracticeResult(Practice);
        else
        {
            Resume(_beforeLog.Screen == Screen.Loot);
            Select(_beforeLog.Selected);
        }
    }
}
