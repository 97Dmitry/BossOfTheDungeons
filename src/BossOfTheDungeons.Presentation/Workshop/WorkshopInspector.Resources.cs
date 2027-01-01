using BossOfTheDungeons.Application.Workshop;

namespace BossOfTheDungeons.Presentation.Workshop;

internal sealed partial class WorkshopInspector
{
    private static Portrait PortraitOf(string id)
    {
        var kind = WorkshopCatalog.Enemies[id];
        return new Portrait(Sprites.Monster(kind), Sprites.Accent(kind), Tone.Red);
    }

    private static EnemyType TypeOf(string id) => Bestiary.Get(WorkshopCatalog.Enemies[id]);

    private static string Opponent(EnemySource enemy) =>
        $"{TypeOf(enemy.Kind).Name} · жизнь {enemy.Life}, сила {enemy.Strength}";

    private Panel EncounterDetails(EncounterSource encounter)
    {
        var panel = new Panel
        {
            { WorkshopText.Title(encounter.Name, encounter.Symbol), Tone.Gold },
            { encounter.Id, Tone.Dim },
            encounter.Description
        };
        foreach (var foe in encounter.Enemies) panel.Add(Opponent(foe), Tone.Red);
        var halls = Source.Halls.Where(h => h.Encounter == encounter.Id).Select(h => h.Name).ToArray();
        panel.Add(halls.Length == 0 ? "Не назначена" : $"Залы · {string.Join(", ", halls)}", Tone.Teal);
        panel.Hint("Отдельную копию встречи можно создать в меню зала.");
        return panel;
    }

    private void BrowseEncounters(int hall = -1)
    {
        int selected = hall < 0 ? 0 : Array.FindIndex(Source.Encounters, x => x.Id == Source.Halls[hall].Encounter);
        while (Active)
        {
            var list = Source.Encounters;
            var options = list.Select(e => new Option(WorkshopText.Title(e.Name, e.Symbol), $"{e.Enemies.Length}/3")).ToArray();
            selected = Pick(hall < 0 ? "Встречи" : "Назначить встречу", options, i => EncounterDetails(list[i]),
                selected, i => PortraitOf(list[i].Enemies[0].Kind));
            if (selected < 0) return;
            if (hall < 0) EditEncounter(selected);
            else
            {
                var origin = Source.Halls[hall];
                if (origin.Encounter != list[selected].Id)
                    Apply(Editor.SetHall(hall, origin with { Encounter = list[selected].Id }));
                return;
            }
        }
    }

    private void EditEncounter(int encounter)
    {
        int selected = 0;
        while (Active)
        {
            var battle = Source.Encounters[encounter];
            int count = battle.Enemies.Length;
            var options = battle.Enemies.Select(e => new Option(TypeOf(e.Kind).Name, $"{e.Life}/{e.Strength}")).ToList();
            options.Add(new("+ Противник", Color: Tone.Teal, Blocked: count == 3 ? "В группе до трёх врагов." : null));
            options.Add(new("Название"));
            options.Add(new("Описание"));
            options.Add(new("Знак", battle.Symbol));
            options.Add(new("Идентификатор"));
            options.Add(new("Удалить встречу", Color: Tone.Ember));
            selected = Pick($"Встреча · {battle.Name}", options, _ => EncounterDetails(battle), selected,
                i => i < count ? PortraitOf(battle.Enemies[i].Kind) : null);
            if (selected < 0) return;
            if (selected < count)
            {
                EditEnemy(encounter, selected);
                continue;
            }
            switch (selected - count)
            {
                case 0: if (Apply(Editor.AddEnemy(encounter))) EditEnemy(encounter, count); break;
                case 1: EditText("Название встречи", battle.Name, 36, x => Editor.SetEncounter(encounter, battle with { Name = x })); break;
                case 2: EditText("Описание встречи", battle.Description, 120, x => Editor.SetEncounter(encounter, battle with { Description = x })); break;
                case 3: EditText("Знак встречи", battle.Symbol, 1, x => Editor.SetEncounter(encounter, battle with { Symbol = x })); break;
                case 4: EditText("Идентификатор встречи", battle.Id, 32, x => Editor.SetEncounter(encounter, battle with { Id = x })); break;
                case 5:
                    if (menu.Confirm("Удалить встречу?", $"{battle.Name} · {battle.Id}", "Удалить") && Apply(Editor.RemoveEncounter(encounter))) return;
                    break;
            }
        }
    }

    private static Panel EnemyDetails(EnemySource enemy)
    {
        var type = TypeOf(enemy.Kind);
        var panel = new Panel
        {
            { Opponent(enemy), Tone.Gold },
            { string.Join(" → ", type.Pattern.Select(Intent.NameOf)), Tone.Red }
        };
        if (type.Boss) panel.Add($"Вторая фаза · {string.Join(" → ", type.SecondPhase.Select(Intent.NameOf))}", Tone.Violet);
        if (type.Warning != null) panel.Add(type.Warning);
        panel.Hint("Жизнь и сила указаны до применения условий зала.");
        return panel;
    }

