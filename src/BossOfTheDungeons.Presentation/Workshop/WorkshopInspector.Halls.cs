using BossOfTheDungeons.Application.Workshop;

namespace BossOfTheDungeons.Presentation.Workshop;

internal sealed partial class WorkshopInspector
{
    private string HallName(string? target) =>
        target == null ? "Конец пути" : Source.Halls.Single(h => h.Id == target).Name;

    private Panel Plan(HallSource hall)
    {
        var panel = new Panel
        {
            { $"{hall.Symbol} {hall.Name} · {hall.Id}", Tone.Gold },
            { Dungeon.Region(WorkshopCatalog.Regions[hall.Region]), Tone.Teal }
        };
        for (int i = 0; i < hall.Exits.Length; i++)
        {
            var exit = hall.Exits[i];
            string branch = i == hall.Exits.Length - 1 ? "└─" : "├─";
            panel.Add($"{branch} {exit.Symbol} {exit.Name} → {HallName(exit.Target)}", Tone.Teal);
        }
        panel.Add(hall.Description);
        foreach (string id in hall.Hazards)
        {
            var rule = Dungeon.Describe(WorkshopCatalog.Hazards[id]);
            panel.Add($"{rule.Name} · {rule.Effect}", Tone.Violet);
        }
        var encounter = Source.Encounters.Single(e => e.Id == hall.Encounter);
        foreach (var enemy in encounter.Enemies) panel.Add(Opponent(enemy), Tone.Red);
        foreach (var origin in Source.Halls)
            foreach (var door in origin.Exits.Where(e => e.Target == hall.Id))
                panel.Hint($"← {origin.Name} · {door.Name}");
        return panel;
    }

    private int ChooseHall(string title, string? focus, string? extra = null, string? hint = null)
    {
        var halls = Source.Halls;
        var options = halls.Select(h => new Option(h.Name, h.Id == Source.Start ? "Вход" : "",
            h.Id == Source.Start ? Tone.Gold : Tone.Paper, Marker: h.Symbol)).ToList();
        if (extra != null) options.Add(new(extra, Color: Tone.Teal));
        return Pick(title, options, i => i < halls.Length ? Plan(halls[i]) : new Panel { hint! },
            focus == null ? halls.Length : Array.FindIndex(halls, h => h.Id == focus));
    }

    private void Halls()
    {
        string focus = Source.Start;
        while (Active)
        {
            int h = ChooseHall("Схема залов", focus, "+ Новый зал",
                "Создать зал без связи. Затем назначьте его целью выхода или вставьте зал прямо из меню выхода.");
            if (h < 0) return;
            if (h == Source.Halls.Length && !Apply(Editor.AddHall(-1, 0))) continue;
            Hall(h);
            focus = Source.Halls[Math.Min(h, Source.Halls.Length - 1)].Id;
        }
    }

    private void Hall(int h)
    {
        int selected = 0;
        while (Active)
        {
            var hall = Source.Halls[h];
            Option[] actions = [
                new("Название"), new("Описание"), new("Знак", hall.Symbol), new("Регион"),
                new("Условия", $"{hall.Hazards.Length}/3"),
                new("Выходы", $"{hall.Exits.Length}/{WorkshopCatalog.MaxExits}", Tone.Teal),
                new("Противники", hall.Encounter, Tone.Red), new("Назначить встречу"),
                new("Своя копия встречи"), new("Идентификатор"),
                new("Сделать входом", Blocked: hall.Id == Source.Start ? "Это первый зал." : null),
                new("Удалить зал", Color: Tone.Ember)
            ];
            string[] hints = [
                hall.Name, hall.Description, $"Знак на схеме · {hall.Symbol}", Dungeon.Region(WorkshopCatalog.Regions[hall.Region]),
                "Выберите до трёх условий боя.", "Свяжите залы и настройте награду за каждый выход.",
                $"Изменения затронут все залы со встречей «{hall.Encounter}».",
                $"Заменить встречу «{hall.Encounter}» на другую из списка.",
                "Скопировать встречу и назначить копию только этому залу.",
                $"Все ссылки на «{hall.Id}» обновятся.", "Первый зал любой новой попытки.",
                "Если у зала один выход, ведущие сюда двери пройдут к его цели. Иначе они станут конечными."
            ];
            selected = Pick($"Зал · {hall.Name}", actions, i =>
            {
                var panel = Plan(hall);
                panel.Insert(0, new(hints[i]));
                return panel;
            }, selected, _ => PortraitOf(Source.Encounters.Single(e => e.Id == hall.Encounter).Enemies[0].Kind));
            switch (selected)
            {
                case 0: Text("Название зала", hall.Name, 36, x => Editor.SetHall(h, hall with { Name = x })); break;
                case 1: Text("Описание зала", hall.Description, 120, x => Editor.SetHall(h, hall with { Description = x })); break;
                case 2: Text("Знак зала", hall.Symbol, 1, x => Editor.SetHall(h, hall with { Symbol = x })); break;
                case 3: Region(h); break;
                case 4: Hazards(h); break;
                case 5: Exits(h); break;
                case 6: Encounter(Array.FindIndex(Source.Encounters, e => e.Id == hall.Encounter)); break;
                case 7: Encounters(h); break;
                case 8: if (Apply(Editor.AddEncounter(h))) Encounter(Source.Encounters.Length - 1); break;
                case 9: Text("Идентификатор зала", hall.Id, 32, x => Editor.SetHall(h, hall with { Id = x })); break;
                case 10: Apply(Editor.SetPack(Source.Id, Source.Name, hall.Id)); break;
                case 11:
                    if (menu.Confirm($"Удалить «{hall.Name}»?", hints[11], "Удалить") && Apply(Editor.RemoveHall(h))) return;
                    break;
                default: return;
            }
        }
    }

