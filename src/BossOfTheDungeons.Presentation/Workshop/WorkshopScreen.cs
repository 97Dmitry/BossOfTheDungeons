using BossOfTheDungeons.Application.Workshop;

namespace BossOfTheDungeons.Presentation.Workshop;

public static class WorkshopScreen
{
    public static void Open(WorkshopSession session, bool plain, bool ascii, bool still)
    {
        using var terminal = new Terminal(plain, ascii, still);
        Open(session, new Menu(terminal));
    }

    internal static void Open(WorkshopSession session, Menu menu)
    {
        bool reloaded = false;
        while (!menu.Exiting)
        {
            int choice = menu.Choose(WorkshopMap.Home(session, reloaded));
            reloaded = false;
            switch (choice)
            {
                case 0:
                    session.Start();
                    while (TestRoute(session.Run!, menu)) session.Start();
                    if (menu.Exiting) return;
                    session.Reset();
                    break;
                case 1:
                    WorkshopMap.Browse(menu, session.Pack);
                    break;
                case 2:
                    if (session.Reload() is { } error)
                        menu.Show("Файл не принят", new Panel
                        {
                            { Terminal.SafeText(error), Tone.Red },
                            "Прежнюю схему можно использовать. Исправьте файл и перечитайте его снова."
                        });
                    else reloaded = true;
                    break;
                default: return;
            }
        }
    }

    private static bool TestRoute(WorkshopRun run, Menu menu)
    {
        while (!run.Finished)
        {
            if (!Fight(run, menu)) return false;
            menu.Ending = BattleReel.Solo(run.Hero.Class, run.Battle, run.LastAction);
            if (run.Finished) break;
            int index = menu.Choose(WorkshopMap.Exits(run));
            if (index < 0 || !run.Take(run.Current.Exits[index].Id)) return false;
        }

        bool won = run.Battle.Won;
        if (!won && run.LastAction == null)
            menu.Ending = BattleReel.Solo(run.Hero.Class, run.Battle, null);
        var panel = new Panel
        {
            { $"{run.Current.Symbol} {run.Current.Name} · Сид {run.Seed}", Tone.Teal },
            { $"Жизнь {run.Hero.Health}/{run.Hero.Stats().Life} · Уровень {run.Hero.Level}", Tone.Paper }
        };
        if (won) panel.Add(WorkshopText.Prize(run.LastReward!), Tone.Gold);
        else if (run.LastAction == null) BattleLog.Opening(panel, run.Battle);
        else BattleLog.Append(panel, run.LastAction.Result);
        panel.Hint("Новая попытка начнётся с тем же сидом и набором залов.");
        return menu.Choose(new Page(won ? "Маршрут пройден" : "Герой пал",
            [new("Повторить попытку"), new("К схеме залов")], _ => panel)
        {
            Tag = "МАСТЕРСКАЯ",
            Aside = _ => Illustrations.Hero(run.Hero.Class)
        }) == 0;
    }

    private static bool Fight(WorkshopRun run, Menu menu)
    {
        var opening = run.Battle;
        List<PlayedTurn> turns = [];
        int selected = 0, target = 0;
        bool fresh = true;
        while (!run.Battle.Over)
        {
            var view = new BattleView(run.Hero, run.Battle, run.Seed, target, run.LastAction)
            {
                HallTitle = run.Current.Name
            };
            selected = view.Choose(menu, selected, fresh);
            if (selected < 0) return false;
            var commands = view.Commands;
            fresh = false;
            if (selected >= commands.Length)
            {
                if (selected == commands.Length) view.Inspect(menu);
                else Review(menu, opening, turns);
                target = view.Target;
                selected = 0;
                continue;
            }

            var command = commands[selected];
            target = view.Target;
            if (!run.Play(command)) continue;
            turns.Add(run.LastAction!);
            fresh = true;
            if (!command.TargetsEnemy()) selected = 0;
        }
        return true;
    }

    private static void Review(Menu menu, Battle opening, List<PlayedTurn> turns)
    {
        var panel = new Panel();
        BattleLog.Opening(panel, opening);
        if (turns.Count == 0)
        {
            menu.Show("До первого хода", panel);
            return;
        }
        var options = turns.Select(t => new Option(Labels.ActionName(t.Command), $"Такт {t.Before.Round}")).ToArray();
        menu.Choose(new Page("Разбор боя", options, i =>
        {
            var log = new Panel();
            if (i == 0) log.AddRange(panel);
            log.Title(Labels.ActionName(turns[i].Command));
            BattleLog.Append(log, turns[i].Result);
            return log;
        }), turns.Count - 1);
    }
}
