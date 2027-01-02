using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Domain.Workshop;

namespace BossOfTheDungeons.Presentation.Workshop;

internal static class WorkshopMap
{
    public static Page Home(WorkshopSession session, bool reloaded)
    {
        var pack = session.Pack;
        var brief = Branch(pack, pack.Start);
        brief.Space();
        brief.Hint("Esc в бою сбрасывает попытку. Поход и Дозор не изменятся.");
        var file = new Panel
        {
            { pack.Id, Tone.Gold },
            "Между боями игра проверяет, изменился ли файл. Enter — перечитать сейчас. При ошибке сохранится прежняя схема.",
            { $"Схема {pack.Schema} · SHA-256", Tone.Dim },
            pack.Checksum
        };
        var choices = new List<Option> {
            new("Начать бой", Color: Tone.Teal), new("Схема залов", $"{pack.Halls.Length}"),
            new("Перечитать файл")
        };
        if (session.Editor != null) choices.Add(new("Редактор", Color: Tone.Gold));
        choices.Add(new("Выйти"));
        return new Page($"Мастерская · {pack.Name}", choices, i => i switch
        {
            1 => Overview(pack),
            2 => file,
            3 when session.Editor != null => new Panel
            {
                { "Редактор маршрута", Tone.Gold },
                "Измените залы, выходы, противников, награды и таланты. Черновик можно испытать в бою до сохранения."
            },
            >= 3 => new Panel { "Закрыть мастерскую." },
            _ => brief
        })
        {
            CompactTitle = pack.Name,
            Notice = session.Notice,
            Tag = $"SHA-256 · {Layout.Clip(pack.Checksum, 13)}",
            Header = new Panel { { $"Сид {session.Seed} · Воин · {(reloaded ? "Файл обновлён" : "Пробный бой")}", Tone.Teal } },
            Aside = _ => Illustrations.Hero(CharacterClassEnum.Warrior),
            Draw = layout =>
            {
                layout.Heading();
                layout.ListAndDetails(layout.Header(1) + 1, "МАСТЕРСКАЯ",
                    layout.Choice switch
                    {
                        0 => "ПЕРВЫЙ ЗАЛ",
                        1 => "МАРШРУТ",
                        2 => "НАБОР",
                        3 when session.Editor != null => "ПРАВКА",
                        _ => "ВЫХОД"
                    });
            }
        };
    }

    private static Panel Overview(HallPack pack)
    {
        var panel = new Panel();
        foreach (var hall in pack.Halls)
        {
            panel.Add($"{hall.Symbol} {hall.Name}", hall == pack.Start ? Tone.Gold : Tone.Paper);
            Branches(panel, pack, hall, prizes: false);
        }
        panel.Hint("Enter — посмотреть залы по отдельности.");
        return panel;
    }

    private static Page Graph(HallPack pack, string? notice)
    {
        var options = pack.Halls.Select(h => new Option(h.Name, h == pack.Start ? "Вход" : "",
            h == pack.Start ? Tone.Gold : Tone.Paper, Marker: h.Symbol)).ToArray();
        return new Page($"Схема залов · {pack.Name}", options, i => Branch(pack, pack.Halls[i]))
        {
            Tag = "МАСТЕРСКАЯ",
            Notice = notice,
            Aside = i =>
            {
                var kind = pack.Halls[i].Enemies[0].Kind;
                return new Portrait(Sprites.Monster(kind), Sprites.Accent(kind), Tone.Red);
            },
            Footer = "↑↓ Зал  [ ] Текст  Enter Выходы  Esc Назад",
            Draw = layout =>
            {
                layout.Heading();
                layout.ListAndDetails(2, "ЗАЛЫ", "УСЛОВИЯ И ВЫХОДЫ");
            }
        };
    }

    public static void Browse(Menu menu, WorkshopSession session)
    {
        string focus = session.Pack.Start.Id;
        while (!menu.Exiting)
        {
            var pack = session.Pack;
            int current = pack.Halls.IndexOf(pack.Halls.FirstOrDefault(h => h.Id == focus) ?? pack.Start);
            var (selected, key) = menu.Select(() => Graph(pack, session.Notice), current, refresh: session.Poll);
            if (selected < 0) return;
            var hall = pack.Halls[selected];
            focus = hall.Id;
            if (key == Key.Refresh) continue;
            var (link, next) = menu.Select(() => Doors(pack, hall) with
            {
                Tag = "ПРОСМОТР",
                Header = new Panel { { "Пробный бой ещё не начат.", Tone.Dim } }
            }, 0, refresh: session.Poll);
            if (next == Key.Pick && hall.Exits[link].Target is { } target) focus = target;
        }
    }

