using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Domain.Battles;
using static BossOfTheDungeons.Desktop.Play.BattleOrders;

namespace BossOfTheDungeons.Desktop.Play;

// The recording and the SQLite review list turns in opposite orders.
// The position counts committed actions, including a free drink.
internal sealed record PracticePoint(BattleReview Review, int Position, Command? Suggested = null);

internal sealed partial class Journey
{
    private sealed record Attempt(BattlePractice Trial, Sheet Source, Command? Suggested);
    private Attempt? _attempt;

    public BattlePractice? Practice => _attempt?.Trial;
    public bool CanPractice => _readOnly && !Exiting && Screen == Screen.Review &&
        (Current.PartyPoint != null || Current.Practice is { } point && point.Review.CanPractice(point.Position));
    public bool CanContinueBattle => CanPractice && (Current.PartyPoint?.CanContinue == true ||
        Current.Practice is { Suggested: not null } point && point.Position + 1 == point.Review.Turns.Count &&
        point.Review.CanPractice(point.Position + 1));

    public void StartPractice(bool continueBattle = false)
    {
        if (continueBattle ? !CanContinueBattle : !CanPractice) return;
        if (Current.PartyPoint is { } party)
        {
            StartPartyPractice(party, continueBattle);
            return;
        }
        var point = Current.Practice!;
        int position = continueBattle ? point.Position + 1 : point.Position;
        if (point.Review.Practice(position) is not { } trial) return;
        _attempt = new(trial, new(Screen, Title, Choices, Selected), continueBattle ? null : point.Suggested);
        PracticeMenu(_attempt.Suggested);
    }

    private void PracticeMenu(Command? suggested)
    {
        Target = suggested?.Target ?? 0;
        _mode = suggested is { Kind: ActionKind.Interrupt or ActionKind.Empower } attack
            ? attack.Kind : ActionKind.Attack;
        BattleMenu();
        if (suggested == null) return;
        for (int i = 0; i < Choices.Count; i++)
            if (Orders!.Action(i) == suggested) { Select(i); return; }
    }

    private void PlayPracticeTurn(Command command)
    {
        var trial = Practice!;
        if (!trial.Play(command)) return;
        _mode = ActionKind.Attack;
        if (trial.Finished) PracticeResult(trial);
        else BattleMenu(command.TargetsEnemy() ? Selected : 0);
    }

    public void RetryPractice()
    {
        if (PartyPractice != null)
        {
            RetryPartyPractice();
            return;
        }
        if (_attempt == null || Screen is not (Screen.Battle or Screen.PracticeResult)) return;
        _attempt.Trial.Retry();
        PracticeMenu(_attempt.Suggested);
    }

    public void UndoPractice()
    {
        if (PartyPractice != null)
        {
            UndoPartyPractice();
            return;
        }
        if (Practice is not { LastAction: { } last } trial || Screen is not (Screen.Battle or Screen.PracticeResult)) return;
        if (trial.Undo()) PracticeMenu(last.Command);
    }

    private void LeavePractice()
    {
        var page = _attempt!.Source;
        _attempt = null;
        _mode = ActionKind.Attack;
        Target = 0;
        Show(page.Screen, page.Title, page.Rows, page.Selected);
    }

    private void PracticeResult(BattlePractice trial)
    {
        string title = trial.Returned ? "Молитва о возврате" : trial.Battle.Won ? "Победа" : "Герой пал";
        Show(Screen.PracticeResult, title, [new("К разбору", PracticeText.Difference(trial))]);
    }

    private void PracticeLog(BattlePractice trial)
    {
        var actions = trial.Turns.Select((turn, i) =>
        {
            string target = turn.Command.TargetsEnemy() ? $" → {turn.Before.Enemies[turn.Command.Target].Name}" : "";
            string detail = $"Действие №{trial.Start + i + 1} · {Changes(turn.Before, turn.Result.Next)}." +
                CombatCue.Summary(turn.Result.Events, turn.Before.Enemies) + RecordedHealth(turn.Result.Next);
            return new Choice(Name(turn.Command) + target, detail,
                Replay: turn, ReplayHero: trial.Hero);
        });
        Show(Screen.Log, "Журнал пробы", trial.Count > 0 ? [.. actions.Reverse()] :
            [new("Начало пробы", $"Пока ни одного действия.{RecordedHealth(trial.Battle)}")]);
    }
}
