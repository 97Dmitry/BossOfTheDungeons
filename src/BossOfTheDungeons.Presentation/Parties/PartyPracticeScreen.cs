using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Rooms;
using BossOfTheDungeons.Presentation.Parties.Board;

namespace BossOfTheDungeons.Presentation.Parties;

internal static class PartyPracticeScreen
{
    public static void Open(PartyPracticePoint point, bool continueBattle, Menu menu)
    {
        var local = new LocalPartyPractice(point, continueBattle, new PartyBoard());
        var practice = local.Practice;
        int first = local.SuggestedIndex(continueBattle ? null : point.Suggested);
        int selected = first;
        string? warning = null;
        while (!menu.Exiting)
        {
            var view = local.View;
            var run = practice.Run;
            var page = practice.Finished ? Result(practice) : Field(view, run, warning);
            var answer = menu.Select(() => page, selected);
            selected = answer.Index;
            if (selected < 0) return;
            warning = null;
            var key = answer.Key;
            if (practice.Finished && key == Key.Pick)
                key = selected switch { 1 => Key.T, 2 => Key.U, _ => Key.Back };
            switch (key)
            {
                case Key.Back:
                    return;
                case Key.T:
                    local.Retry();
                    selected = first;
                    break;
                case Key.U:
                    var order = run.Pending?.Decision ?? new PartyReviewCursor(run).OrderAt(run.History.Count - 1);
                    if (local.Undo()) selected = local.SuggestedIndex(order);
                    break;
                case Key.C:
                    menu.Show("Сравнение с записью", Comparison(practice), "К пробе");
                    break;
                case Key.E:
                    PartyReview.Inspect(menu, PartyBattleView.Build(run.Battle ?? run.LastBattle!, view.Seat));
                    break;
                case Key.F when selected < view.Choices.Length:
                    var preview = local.Send(view.Choices[selected].Id, preview: true);
                    if (preview.Preview is { } lines)
                    {
                        var details = new Panel();
                        details.Title(view.Choices[selected].Label);
                        foreach (var line in lines) details.Add(line);
                        menu.Show("Прогноз", details, "К пробе");
                    }
                    else warning = preview.Message;
                    break;
                case Key.Pick when selected < view.Choices.Length:
                    var proposal = run.Pending;
                    var reply = local.Send(view.Choices[selected].Id);
                    if (!reply.Accepted)
                    {
                        warning = reply.Message;
                        break;
                    }
                    // Everyone shares one screen. Keep the next player's perspective
                    // while showing the last action, including a partner's reply.
                    var next = local.View;
                    menu.Ending = BattleReel.Room(view with { Seat = next.Seat }, next);
                    selected = proposal != null && next.Revision == view.Revision && practice.Run.Pending == null
                        ? local.SuggestedIndex(proposal.Decision) : 0;
                    break;
            }
        }
    }

    private static Page Field(RoomView view, PartyCampaign run, string? warning)
    {
        var page = PartyTerminal.PageFor(view, warning, null);
        var player = Labels.PartyHero(view.Seat, run.Heroes[view.Seat]);
        var header = new Panel();
        if (run.Pending is { } proposal)
        {
            header.Add($"Ответ · {player}", Tone.Gold);
            if (proposal.Decision is PartyDecision.Brace pair)
                header.Add($"Предлагает · {Labels.PartyHero(pair.Seat, run.Heroes[pair.Seat])}", Tone.Teal);
            else header.Add($"Подтвердили · {proposal.Confirmed.Length}/{proposal.Required.Length}", Tone.Teal);
            var terms = PartyCampView.Summary(run, view.Seat, proposal.Decision, null);
            page = page with { Details = _ => terms };
        }
        else
        {
            var battle = view.Battle!;
            var hero = battle.Heroes[view.Seat];
            header.Add($"Ход · {player} · Жизнь {hero.Life}/{hero.MaxLife} · Барьер {hero.Barrier} · Мана {hero.Mana}", Tone.Teal,
                $"Ход · Герой {view.Seat + 1}  Ж {hero.Life}/{hero.MaxLife} Б {hero.Barrier} М {hero.Mana}");
            if (battle.Events.FirstOrDefault(e => e.Kind == EventKind.Revived) is { } raised)
                header.Add($"Искра жизни · Герой {raised.Seat + 1} · +{raised.Amount} Ж", Tone.Green);
            else if (BattleNotes.Party(battle) is { } note) header.Add(note);
        }
        bool preview = run.Pending == null && view.Choices.Length > 0;
        bool undo = run.Pending != null || view.Revision > 0;
        List<Key> shortcuts = [Key.E, Key.C, Key.T];
        if (preview) shortcuts.Add(Key.F);
        if (undo) shortcuts.Add(Key.U);
        return page with
        {
            Title = "Проба хода · Отряд · Без сохранения",
            CompactTitle = "Проба хода · Отряд",
            Header = header,
            Tag = "БЕЗ СОХРАНЕНИЯ",
            Shortcuts = shortcuts,
            Footer = (preview ? "F прогноз " : "") + "E поле C итог " + (undo ? "U отмена " : "") + "T Esc",
            Draw = layout =>
            {
                PartyScene.Draw(layout, view.Battle!, view.Seat);
                if (layout.Wide)
                    layout.Controls = "↑↓ Enter  " + (preview ? "F прогноз  " : "") + "E поле  C сравнить  " +
                        (undo ? "U отмена  " : "") + "T заново  [ ]  Esc";
            }
        };
    }

    private static Page Result(PartyPractice practice)
    {
        var panel = Comparison(practice);
        return new("Итог пробы · Отряд",
            [new("К записи"), new("Начать заново"), new("Отменить действие")], _ => panel)
        {
            Tag = "БЕЗ СОХРАНЕНИЯ",
            Shortcuts = [Key.E, Key.U, Key.T],
            Footer = "E поле  T заново  U отмена  [ ]  Esc"
        };
    }

    private static Panel Comparison(PartyPractice practice)
    {
        var panel = new Panel();
        foreach (var line in practice.Comparison()) panel.Add(line);
        panel.Hint("Поход и запись остались прежними.");
        return panel;
    }
}
