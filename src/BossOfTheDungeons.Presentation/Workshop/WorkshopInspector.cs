using BossOfTheDungeons.Application.Workshop;

namespace BossOfTheDungeons.Presentation.Workshop;

// Both clients must see the same validation errors and conflicts from WorkshopSession.
internal sealed partial class WorkshopInspector(WorkshopSession session, Menu menu)
{
    private WorkshopEditor Editor => session.Editor!;
    private WorkshopSource Source => Editor.Source;
    private bool _home;
    private bool Active => !_home && !menu.Exiting;
    private string? _status;

    public void Open()
    {
        int selected = 0;
        while (true)
        {
            _home = false;
            var pack = Source;
            Option[] actions = [
                new("Залы и выходы", $"{pack.Halls.Length}/{WorkshopCatalog.MaxHalls}", Tone.Gold),
                new("Встречи", $"{pack.Encounters.Length}"),
                new("Награды", $"{pack.Rewards.Length}"),
                new("Набор и вход"),
                new("Сид", session.Seed.ToString()),
                new("Пробный бой", "E", Tone.Teal),
                new("Сохранить", "F", Tone.Green),
                new("Отменить правку", "X", Blocked: Editor.CanUndo ? null : "Нет предыдущей правки."),
                new("Вернуть правку", "R", Blocked: Editor.CanRedo ? null : "Нет отменённой правки."),
                new("Сохранить копию", Color: Editor.Conflict ? Tone.Gold : Tone.Paper),
                new("Перечитать файл"),
                new("Таланты", $"T · {pack.Tree.Nodes.Length}", Tone.Teal),
                new("К мастерской")
            ];
            string[] hints = [
                "Выберите зал, задайте условия боя и укажите, куда ведут выходы.",
                "Если измените встречу, она изменится во всех залах. Для одного зала создайте в нём копию.",
                "Чтобы задать особую награду, откройте нужный выход и создайте копию.",
                "Измените название набора, идентификатор или первый зал.",
                "Введите целое число. Сид используется только в пробных боях.",
                "Бой начнётся в первом зале черновика. Файл останется без изменений.",
                "Проверить маршрут и сохранить набор. Если проверка не пройдёт, файл останется прежним.",
                "Вернуться к предыдущей версии черновика.",
                "Повторить отменённую правку.",
                "Сохранить черновик в соседний файл и продолжить правку оригинала.",
                "Снова открыть файл с диска. Несохранённые изменения и история правок пропадут.",
                "Соберите группы талантов. Задайте цену, входы, исключения и привяжите таланты к выходам.",
                "Закрыть редактор и вернуться к схеме залов."
            ];
            int choice = Pick($"Редактор · {pack.Name}", actions, i => new Panel
            {
                { Editor.Error ?? "Маршрут готов к проверке.", Editor.Error == null ? Tone.Green : Tone.Red },
                hints[i],
                { $"Вход · {HallName(pack.Start)}", Tone.Teal },
                { $"Набор · {pack.Id}", Tone.Dim },
                "E бой · F сохранить · X отменить · R вернуть · M к редактору"
            }, selected, talents: 11);
            if (_home) continue;
            if (choice < 0 || choice == actions.Length - 1)
            {
                if (!Editor.Dirty || menu.CanLeave(Leave)) return;
                continue;
            }
            selected = choice;
            switch (choice)
            {
                case 0: BrowseHalls(); break;
                case 1: BrowseEncounters(); break;
                case 2: BrowseRewards(); break;
                case 3: EditPack(); break;
                case 4:
                    EditNumber("Сид", session.Seed, int.MinValue, int.MaxValue, value =>
                    {
                        session.Seed = value;
                        return null;
                    });
                    break;
                case 5: TestRoute(); break;
                case 6: Save(); break;
                case 7: Apply(Editor.Undo()); break;
                case 8: Apply(Editor.Redo()); break;
                case 9: SaveCopy(); break;
                case 10:
                    if (!Editor.Dirty || menu.Confirm("Перечитать набор?", "Несохранённые правки будут потеряны.", "Перечитать"))
                        Apply(session.Reload(), "Файл перечитан");
                    break;
                case 11: BrowseTalents(); break;
            }
        }
    }

    private bool Leave()
    {
        int choice = menu.Choose(new Page("Есть несохранённые правки",
            [new("Продолжить правку"), new("Сохранить и выйти", Color: Tone.Green),
                new("Выйти без сохранения", Color: Tone.Red)],
            _ => new Panel { "При выходе без сохранения черновик и история правок будут потеряны." }));
        if (choice == 1) return Save();
        if (choice != 2) return false;
        Editor.Discard();
        return true;
    }

