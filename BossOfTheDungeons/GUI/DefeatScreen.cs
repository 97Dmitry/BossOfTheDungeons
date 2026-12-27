namespace BossOfTheDungeons.GUI;

internal static class DefeatScreen
{
    public static void Summary(Panel panel, DefeatAnalysis report)
    {
        var hit = report.Cause;
        int round = report.Fatal.Before.Round;
        string cause = hit.Kind switch
        {
            EventKind.EnemyStrike => report.Fatal.Before.Enemies[hit.Subject].Name,
            EventKind.WoundDamage => "урон от состояний",
            EventKind.Wave => "волна Пролома",
            EventKind.Collapse => "обрушение свода",
            _ => throw new ArgumentOutOfRangeException(nameof(report))
        };
        panel.Add($"Ход {round}  ·  {cause}" + (hit.Amount > 0 ? $"  −{hit.Amount}" : ""), Tone.Red);
        bool escape = !report.Escapes.IsEmpty;
        panel.Add((report.LookedBack, escape) switch
        {
            (false, true) => "На последнем ходу можно было выжить.",
            (true, true) => $"Выход был ходом раньше, на ходу {round - 1}.",
            (false, false) => "В первом раунде все действия смертельны.",
            (true, false) => "За два последних хода выхода нет."
        }, escape ? Tone.Green : Tone.Gold);
    }

    public static void Open(BattleReview review, Menu menu)
    {
        var report = review.Defeat!;
        int selected = 0;
        bool second = false;
        while (!menu.Exiting)
        {
            selected = menu.Choose(() => Build(review, second), selected,
                (i, _) =>
                {
                    if (!report.Escapes.IsEmpty && report.Escapes[i].Second != null) second = !second;
                });
            if (selected < 0) return;
            if (report.Escapes.IsEmpty)
            {
                Chronicle.ShowTurns(review, menu);
                continue;
            }
            var line = report.Escapes[selected];
            bool continuation = second && line.Second != null;
            var choice = continuation ? line.Second! : line.First;
            var actual = review.Turns.Last(t => t.Before.Round == choice.Move.Before.Round);
            Chronicle.Compare(review, actual, menu, choice, continuation ? line.First.Move : null);
        }
    }

    internal static Page Build(BattleReview review, bool second)
    {
        var report = review.Defeat!;
        var lines = report.Escapes;
        var header = new Panel();
        Summary(header, report);
        string checkedMoves = $"Вариантов на последнем ходу: {report.LastRoundOptions}.";
        var actual = report.Fatal;
        var options = lines.Select(line =>
        {
            var choice = line.First;
            string drink = choice.Flask != null ? "Ф + " : "";
            var action = choice.Move.Command;
            string target = action.TargetsEnemy() && choice.Move.Before.Enemies.Count > 1
                ? $" · {action.Target + 1}" : "";
            return new Option(drink + Labels.ActionName(action) + target,
                line.Outcome.Won ? "победа" : $"{line.Outcome.Life} ж.", line.Outcome.Won ? Tone.Gold : Tone.Teal);
        }).ToList();
        if (lines.IsEmpty) options.Add(new("Разобрать бой", Color: Tone.Teal));
        Panel Details(int index)
        {
            var panel = new Panel();
            if (lines.IsEmpty)
            {
                panel.Add(checkedMoves);
                panel.Add("Проверены все доступные цели, приёмы и защита, в том числе после фляги.");
                if (report.LookedBack) panel.Hint("Проверьте более ранние решения в разборе боя.");
                else panel.Hint(actual.Before.Room.Route == Route.Boss
                    ? "Проверьте сборку перед обязательным боем."
                    : "Проверьте сборку и выбор зала перед боем.");
            }
            else
            {
                var line = lines[index];
                bool selectSecond = second && line.Second != null;
                Step(panel, line.First, !selectSecond);
                if (line.Second != null) Step(panel, line.Second, selectSecond);
                panel.Add(line.Outcome.Won ? "Бой выигран." : "Герой пережил ход. Бой продолжается.", Tone.Green);
                ContractScreen.AppendStatus(panel, line.Outcome);
                panel.Hint("Enter — проверить выбранный приём в бою.");
                if (line.Second != null) panel.Hint("← → выбрать ход для проверки.");
                panel.Space();
                panel.Hint(checkedMoves);
                if (report.LookedBack)
                    panel.Hint("Все варианты последнего хода смертельны. Для каждого первого приёма показано одно продолжение.");
                panel.Hint("Сначала победы, затем варианты с наибольшим запасом жизни и барьера. Ф — фляга до приёма.");
            }
            panel.Space();
            panel.Title($"В походе: {Labels.ActionName(actual.Command)}");
            BattleLog.Append(panel, actual.Result);
            return panel;
        }
        return new Page("Причина гибели", options, Details)
        {
            Header = header,
            Tag = "ТОЛЬКО ПРОГНОЗ",
            Adjust = lines.Any(l => l.Second != null) ? "ход" : null,
            Aside = _ => Illustrations.Hero(review.Hero.Class)
        };
    }

    private static void Step(Panel panel, RoundChoice choice, bool selected)
    {
        var turn = choice.Move;
        var outcome = turn.Result.Next;
        string drink = choice.Flask == null ? "" : "Фляга → ";
        panel.Add($"{(selected ? "▸" : " ")} {turn.Before.Round}  {drink}{Labels.ActionName(turn.Command)}",
            selected ? Tone.Gold : Tone.Paper);
        if (turn.Command.TargetsEnemy())
            panel.Add($"  Цель: {turn.Before.Enemies[turn.Command.Target].Name}");
        panel.Add($"  Жизнь {outcome.Life} · Барьер {outcome.Barrier} · Мана {outcome.Mana}", Tone.Teal);
    }
}