    private void Region(int h)
    {
        var hall = Source.Halls[h];
        var regions = WorkshopCatalog.Regions.OrderBy(x => x.Value).ToArray();
        int index = Pick("Регион", regions.Select(x => new Option(Dungeon.Region(x.Value))).ToArray(),
            i => new Panel { { Dungeon.Region(regions[i].Value), Tone.Gold }, regions[i].Key },
            Array.FindIndex(regions, x => x.Key == hall.Region));
        if (index >= 0 && regions[index].Key != hall.Region)
            Apply(Editor.SetHall(h, hall with { Region = regions[index].Key }));
    }

    private void Hazards(int h)
    {
        var rules = WorkshopCatalog.Hazards.OrderBy(x => x.Key, StringComparer.Ordinal).ToArray();
        int index = 0;
        while (Active)
        {
            var hall = Source.Halls[h];
            var options = rules.Select(x => new Option(Dungeon.Describe(x.Value).Name,
                hall.Hazards.Contains(x.Key) ? "Вкл" : "Выкл",
                hall.Hazards.Contains(x.Key) ? Tone.Teal : Tone.Paper)).ToArray();
            index = Pick($"Условия · {hall.Hazards.Length}/3", options, i => new Panel
            {
                Dungeon.Describe(rules[i].Value).Effect,
                { "Enter включает или выключает условие.", Tone.Dim }
            }, index);
            if (index < 0) return;
            var id = rules[index].Key;
            string[] next = hall.Hazards.Contains(id) ? [.. hall.Hazards.Where(x => x != id)] : [.. hall.Hazards, id];
            Apply(Editor.SetHall(h, hall with { Hazards = next }));
        }
    }

    private void Exits(int h)
    {
        int selected = 0;
        while (Active)
        {
            var hall = Source.Halls[h];
            var options = hall.Exits.Select(e => new Option(e.Name, Marker: e.Symbol)).ToList();
            options.Add(new("+ Добавить выход", Color: Tone.Teal));
            selected = Pick($"Выходы · {hall.Name}", options, i => i < hall.Exits.Length
                ? Passage(hall.Exits[i]) : new Panel { "Создать конечный выход, затем назначить ему цель и награду." }, selected);
            if (selected < 0) return;
            if (selected == hall.Exits.Length && !Apply(Editor.AddExit(h))) continue;
            Exit(h, selected);
        }
    }

    private Panel Passage(ExitSource door)
    {
        var reward = Source.Rewards.Single(r => r.Id == door.Reward);
        return new Panel
        {
            { $"{door.Symbol} {door.Name} → {HallName(door.Target)}", Tone.Teal },
            { Prize(reward), Tone.Gold }, door.Description,
            { $"Выход · {door.Id}  Награда · {door.Reward}", Tone.Dim }
        };
    }

    private void Exit(int h, int e)
    {
        int selected = 0;
        while (Active)
        {
            var door = Source.Halls[h].Exits[e];
            Option[] options = [
                new("Название"), new("Описание"), new("Знак", door.Symbol),
                new("Связать с залом", Color: Tone.Teal), new("Вставить новый зал"),
                new("Изменить награду", door.Reward, Tone.Gold), new("Назначить награду"),
                new("Своя копия награды"), new("Идентификатор"), new("Удалить выход", Color: Tone.Ember)
            ];
            string[] hints = [
                door.Name, door.Description, door.Symbol, "Выберите зал или завершите здесь маршрут.",
                "Вставить новый зал перед прежней целью. Настроить его можно на схеме залов.",
                "Правка общей награды затронет все связанные выходы.", "Выбрать награду из списка.",
                "Изменить приз только у этого выхода.", door.Id, "Связь с целью будет удалена."
            ];
            selected = Pick($"Выход · {door.Name}", options, i =>
            {
                var panel = Passage(door);
                panel.Insert(0, new(hints[i]));
                return panel;
            }, selected);
            switch (selected)
            {
                case 0: Text("Название выхода", door.Name, 36, x => Editor.SetExit(h, e, door with { Name = x })); break;
                case 1: Text("Описание выхода", door.Description, 120, x => Editor.SetExit(h, e, door with { Description = x })); break;
                case 2: Text("Знак выхода", door.Symbol, 1, x => Editor.SetExit(h, e, door with { Symbol = x })); break;
                case 3:
                    int target = ChooseHall("Куда ведёт выход?", door.Target, "Конец пути", "Завершить проверку после выдачи награды.");
                    if (target < 0) break;
                    string? id = target == Source.Halls.Length ? null : Source.Halls[target].Id;
                    if (id != door.Target) Apply(Editor.Link(h, e, id));
                    break;
                case 4: Apply(Editor.AddHall(h, e), "Зал добавлен"); break;
                case 5: Reward(Array.FindIndex(Source.Rewards, x => x.Id == door.Reward)); break;
                case 6: Rewards(h, e); break;
                case 7: if (Apply(Editor.AddReward(h, e))) Reward(Source.Rewards.Length - 1); break;
                case 8: Text("Идентификатор выхода", door.Id, 32, x => Editor.SetExit(h, e, door with { Id = x })); break;
                case 9:
                    if (menu.Confirm("Удалить выход?", door.Name, "Удалить") && Apply(Editor.RemoveExit(h, e))) return;
                    break;
                default: return;
            }
        }
    }
}
