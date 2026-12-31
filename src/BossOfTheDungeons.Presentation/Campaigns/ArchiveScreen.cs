namespace BossOfTheDungeons.Presentation.Campaigns;

internal static class ArchiveScreen
{
    public static StartConditions? Open(Menu menu, RunArchive archive, Action refresh)
    {
        int selected = 0;
        while (!menu.Exiting)
        {
            var book = archive.Book;
            var options = new Option[]
            {
                new("Походы", $"{book.Attempts.Length}/{RunBook.Limit}"),
                new("Рекорды", book.Records.Length.ToString(), Tone.Gold),
                new("Достижения", $"{book.Achievements.Count}/{Enum.GetValues<Achievement>().Length}"),
                new("Энциклопедия", Color: Tone.Teal),
                new("Обновить из сохранения"),
                new("Очистить хронику", Color: Tone.Red)
            };
            Panel Details(int i)
            {
                var panel = new Panel();
                if (archive.Error != null) panel.Add(Terminal.SafeText(archive.Error), Tone.Red);
                panel.Add(i switch
                {
                    0 => "Здесь хранятся последние 50 попыток. Выберите одиночный поход, чтобы начать заново с тем же сидом и правилами.",
                    1 => "Лучшее время до цели или за круг Атласа. При равенстве остаётся первая победа.",
                    2 => "Победы в испытаниях и режиме «Одна жизнь», первая корона Атласа и победа над четырьмя правителями.",
                    3 => "Здесь собраны открытия всех героев. Посмотрите, каких врагов вы встречали, какие умения и вещи находили.",
                    4 => "Добавить в хронику текущий поход из сохранения. Если он уже в списке, обновится его запись.",
                    _ => "Удалить все результаты и открытия без возможности отмены. Текущий поход сохранится."
                });
                panel.Hint(Terminal.SafeText(archive.Path));
                return panel;
            }
            selected = menu.Choose(new Page("Хроника", options, Details), selected);
            if (selected < 0) break;
            switch (selected)
            {
                case 0:
                    if (Browse(menu, "Походы", book.Attempts, a => a.Start,
                        a => new Option(a.Name, Outcome(a)), Describe, a => a.Story) is { } attempt) return attempt;
                    break;
                case 1:
                    if (Browse(menu, "Рекорды", book.Records, r => r.Group.Start,
                        r => new Option(r.Name, $"{r.Ticks} т.", Tone.Gold), Describe) is { } best) return best;
                    break;
                case 2: Achievements(menu, book); break;
                case 3: Encyclopedia.Show(menu, book.Knowledge); break;
                case 4:
                    archive.Retry();
                    refresh();
                    menu.Show("Обновление хроники", new Panel
                    {
                        { archive.Error == null ? "Поход учтён." : Terminal.SafeText(archive.Error),
                            archive.Error == null ? Tone.Green : Tone.Red }
                    });
                    break;
                case 5:
                    if (menu.Confirm("Очистить хронику", new Panel
                    {
                        "Удалить историю походов, рекорды, достижения и открытия? Отменить удаление нельзя.",
                        { Terminal.SafeText(archive.Path), Tone.Dim }, "Текущий поход сохранится."
                    }, "Очистить"))
                    {
                        archive.Clear();
                        refresh();
                    }
                    break;
            }
        }
        return null;
    }

    private static StartConditions? Browse<T>(Menu menu, string title, IReadOnlyList<T> rows,
        Func<T, StartConditions> start, Func<T, Option> label, Func<T, Panel> describe,
        Func<T, StoryPage[]>? story = null)
    {
        if (rows.Count == 0)
        {
            menu.Show(title, new Panel { "Записей пока нет." });
            return null;
        }
        var page = new Page(title, rows.Select(label).ToArray(), i => describe(rows[i]))
        {
            Footer = story == null ? "Enter Повторить · Esc Назад" : "N имена  Enter поход  [ ] текст  Esc",
            Shortcuts = story == null ? [] : [Key.N]
        };
        int selected = 0;
        while (!menu.Exiting)
        {
            var selection = menu.Select(() => page, selected);
            selected = selection.Index;
            if (selected < 0) break;
            var row = rows[selected];
            if (selection.Key == Key.N && story != null)
            {
                var pages = story(row);
                if (pages.Length == 0) menu.Show(NameScreen.Title, new Panel { "В Дозоре встреч у ворот нет." });
                else NameScreen.Read(menu, pages);
                continue;
            }
            var panel = describe(row);
            if (start(row).PartySize > 1)
            {
                menu.Show("Совместный поход", panel);
                continue;
            }
            panel.Hint("Вы начнёте с первого этажа. Добыча и изученные умения в новый поход не перейдут.");
            if (menu.Confirm("Повторить условия", panel, "Выбрать героя")) return start(row);
        }
        return null;
    }

