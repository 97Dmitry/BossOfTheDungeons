using BossOfTheDungeons.Application.Workshop;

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
            "Измените и сохраните файл, затем нажмите Enter. При ошибке останется прежняя схема.",
            { $"Схема {pack.Schema} · SHA-256", Tone.Dim },
            pack.Checksum
        };
        return new Page($"Мастерская · {pack.Name}", [
            new("Начать бой", Color: Tone.Teal), new("Схема залов", $"{pack.Halls.Length}"),
            new("Перечитать файл"), new("Выйти")
        ], i => i switch
        {
            1 => Overview(pack),
            2 => file,
            3 => new Panel { "Закрыть мастерскую." },
            _ => brief
        })
        {
            CompactTitle = pack.Name,
            Tag = $"SHA-256 · {Layout.Clip(pack.Checksum, 13)}",
            Header = new Panel { { $"Сид {session.Seed} · Воин · {(reloaded ? "Файл обновлён" : "Пробный бой")}", Tone.Teal } },
            Aside = _ => Illustrations.Hero(CharacterClassEnum.Warrior),
            Draw = layout =>
            {
                layout.Heading();
                layout.ListAndDetails(layout.Header(1) + 1, "МАСТЕРСКАЯ",
                    layout.Choice switch { 0 => "ПЕРВЫЙ ЗАЛ", 1 => "МАРШРУТ", 2 => "НАБОР", _ => "ВЫХОД" });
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

    public static void Browse(Menu menu, HallPack pack)
    {
        var options = pack.Halls.Select(h => new Option(h.Name, h == pack.Start ? "Вход" : "",
            h == pack.Start ? Tone.Gold : Tone.Paper, Marker: h.Symbol)).ToArray();
        var graph = new Page($"Схема залов · {pack.Name}", options, i => Branch(pack, pack.Halls[i]))
        {
            Tag = "МАСТЕРСКАЯ",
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
        int selected = pack.Halls.IndexOf(pack.Start);
        while ((selected = menu.Choose(graph, selected)) >= 0)
        {
            var hall = pack.Halls[selected];
            int link = menu.Choose(Doors(pack, hall) with
            {
                Tag = "ПРОСМОТР",
                Header = new Panel { { "Пробный бой ещё не начат.", Tone.Dim } }
            });
            if (link >= 0 && hall.Exits[link].Target is { } target)
                selected = pack.Halls.IndexOf(pack.Find(target));
        }
    }

    private static Panel Branch(HallPack pack, Hall hall)
    {
        var panel = new Panel
        {
            { $"{hall.Symbol} {hall.Name}", Tone.Gold },
            hall.Description,
            { $"Враги · {WorkshopText.Opponents(hall)}", Tone.Red },
            { hall.Hazards.IsEmpty ? "Без условий" : $"Условия · {WorkshopText.Dangers(hall)}", Tone.Violet }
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
            if (prizes) panel.Add($"{(last ? " " : "│")}  {WorkshopText.Prize(exit.Reward)}", Tone.Gold);
        }
    }

    public static Page Exits(WorkshopRun run) => Doors(run.Pack, run.Current) with
    {
        Title = $"Победа · {run.Current.Name}",
        Header = new Panel { { $"Жизнь {run.Hero.Health}/{run.Hero.Stats().Life} · Выберите выход", Tone.Green } },
        Tag = "МАСТЕРСКАЯ",
        Aside = _ => Illustrations.Hero(run.Hero.Class)
    };

    private static Page Doors(HallPack pack, Hall hall)
    {
        var options = hall.Exits.Select(e => new Option(e.Name, Color: Tone.Teal, Marker: e.Symbol)).ToArray();
        Panel Details(int i)
        {
            var exit = hall.Exits[i];
            var panel = new Panel
            {
                { $"{exit.Symbol} {exit.Name} → {WorkshopText.Destination(pack, exit)}", Tone.Teal },
                { WorkshopText.Prize(exit.Reward), Tone.Gold },
                exit.Description
            };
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
