using BossOfTheDungeons.Application.Journals;

namespace BossOfTheDungeons.Presentation.Battles;

internal static class PracticeScreen
{
    public static void Open(BattlePractice attempt, Menu menu)
    {
        var review = attempt.Review;
        Command? recorded = attempt.Start < review.Turns.Count ? review.Turns[attempt.Start].Command : null;
        Command? suggested = recorded;
        int selected = 0, target = 0;
        bool fresh = attempt.Start == 0;
        while (!menu.Exiting)
        {
            var key = attempt.Finished ? Result(attempt, menu) : Choose();
            switch (key)
            {
                case Key.Back or Key.Quit:
                    return;
                case Key.T:
                    attempt.Retry();
                    suggested = recorded;
                    selected = 0;
                    target = 0;
                    fresh = attempt.Start == 0;
                    break;
                case Key.U:
                    if (attempt.LastAction is { } last && attempt.Undo())
                    {
                        suggested = last.Command;
                        fresh = false;
                    }
                    break;
            }
        }

        Key Choose()
        {
            var view = new BattleView(attempt.Hero, attempt.Battle, attempt.Seed, suggested?.Target ?? target,
                attempt.LastAction, interrupt: suggested?.Kind == ActionKind.Interrupt,
                empower: suggested?.Kind == ActionKind.Empower);
            if (suggested is { } command) selected = view.IndexOfAction(command);
            suggested = null;
            Key key;
            do
            {
                (selected, key) = view.Select(menu, selected, fresh, () => Controls(view.Build(), attempt.Count > 0));
                fresh = false;
                if (key == Key.C) menu.Show("Сравнение с записью", Comparison(attempt), "К пробе");
            } while (key == Key.C && !menu.Exiting);
            target = view.Target;
            if (key != Key.Pick) return key;
            var commands = view.Commands;
            if (selected >= commands.Length)
            {
                if (selected == commands.Length)
                {
                    view.Inspect(menu);
                    target = view.Target;
                }
                else BattleLog.Review(menu, review.Opening, attempt.Turns);
                selected = 0;
            }
            else if (attempt.Play(commands[selected]))
            {
                fresh = true;
                if (!commands[selected].TargetsEnemy()) selected = 0;
            }
            return Key.Pick;
        }
    }

    private static Page Controls(Page battle, bool canUndo) => battle with
    {
        Title = $"Проба хода · {battle.Title}",
        CompactTitle = $"Проба хода · {battle.CompactTitle}",
        Tag = "БЕЗ СОХРАНЕНИЯ",
        Shortcuts = canUndo ? [.. battle.Shortcuts, Key.T, Key.U, Key.C] : [.. battle.Shortcuts, Key.T, Key.C],
        Draw = layout =>
        {
            battle.Draw!(layout);
            string special = (battle.Shortcuts.Contains(Key.F) ? " F" : "") +
                (battle.Shortcuts.Contains(Key.X) ? " X" : "");
            string undo = canUndo ? " U отмена" : "";
            layout.Controls = layout.Wide
                ? $"↑↓ приём ←→ цель Enter{special}{undo}  T заново  C сравнить  [ ]  Esc"
                : $"↑↓←→ Enter{special}{undo} T заново C Esc";
        }
    };

    private static Key Result(BattlePractice attempt, Menu menu)
    {
        menu.Ending = BattleReel.Solo(attempt.Hero.Class, attempt.Battle, attempt.LastAction);
        var panel = Comparison(attempt);
        var page = new Page("Итог пробы", [new("К записи"), new("Начать заново"), new("Отменить действие")], _ => panel)
        {
            Tag = "БЕЗ СОХРАНЕНИЯ",
            Shortcuts = [Key.T, Key.U],
            Footer = "T заново  U отмена  [ ]  Esc к записи"
        };
        var (index, key) = menu.Select(() => page, 0);
        if (key != Key.Pick) return key;
        return index switch { 1 => Key.T, 2 => Key.U, _ => Key.Back };
    }

    private static Panel Comparison(BattlePractice attempt)
    {
        var panel = new Panel
        {
            { PracticeText.Original(attempt), Tone.Gold },
            { PracticeText.Attempt(attempt), Tone.Teal },
            PracticeText.Difference(attempt)
        };
        panel.Hint("Поход и запись остались прежними.");
        if (attempt.LastAction is { } last)
        {
            panel.Space();
            panel.Title($"Последнее действие · {Labels.ActionName(last.Command)}");
            BattleLog.Append(panel, last.Result);
        }
        return panel;
    }
}
