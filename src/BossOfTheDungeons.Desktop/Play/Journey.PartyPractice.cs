using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Rooms;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Parties;
using BossOfTheDungeons.Presentation.Parties.Board;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class Journey
{
    private PartyDecision? _firstOrder;
    public LocalPartyPractice? PartyPractice { get; private set; }
    public bool ReadingPartyNotes => Screen is Screen.PartyNotes or Screen.PartyComparison;
    public bool CanUndoParty => PartyPractice is { } local &&
        (local.Practice.Count > 0 || local.Practice.Run.Pending != null);
    public bool CanForecastParty => Screen == Screen.PartyPractice && PartyPractice!.Practice.Run.Pending == null;

    private void StartPartyPractice(PartyPracticePoint point, bool continueBattle)
    {
        PartyPractice = new LocalPartyPractice(point, continueBattle, new PartyBoard());
        _firstOrder = continueBattle ? null : point.Suggested;
        _parents.Push(new(Screen, Title, Choices, Selected));
        PartyMenu(_firstOrder);
    }

    private void PartyMenu(PartyDecision? suggested = null)
    {
        var local = PartyPractice!;
        var practice = local.Practice;
        var run = practice.Run;
        if (practice.Finished)
        {
            string outcome = run.LastReturned ? "Молитва о возврате" :
                run.LastBattle!.Won ? "Победа отряда" : "Поражение отряда";
            Show(Screen.PartyResult, outcome, ReportRows(practice.Comparison()));
            return;
        }

        var view = local.View;
        string hero = RecordedHeroLabel(view.Seat, run.Heroes[view.Seat]);
        string title = run.Pending == null ? $"Ход · {hero}" : $"Ответ · {hero}";
        string? terms = run.Pending?.Decision switch
        {
            PartyDecision.Brace pair when run.Preview(pair) is { } plan =>
                $"Щит к щиту · {run.Heroes[plan.Seat].Name} +{plan.ActorBarrier} Б, " +
                $"{run.Heroes[plan.Partner].Name} +{plan.PartnerBarrier} Б. По {plan.Cost} маны с каждого. " +
                $"Ход потратит только {run.Heroes[plan.Seat].Name}. При отказе мана и ход сохранятся.",
            PartyDecision.Revive request when run.Preview(request) is { } raised =>
                $"{run.Heroes[request.Seat].Name} потратит ход и Искру жизни. " +
                $"{run.Heroes[request.To].Name} вернётся в бой с {raised.Life} ед. здоровья. " +
                "Нужно согласие обоих героев. При отказе Искра и ход сохранятся.",
            _ => null
        };
        string? receipt = PartyBoard.CoordinationNotice(view.Battle);
        if (view.Battle!.Events.FirstOrDefault(e => e.Kind == EventKind.Revived) is { } revival)
        {
            var member = view.Battle.Heroes[revival.Seat];
            receipt = $"{member.Name} · после воскрешения {revival.Amount} здоровья, после ответов врагов осталось {member.Life}.";
        }
        var rows = view.Choices.Select(item =>
            new Choice(item.Label, terms ?? (receipt == null ? item.Label : $"{item.Label}. {receipt}")));
        Show(Screen.PartyPractice, title, [.. rows], local.SuggestedIndex(suggested));
    }

    private void SubmitPartyAction()
    {
        var local = PartyPractice!;
        var action = local.View.Choices[Selected].Id;
        var declined = action == "no" ? local.Practice.Run.Pending?.Decision : null;
        var reply = local.Send(action);
        if (!reply.Accepted) _message = reply.Message;
        else PartyMenu(declined);
    }

    private void RetryPartyPractice()
    {
        if (ReadingPartyNotes) return;
        PartyPractice!.Retry();
        PartyMenu(_firstOrder);
    }

    private void UndoPartyPractice()
    {
        if (ReadingPartyNotes || !CanUndoParty) return;
        var run = PartyPractice!.Practice.Run;
        // A final confirmation belongs to the proposal, even when the last
        // voter was the fallen hero. Highlight the original joint action.
        var order = run.Pending?.Decision ?? new PartyReviewCursor(run).OrderAt(run.History.Count - 1);
        if (PartyPractice.Undo()) PartyMenu(order);
    }

    public void ForecastPartyAction()
    {
        if (!CanForecastParty) return;
        var local = PartyPractice!;
        var reply = local.Send(local.View.Choices[Selected].Id, preview: true);
        if (reply.Preview is { Length: > 0 } lines)
            Navigate(new(Screen.PartyNotes, Current.Name, ReportRows(lines)));
        else _message = reply.Message;
    }

    public void InspectParty(bool compare)
    {
        if (Screen != Screen.PartyPractice) return;
        var local = PartyPractice!;
        Navigate(compare
            ? new(Screen.PartyComparison, "Сравнение с записью", ReportRows(local.Practice.Comparison()))
            : new(Screen.PartyNotes, "Сведения об отряде", ReportRows(local.View.Lines)));
    }

    private static Choice[] ReportRows(string[] lines) =>
        [.. lines.Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => new Choice(line, line))];
}
