using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;

namespace BossOfTheDungeons.Desktop.Play;

internal sealed partial class HallDesigner
{
    private const string IdRule = "До 32 знаков. Начните со строчной латинской буквы. Далее — строчные латинские буквы, цифры и дефис.";
    private const string SymbolRule = "Один видимый знак ASCII, например #, @, * или Y.";

    public string Guidance => Rows[Cursor].Help ?? Tab switch
    {
        Inspector.Enemies => $"Встреча «{Hall.Encounter}» · залов с ней {Source.Halls.Count(h => h.Encounter == Hall.Encounter)}. Для правки только в этом зале создайте копию.",
        Inspector.Reward => $"Награда «{Exit.Reward}» · выходов с ней {Source.Halls.Sum(h => h.Exits.Count(e => e.Reward == Exit.Reward))}. Для правки только на этом выходе создайте копию.",
        Inspector.Exit => Exit.Description,
        Inspector.Hall => Hall.Description,
        Inspector.Talents when EditingGroups => "Таланты можно переносить между группами. Удалить можно только пустую группу.",
        Inspector.Talents => "За выход из зала отряд платит общими очками. Каждый выживший получает свойство таланта.",
        _ => "Чтобы удалить встречу или награду, сначала замените её во всех залах."
    };

    private InspectorRow Text(string label, string value, Func<string, string?> submit, string hint = "До 36 знаков.") =>
        new(label, value, () => { Error = null; Prompt = new(label, value, hint, submit); });

    private InspectorRow Description(string text, Func<string, string?> submit) =>
        Text("Описание", text, submit, "До 120 знаков.") with { Help = text };

    private InspectorRow Number(string label, int value, int min, int max, Func<int, string?> submit) =>
        Text(label, value.ToString(), s => int.TryParse(s, out int n) && n >= min && n <= max
            ? submit(n) : $"Укажите целое число от {min} до {max}.", $"От {min} до {max}.") with
        {
            Adjust = d => Apply(submit((int)Math.Clamp((long)value + d, min, max)))
        };

    private InspectorRow Choice(string label, DraftOption[] values, int index, Action<int> select)
    {
        void Pick()
        {
            Error = null;
            Picker = new(label, values, select);
            Highlight = index;
        }
        return new(label, values[index].Label, Pick, d => select(Wrap(index + d, values.Length)));
    }

    private InspectorRow[] Fields() => Tab switch
    {
        Inspector.Hall => HallFields(),
        Inspector.Exit => ExitFields(),
        Inspector.Enemies => EnemyFields(),
        Inspector.Reward => RewardFields(),
        Inspector.Talents => EditingGroups ? GroupFields() : TalentFields(),
        _ => PackFields()
    };

    private string? Set(HallSource value) => _editor.SetHall(HallIndex, value);
    private string? Set(ExitSource value) => _editor.SetExit(HallIndex, ExitIndex, value);
    private string? Set(EncounterSource value) => _editor.SetEncounter(Roster, value);
    private string? Set(RewardSource value) => _editor.SetReward(Prize, value);
    private string? Set(EnemySource value) => _editor.SetEnemy(Roster, EnemyIndex, value);

    private InspectorRow[] HallFields()
    {
        var regions = WorkshopCatalog.Regions.OrderBy(p => p.Value).ToArray();
        return [
            Text("Название", Hall.Name, s => Set(Hall with { Name = s })),
            Description(Hall.Description, s => Set(Hall with { Description = s })),
            Text("Знак", Hall.Symbol, s => Set(Hall with { Symbol = s }), SymbolRule),
            Text("Код зала", Hall.Id, s => Set(Hall with { Id = s }), IdRule),
            Choice("Регион", [.. regions.Select(p => new DraftOption(Dungeon.Region(p.Value), p.Key))],
                Array.FindIndex(regions, p => p.Key == Hall.Region), i => Apply(Set(Hall with { Region = regions[i].Key }))),
            new("Условия", Hall.Hazards.Length == 0 ? "Без условий" :
                string.Join(", ", Hall.Hazards.Select(id => Dungeon.Describe(WorkshopCatalog.Hazards[id]).Name)), Conditions),
            new("Вход", Source.Start == Hall.Id ? "Здесь начинается путь" : "Сделать входом", () =>
                Apply(_editor.SetPack(Source.Id, Source.Name, Hall.Id))),
            new("Добавить зал", "За выходом «" + Exit.Name + "»", AddHall),
            new("Удалить зал", Hall.Name, RemoveHall)
        ];
    }