    private static Panel Branch(HallPack pack, Hall hall)
    {
        var panel = new Panel
        {
            { $"{hall.Symbol} {hall.Name}", Tone.Gold },
            { WorkshopText.Title(hall.EncounterInfo), Tone.Red },
            { $"Враги · {WorkshopText.Opponents(hall)}", Tone.Red },
            { hall.Hazards.IsEmpty ? "Без условий" : $"Условия · {WorkshopText.Dangers(hall)}", Tone.Violet },
            hall.EncounterInfo.Description,
            hall.Description
        };
        Branches(panel, pack, hall, prizes: true);
        panel.Space();
        panel.Add($"{Dungeon.Region(hall.Depth)} · {hall.Id}", Tone.Dim);
        if (hall.Hazards.Any(h => h is Hazard.Vitality or Hazard.Fury))
            panel.Hint("До применения условий");
        foreach (var foe in hall.Enemies)
            panel.Add($"{Bestiary.Get(foe.Kind).Name} · жизнь {foe.Life}, сила {foe.Strength}");
        foreach (var hazard in hall.Hazards)
        {
            var rule = Dungeon.Describe(hazard);
            panel.Add($"{rule.Name} · {rule.Effect}", Tone.Violet);
        }
        return panel;
    }

    private static void Branches(Panel panel, HallPack pack, Hall hall, bool prizes)
    {
        for (int i = 0; i < hall.Exits.Length; i++)
        {
            var exit = hall.Exits[i];
            bool last = i == hall.Exits.Length - 1;
            string branch = last ? "└─" : "├─";
            panel.Add($"{branch} {exit.Symbol} {exit.Name} → {WorkshopText.Destination(pack, exit)}", Tone.Teal);
            if (exit.Talent is { } talent) panel.Add($"   {WorkshopText.Offer(talent)}", Tone.Teal);
            if (prizes)
                panel.Add($"{(last ? " " : "│")}  {WorkshopText.Title(exit.RewardInfo)} · {WorkshopText.Prize(exit.Reward)}", Tone.Gold);
        }
    }

    public static Page Exits(WorkshopRun run) => Doors(run.Pack, run.Current, run.Progress) with
    {
        Title = $"Победа · {run.Current.Name}",
        Header = new Panel { { $"Жизнь {run.Hero.Health}/{run.Hero.Stats().Life} · Выберите выход", Tone.Green } },
        Tag = "МАСТЕРСКАЯ",
        Aside = _ => Illustrations.Hero(run.Hero.Class)
    };

    private static Page Doors(HallPack pack, Hall hall, WorkshopProgress? progress = null)
    {
        var options = hall.Exits.Select(e => new Option(e.Name, Color: Tone.Teal, Marker: e.Symbol,
            Blocked: progress?.Blocked(e.Talent))).ToArray();
        Panel Details(int i)
        {
            var exit = hall.Exits[i];
            var panel = new Panel
            {
                { $"{exit.Symbol} {exit.Name} → {WorkshopText.Destination(pack, exit)}", Tone.Teal },
                { WorkshopText.Title(exit.RewardInfo), Tone.Gold },
                { WorkshopText.Prize(exit.Reward), Tone.Gold },
                exit.RewardInfo.Description,
                exit.Description
            };
            if (exit.Talent is { } talent)
            {
                var offer = new Panel { { WorkshopText.Offer(talent), Tone.Gold } };
                if (progress is { } path)
                {
                    if (path.Blocked(talent) is { } reason) offer.Add(reason, Tone.Red);
                    else offer.Add($"Очки · {path.Remaining} → {path.Remaining - talent.Cost}", Tone.Teal);
                }
                offer.Add(WorkshopText.Effect(talent));
                offer.Hint(WorkshopText.Requirements(talent));
                panel.InsertRange(1, offer);
            }
            if (exit.Target is { } next)
            {
                panel.Space();
                panel.AddRange(Branch(pack, pack.Find(next)));
            }
            return panel;
        }
        return new Page($"Выходы · {hall.Name}", options, Details);
    }
}