    private bool Save() => Apply(session.Save(), "Набор сохранён");

    private void TestRoute()
    {
        WorkshopScreen.Trial(session, menu);
        if (session.Run != null) session.Reset();
    }

    private void SaveCopy()
    {
        if (Apply(session.SaveCopy(), "Копия сохранена"))
            menu.Show("Копия сохранена", new Panel
            {
                { Terminal.SafeText(session.CopyPath!), Tone.Teal },
                "Вы продолжаете редактировать исходный набор."
            });
    }

    private bool Apply(string? error, string? status = null)
    {
        _status = status;
        if (error == null) return true;
        _status = null;
        menu.Show("Изменения не приняты", new Panel { { Terminal.SafeText(error), Tone.Red } });
        return false;
    }

    private int Pick(string title, IReadOnlyList<Option> options, Func<int, Panel> details,
        int selected = 0, Func<int, Portrait?>? aside = null, int talents = -1)
    {
        while (Active)
        {
            string state = Editor.Conflict ? "Конфликт версий" : Editor.Dirty ? "Черновик" : "На диске";
            string? warning = Editor.Conflict ? "Файл изменён. Сохраните копию." : Editor.Error;
            var page = new Page(title, options, i =>
            {
                var panel = details(i);
                if (session.Notice != null) panel.Hint(Terminal.SafeText(session.Notice));
                if (Editor.Error != null) panel.Add(Editor.Error, Tone.Red);
                return panel;
            })
            {
                Header = new Panel { { $"{state} · Сид {session.Seed} · {_status ?? session.Notice ?? Source.Name}", Tone.Teal } },
                Tag = "МАСТЕРСКАЯ",
                Aside = aside,
                Notice = warning,
                CanHelp = false,
                Shortcuts = talents >= 0 ? [Key.E, Key.F, Key.X, Key.R, Key.M, Key.T] : [Key.E, Key.F, Key.X, Key.R, Key.M],
                Footer = talents >= 0 ? "T таланты  E бой  F запись  X R  Esc" : "↑↓ Enter [ ]  E бой F запись M меню Esc"
            };
            var (index, key) = menu.Select(() => page, selected, refresh: session.Poll);
            selected = index;
            switch (key)
            {
                case Key.T: return talents;
                case Key.E: TestRoute(); break;
                case Key.F: Save(); break;
                // After a history change or external reload, any nested index may
                // have disappeared. Return to the root before reading it again.
                case Key.X: _home = Apply(Editor.Undo(), "Отменено"); break;
                case Key.R: _home = Apply(Editor.Redo(), "Возвращено"); break;
                case Key.Refresh: _status = null; _home = true; break;
                case Key.M: _home = true; break;
                default: return index;
            }
        }
        return -1;
    }

    private void EditText(string title, string current, int limit, Func<string, string?> change)
    {
        string hint = limit switch
        {
            32 => "Начните с буквы a–z. Допустимы строчные латинские буквы, цифры и дефис.",
            1 => "Один видимый символ ASCII, например Y, > или *.",
            _ => $"До {limit} знаков без управляющих символов."
        };
        if (menu.Edit(title, current, limit, hint) is { } value && current != value) Apply(change(value));
    }

    private void EditNumber(string title, int current, int min, int max, Func<int, string?> change)
    {
        string hint = $"Целое число от {min} до {max}.";
        if (menu.Edit(title, current.ToString(), Math.Max(min.ToString().Length, max.ToString().Length), hint) is not { } text) return;
        if (!int.TryParse(text, out int value) || value < min || value > max) Apply(hint);
        else if (current != value) Apply(change(value));
    }

    private void EditPack()
    {
        int selected = 0;
        while (Active)
        {
            var pack = Source;
            string[] fields = [pack.Name, pack.Id, HallName(pack.Start)];
            selected = Pick("Набор и вход", [new("Название"), new("Идентификатор"), new("Первый зал")],
                i => new Panel { { fields[i], Tone.Gold }, $"Схема {pack.Schema}" }, selected);
            switch (selected)
            {
                case 0: EditText("Название набора", pack.Name, 36, x => Editor.SetPack(pack.Id, x, pack.Start)); break;
                case 1: EditText("Идентификатор набора", pack.Id, 32, x => Editor.SetPack(x, pack.Name, pack.Start)); break;
                case 2:
                    int hall = ChooseHall("Первый зал", pack.Start);
                    if (hall >= 0) Apply(Editor.SetPack(pack.Id, pack.Name, pack.Halls[hall].Id));
                    break;
                default: return;
            }
        }
    }
}