    private void Conditions()
    {
        var all = WorkshopCatalog.Hazards.OrderBy(p => p.Value).ToArray();
        Highlight = 0;
        Error = null;
        Picker = new("Условия · включить или снять", [.. all.Select(p =>
        {
            var rule = Dungeon.Describe(p.Value);
            return new DraftOption((Hall.Hazards.Contains(p.Key) ? "✓  " : "") + rule.Name, rule.Effect);
        })], i =>
        {
            var key = all[i].Key;
            string[] next = Hall.Hazards.Contains(key) ? [.. Hall.Hazards.Where(h => h != key)] : [.. Hall.Hazards, key];
            Apply(Set(Hall with { Hazards = next }));
        });
    }

    private static DraftOption EncounterOption(EncounterSource encounter)
    {
        var enemies = encounter.Enemies.Select(e => Bestiary.Get(WorkshopCatalog.Enemies[e.Kind]).Name);
        return new(WorkshopText.Title(encounter.Name, encounter.Symbol), $"{encounter.Id} · {string.Join(", ", enemies)}",
            Description: encounter.Description);
    }

    private InspectorRow[] EnemyFields()
    {
        var enemy = Encounter.Enemies[EnemyIndex];
        var kinds = WorkshopCatalog.Enemies.OrderBy(p => p.Value).ToArray();
        static DraftOption Foe(EnemySource enemy)
        {
            var kind = WorkshopCatalog.Enemies[enemy.Kind];
            return new(Bestiary.Get(kind).Name, $"Жизнь {enemy.Life}   ·   Сила {enemy.Strength}", kind);
        }
        return [
            Choice("Встреча", [.. Source.Encounters.Select(EncounterOption)], Roster,
                i => Apply(Set(Hall with { Encounter = Source.Encounters[i].Id }))),
            new("Создать копию", "Только для этого зала", () => Apply(_editor.AddEncounter(HallIndex))),
            Text("Название", Encounter.Name, s => Set(Encounter with { Name = s })),
            Description(Encounter.Description, s => Set(Encounter with { Description = s })),
            Text("Знак", Encounter.Symbol, s => Set(Encounter with { Symbol = s }), SymbolRule),
            Text("Код встречи", Hall.Encounter, s => Set(Encounter with { Id = s }), IdRule),
            Choice($"Враг {EnemyIndex + 1}/{Encounter.Enemies.Length}", [.. Encounter.Enemies.Select(Foe)],
                EnemyIndex, i => { EnemyIndex = i; Refresh(); }),
            Choice("Вид", [.. kinds.Select(p => new DraftOption(Bestiary.Get(p.Value).Name, p.Key, p.Value))],
                Array.FindIndex(kinds, p => p.Key == enemy.Kind), i => Apply(Set(enemy with { Kind = kinds[i].Key }))),
            Number("Жизнь", enemy.Life, 1, 5000, n => Set(enemy with { Life = n })),
            Number("Сила", enemy.Strength, 1, 200, n => Set(enemy with { Strength = n })),
            new("Добавить врага", "В конец отряда", () =>
            {
                if (Apply(_editor.AddEnemy(Roster))) SelectEnemy(Encounter.Enemies.Length - 1);
            }),
            new("Удалить врага", Foe(enemy).Label, () => Ask($"Убрать «{Foe(enemy).Label}» из встречи?",
                () => Apply(_editor.RemoveEnemy(Roster, EnemyIndex))))
        ];
    }

    private InspectorRow Door() => Choice($"Выход {ExitIndex + 1}/{Hall.Exits.Length}",
        [.. Hall.Exits.Select(e => new DraftOption(e.Name, e.Description))], ExitIndex,
        i => { ExitIndex = i; Refresh(); });

    private static DraftOption RewardOption(RewardSource r) =>
        new(WorkshopText.Title(r.Name, r.Symbol), $"{r.Id} · {PrizeText(r)}", Description: r.Description);

    private InspectorRow Payout() => Choice("Награда", [.. Source.Rewards.Select(RewardOption)],
        Prize, i => Apply(Set(Exit with { Reward = Source.Rewards[i].Id })));

    public static string PrizeText(RewardSource r) =>
        WorkshopText.Prize(new(r.Gold, r.Experience, r.Shards, r.HealPercent, []));