    private void EditEnemy(int encounter, int index)
    {
        int selected = 0;
        while (Active)
        {
            var foe = Source.Encounters[encounter].Enemies[index];
            Option[] options = [
                new("Вид", foe.Kind), new("Жизнь", foe.Life.ToString()), new("Сила", foe.Strength.ToString()),
                new("Удалить противника", Color: Tone.Ember, Blocked: Source.Encounters[encounter].Enemies.Length == 1
                    ? "Оставьте хотя бы одного противника." : null)
            ];
            selected = Pick($"Противник · {TypeOf(foe.Kind).Name}", options, _ => EnemyDetails(foe), selected, _ => PortraitOf(foe.Kind));
            switch (selected)
            {
                case 0:
                    var kinds = WorkshopCatalog.Enemies.Keys.Order(StringComparer.Ordinal).ToArray();
                    int choice = Pick("Вид противника", kinds.Select(id => new Option(TypeOf(id).Name, id)).ToArray(),
                        i => EnemyDetails(foe with { Kind = kinds[i] }), Array.IndexOf(kinds, foe.Kind), i => PortraitOf(kinds[i]));
                    if (choice >= 0 && foe.Kind != kinds[choice])
                        Apply(Editor.SetEnemy(encounter, index, foe with { Kind = kinds[choice] }));
                    break;
                case 1: EditNumber("Жизнь", foe.Life, 1, 5000, x => Editor.SetEnemy(encounter, index, foe with { Life = x })); break;
                case 2: EditNumber("Сила", foe.Strength, 1, 200, x => Editor.SetEnemy(encounter, index, foe with { Strength = x })); break;
                case 3:
                    if (menu.Confirm("Убрать противника?", Opponent(foe), "Убрать") && Apply(Editor.RemoveEnemy(encounter, index))) return;
                    break;
                default: return;
            }
        }
    }

    private static string Prize(RewardSource reward) =>
        WorkshopText.Prize(new(reward.Gold, reward.Experience, reward.Shards, reward.HealPercent, []));

    private Panel RewardDetails(RewardSource reward)
    {
        var panel = new Panel
        {
            { WorkshopText.Title(reward.Name, reward.Symbol), Tone.Teal },
            { reward.Id, Tone.Dim },
            { Prize(reward), Tone.Gold },
            reward.Description
        };
        var doors = from hall in Source.Halls
                    from exit in hall.Exits
                    where exit.Reward == reward.Id
                    select $"{hall.Name} → {exit.Name}";
        foreach (var door in doors.DefaultIfEmpty("Не назначена")) panel.Add(door);
        panel.Hint("Укажите хотя бы одно число больше нуля. Чтобы изменить награду одного выхода, создайте копию в его меню.");
        return panel;
    }

    private void BrowseRewards(int hall = -1, int exit = -1)
    {
        int selected = hall < 0 ? 0 : Array.FindIndex(Source.Rewards, x => x.Id == Source.Halls[hall].Exits[exit].Reward);
        while (Active)
        {
            var list = Source.Rewards;
            selected = Pick(hall < 0 ? "Награды" : "Назначить награду",
                list.Select(r => new Option(WorkshopText.Title(r.Name, r.Symbol), Color: Tone.Gold)).ToArray(),
                i => RewardDetails(list[i]), selected);
            if (selected < 0) return;
            if (hall < 0) EditReward(selected);
            else
            {
                var door = Source.Halls[hall].Exits[exit];
                if (door.Reward != list[selected].Id)
                    Apply(Editor.SetExit(hall, exit, door with { Reward = list[selected].Id }));
                return;
            }
        }
    }

    private void EditReward(int index)
    {
        int selected = 0;
        while (Active)
        {
            var reward = Source.Rewards[index];
            Option[] options = [
                new("Золото", reward.Gold.ToString(), Tone.Gold), new("Опыт", reward.Experience.ToString()),
                new("Осколки", reward.Shards.ToString()), new("Лечение", $"{reward.HealPercent}%"),
                new("Название"), new("Описание"), new("Знак", reward.Symbol),
                new("Идентификатор"), new("Удалить награду", Color: Tone.Ember)
            ];
            selected = Pick($"Награда · {reward.Name}", options, _ => RewardDetails(reward), selected);
            switch (selected)
            {
                case 0: EditNumber("Золото", reward.Gold, 0, 500, x => Editor.SetReward(index, reward with { Gold = x })); break;
                case 1: EditNumber("Опыт", reward.Experience, 0, 500, x => Editor.SetReward(index, reward with { Experience = x })); break;
                case 2: EditNumber("Осколки", reward.Shards, 0, 50, x => Editor.SetReward(index, reward with { Shards = x })); break;
                case 3: EditNumber("Лечение в процентах", reward.HealPercent, 0, 100, x => Editor.SetReward(index, reward with { HealPercent = x })); break;
                case 4: EditText("Название награды", reward.Name, 36, x => Editor.SetReward(index, reward with { Name = x })); break;
                case 5: EditText("Описание награды", reward.Description, 120, x => Editor.SetReward(index, reward with { Description = x })); break;
                case 6: EditText("Знак награды", reward.Symbol, 1, x => Editor.SetReward(index, reward with { Symbol = x })); break;
                case 7: EditText("Идентификатор награды", reward.Id, 32, x => Editor.SetReward(index, reward with { Id = x })); break;
                case 8:
                    if (menu.Confirm("Удалить награду?", $"{reward.Name} · {reward.Id}", "Удалить") && Apply(Editor.RemoveReward(index))) return;
                    break;
                default: return;
            }
        }
    }
}