    private static Panel Profile(StartConditions start, string name, Ascendancy path, int ticks)
    {
        string subclass = path == Ascendancy.None ? "без подкласса" : Talents.Describe(path).Name;
        return new Panel
        {
            { $"{start.Rules.Name} · {ticks} т.", Tone.Gold },
            $"{name} · {Labels.Class(start.Class)} · {subclass}",
            { $"{Labels.Seed(start.Seed)} · v{start.Version}.{start.Revision}", Tone.Teal }
        };
    }

    private static string Outcome(Attempt attempt) => attempt.Transferred ? "Передано" : attempt.State switch
    {
        CampaignState.Victory => "Победа",
        CampaignState.Fallen => "Поражение",
        CampaignState.Crowned => "Корона собора",
        CampaignState.Completed => "Эхо пройдено",
        CampaignState.Crossroads => "Развилка",
        CampaignState.Fighting => "В бою",
        _ => "В пути"
    };

    private static Panel Describe(Attempt attempt)
    {
        var panel = Profile(attempt.Start, attempt.Name, attempt.Path, attempt.Ticks);
        if (attempt.Start.PartySize > 1) panel.Add($"Мест в отряде · {attempt.Start.PartySize}");
        if (attempt.Returns > 0) panel.Add($"Возвратов · {attempt.Returns}", Tone.Violet);
        panel.Add(attempt.Start.Rules.Goal);
        panel.Add($"{Outcome(attempt)} · Побед в боях {attempt.Cleared}");
        if (attempt.Cleared >= Dungeon.FinalDepth) panel.Add($"Корон Атласа {attempt.Crowns} · Печатей {attempt.Seals}/3");
        return panel;
    }

    private static Panel Describe(BestTime result)
    {
        var group = result.Group;
        var panel = Profile(group.Start, result.Name, result.Path, result.Ticks);
        panel.Add(group.Rank == 0 ? group.Start.Rules.Goal : $"Круг Атласа · сложность {group.Rank}");
        if (group.Start.PartySize > 1) panel.Add($"Мест в отряде · {group.Start.PartySize}");
        if (group.Returned) panel.Add("С возвратом", Tone.Violet);
        if (group.Rank > 0 || group.Start.Rules.OneLife)
        {
            panel.Add(group.Stake switch
            {
                Stake.Patrol => "Только Дозор",
                Stake.Breach => "Только Пролом",
                _ => "Смешанная ставка"
            });
            panel.Add(Labels.AtlasRoute(result.Map));
            panel.Hint(result.Talents.IsEmpty ? "Без талантов Атласа" :
                "Атлас · " + string.Join(", ", result.Talents.Select(AtlasScreen.TalentName)));
        }
        return panel;
    }

    private static void Achievements(Menu menu, RunBook book)
    {
        var marks = Enum.GetValues<Achievement>();
        string Name(Achievement mark) => mark switch
        {
            Achievement.NoFlask => "Без фляги",
            Achievement.SelfReliant => "Своими руками",
            Achievement.OneLife => "Одна жизнь",
            Achievement.Crown => "Первая корона Атласа",
            _ => "Четыре правителя"
        };
        var options = marks.Select(m => new Option(Name(m), book.Achievements.Contains(m) ? "✓" : "·")).ToArray();
        menu.Choose(new Page("Достижения", options, i => new Panel
        {
            { Name(marks[i]), Tone.Gold },
            book.Achievements.Contains(marks[i]) ? "Получено" : "Пока не получено"
        }));
    }
}