    public RewardSource PrizeAt(ExitSource exit) => Source.Rewards.Single(r => r.Id == exit.Reward);
    public HallSource? Destination(ExitSource exit) => Source.Halls.FirstOrDefault(h => h.Id == exit.Target);

    private InspectorRow[] ExitFields() =>
    [
        Door(),
        Text("Название", Exit.Name, s => Set(Exit with { Name = s })),
        Description(Exit.Description, s => Set(Exit with { Description = s })),
        Text("Знак", Exit.Symbol, s => Set(Exit with { Symbol = s }), SymbolRule),
        Text("Код выхода", Exit.Id, s => Set(Exit with { Id = s }), IdRule),
        new("Цель", Destination(Exit)?.Name ?? "Конец пути", () => OpenGraph(true)),
        Payout(),
        AssignExitTalent(),
        new("Добавить выход", "Новый путь", AddExit),
        new("Удалить выход", Exit.Name, () => Ask($"Удалить выход «{Exit.Name}»?",
            () => Apply(_editor.RemoveExit(HallIndex, ExitIndex))))
    ];

    private InspectorRow[] RewardFields()
    {
        var prize = Source.Rewards[Prize];
        return [
            Door(),
            Payout(),
            new("Создать копию", "Только для этого выхода", () => Apply(_editor.AddReward(HallIndex, ExitIndex))),
            Text("Название", prize.Name, s => Set(prize with { Name = s })),
            Description(prize.Description, s => Set(prize with { Description = s })),
            Text("Знак", prize.Symbol, s => Set(prize with { Symbol = s }), SymbolRule),
            Text("Код награды", Exit.Reward, s => Set(prize with { Id = s }), IdRule),
            Number("Золото", prize.Gold, 0, 500, n => Set(prize with { Gold = n })),
            Number("Опыт", prize.Experience, 0, 500, n => Set(prize with { Experience = n })),
            Number("Осколки", prize.Shards, 0, 50, n => Set(prize with { Shards = n })),
            Number("Лечение, %", prize.HealPercent, 0, 100, n => Set(prize with { HealPercent = n }))
        ];
    }

    private InspectorRow[] PackFields() =>
    [
        Text("Название", Source.Name, s => _editor.SetPack(Source.Id, s, Source.Start)),
        Text("Код набора", Source.Id, s => _editor.SetPack(s, Source.Name, Source.Start), IdRule),
        Choice("Вход", [.. Source.Halls.Select(h => new DraftOption(h.Name, h.Id))],
            Array.FindIndex(Source.Halls, h => h.Id == Source.Start),
            i => Apply(_editor.SetPack(Source.Id, Source.Name, Source.Halls[i].Id))),
        Number("Сид пробы", Seed, int.MinValue, int.MaxValue, n => { _session.Seed = n; return null; }),
        new("Удалить встречу", "Выбрать свободную", () => Unused(true)),
        new("Удалить награду", "Выбрать свободную", () => Unused(false)),
        new("Перечитать файл", "F5", Reload),
        new("Записать копию", "Ctrl+Shift+S", () => Save(true))
    ];

    private void Unused(bool encounters)
    {
        var free = encounters
            ? Enumerable.Range(0, Source.Encounters.Length)
                .Where(i => !Source.Halls.Any(h => h.Encounter == Source.Encounters[i].Id)).ToArray()
            : Enumerable.Range(0, Source.Rewards.Length)
                .Where(i => !Source.Halls.Any(h => h.Exits.Any(e => e.Reward == Source.Rewards[i].Id))).ToArray();
        if (free.Length == 0) { Report(encounters ? "Все встречи назначены залам." : "Все награды назначены выходам."); return; }
        Error = null;
        Highlight = 0;
        var choices = free.Select(i => encounters
            ? EncounterOption(Source.Encounters[i])
            : RewardOption(Source.Rewards[i])).ToArray();
        Picker = new(encounters ? "Удалить встречу" : "Удалить награду", choices, i =>
        {
            int index = free[i];
            string id = encounters ? Source.Encounters[index].Id : Source.Rewards[index].Id;
            Ask($"Удалить «{choices[i].Label}» ({id})?", () => Apply(encounters
                ? _editor.RemoveEncounter(index)
                : _editor.RemoveReward(index)));
        });
    }
}
