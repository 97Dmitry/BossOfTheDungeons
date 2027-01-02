using System.Collections.Immutable;
using BossOfTheDungeons.Domain.Workshop;
using static BossOfTheDungeons.Application.Workshop.WorkshopCatalog;

namespace BossOfTheDungeons.Application.Workshop;

public static partial class WorkshopCompiler
{
    public static HallPack Compile(WorkshopSource source, string checksum) => Compile(source, checksum, true);

    // Connecting a new node or moving the entrance may temporarily break reachability.
    // Such drafts are valid in the inspector but cannot be played or saved.
    internal static void CheckFields(WorkshopSource source) => Compile(source, "", false);

    private static HallPack Compile(WorkshopSource source, string checksum, bool requirePaths)
    {
        if (source.Schema != Schema)
            throw new InvalidDataException($"У набора схема {source.Schema}. Игра читает схему {Schema}.");
        ValidateIdentifier(source.Id, "Набор");
        ValidateText(source.Name, 36, "Название набора");
        ValidateIdentifier(source.Start, "Вход");

        var halls = Index(source.Halls, h => h.Id, "Залы", MaxHalls);
        var encounters = Index(source.Encounters, e => e.Id, "Встречи", MaxHalls)
            .ToDictionary(p => p.Key, p => Encounter(p.Value));
        var rewards = Index(source.Rewards, r => r.Id, "Награды", MaxTransitions)
            .ToDictionary(p => p.Key, p => Reward(p.Value));
        if (!halls.ContainsKey(source.Start))
            throw new InvalidDataException($"Стартовый зал «{source.Start}» не найден.");

        var talents = CompileTalents(source.Tree, requirePaths);
        int transitionCount = 0;
        var compiled = ImmutableArray.CreateBuilder<Hall>(halls.Count);
        foreach (var hall in source.Halls)
        {
            string context = $"Зал «{hall.Id}»";
            ValidateLabel(hall.Name, hall.Description, hall.Symbol, context);
            int depth = Resolve(Regions, hall.Region, context, "регион");
            var roster = Resolve(encounters, hall.Encounter, context, "встреча");
            if (hall.Hazards is not { Length: <= 3 })
                throw new InvalidDataException($"{context}. Укажите не более трёх условий.");
            var conditions = hall.Hazards.Select(id => Resolve(Hazards, id, context, "условие")).ToImmutableArray();
            if (conditions.Distinct().Count() != conditions.Length)
                throw new InvalidDataException($"{context}. Уберите повторяющееся условие.");

            Index(hall.Exits, e => e.Id, $"{context}, выходы", MaxExits);
            transitionCount += hall.Exits.Length;
            if (transitionCount > MaxTransitions)
                throw new InvalidDataException($"В наборе больше {MaxTransitions} переходов. Уберите лишние выходы.");

            var exits = ImmutableArray.CreateBuilder<Passage>(hall.Exits.Length);
            foreach (var exit in hall.Exits)
            {
                string origin = $"{context}, выход «{exit.Id}»";
                ValidateLabel(exit.Name, exit.Description, exit.Symbol, origin);
                if (exit.Target != null) Resolve(halls, exit.Target, origin, "цель");
                var reward = Resolve(rewards, exit.Reward, origin, "награда");
                var talent = exit.Talent == null ? null : Resolve(talents, exit.Talent, origin, "талант");
                exits.Add(new(exit.Id, exit.Name, exit.Description, exit.Symbol, exit.Target, reward.Prize, reward.Info, talent));
            }
            compiled.Add(new(hall.Id, hall.Name, hall.Description, hall.Symbol,
                depth, conditions, roster.Enemies, exits.MoveToImmutable(), roster.Info));
        }
        if (requirePaths) ValidateRoutes(halls, source.Start);
        var pack = new HallPack(source.Id, source.Name, checksum, source.Start, compiled.MoveToImmutable(),
            source.Tree.Budget, [.. talents.Values]);
        if (requirePaths && talents.Count != 0) ValidatePurchases(pack);
        return pack;
    }

    private static Dictionary<string, T> Index<T>(T[] items, Func<T, string> key, string section, int limit, int min = 1)
    {
        if (items == null || items.Length < min || items.Length > limit)
            throw new InvalidDataException($"{section}. Укажите от {min} до {limit} объектов.");
        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == null) throw new InvalidDataException($"{section}. Пустой объект №{i + 1}.");
            string id = key(items[i]);
            ValidateIdentifier(id, $"{section}, объект №{i + 1}");
            if (!result.TryAdd(id, items[i]))
                throw new InvalidDataException($"{section}. Повтор идентификатора «{id}».");
        }
        return result;
    }

    private static (ImmutableArray<Opponent> Enemies, WorkshopLabel Info) Encounter(EncounterSource encounter)
    {
        string context = $"Встреча «{encounter.Id}»";
        ValidateLabel(encounter.Name, encounter.Description, encounter.Symbol, context);
        if (encounter.Enemies is not { Length: >= 1 and <= 3 })
            throw new InvalidDataException($"{context}. Выберите от одного до трёх противников.");
        var opponents = ImmutableArray.CreateBuilder<Opponent>(encounter.Enemies.Length);
        foreach (var enemy in encounter.Enemies)
        {
            if (enemy is not { Life: >= 1 and <= 5000, Strength: >= 1 and <= 200 })
                throw new InvalidDataException($"{context}. Задайте противнику жизнь от 1 до 5000 и силу от 1 до 200.");
            opponents.Add(new(Resolve(Enemies, enemy.Kind, context, "противник"), enemy.Life, enemy.Strength));
        }
        return (opponents.MoveToImmutable(), new(encounter.Name, encounter.Description, encounter.Symbol));
    }

    private static (Rewards Prize, WorkshopLabel Info) Reward(RewardSource value)
    {
        string context = $"Награда «{value.Id}»";
        ValidateLabel(value.Name, value.Description, value.Symbol, context);
        if (value is not { Gold: >= 0 and <= 500, Experience: >= 0 and <= 500, Shards: >= 0 and <= 50, HealPercent: >= 0 and <= 100 }
            || value.Gold + value.Experience + value.Shards + value.HealPercent == 0)
            throw new InvalidDataException($"{context} пуста или выходит за допустимые пределы.");
        return (new(value.Gold, value.Experience, value.Shards, value.HealPercent, []),
            new(value.Name, value.Description, value.Symbol));
    }

    private static void ValidateRoutes(Dictionary<string, HallSource> halls, string start)
    {
        // Every hall has an exit and every edge pays a prize. A reachable cycle
        // therefore permits farming, while an acyclic route must terminate.
        HashSet<string> currentPath = [], visited = [];
        void Visit(string id)
        {
            if (visited.Contains(id)) return;
            currentPath.Add(id);
            foreach (var exit in halls[id].Exits)
            {
                if (exit.Target is not { } target) continue;
                if (currentPath.Contains(target))
                    throw new InvalidDataException($"Зал «{id}», выход «{exit.Id}». Цикл через «{target}» позволяет получать награду повторно.");
                Visit(target);
            }
            currentPath.Remove(id);
            visited.Add(id);
        }
        Visit(start);
        foreach (string id in halls.Keys)
            if (!visited.Contains(id))
                throw new InvalidDataException($"Зал «{id}» недостижим от входа «{start}».");
    }

    private static T Resolve<T>(IReadOnlyDictionary<string, T> catalog, string id, string origin, string field)
    {
        ValidateIdentifier(id, $"{origin}, поле «{field}»");
        if (!catalog.TryGetValue(id, out var item))
            throw new InvalidDataException($"{origin}. Поле «{field}» ссылается на отсутствующий объект «{id}».");
        return item;
    }

    private static void ValidateIdentifier(string id, string origin)
    {
        if (id is not { Length: >= 1 and <= 32 } || !char.IsAsciiLetterLower(id[0]) ||
            id.Any(c => !char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c) && c != '-'))
            throw new InvalidDataException($"{origin}. Начните идентификатор с буквы a–z. Допустимо до 32 знаков, включая буквы a–z, цифры и дефис.");
    }

    private static void ValidateLabel(string name, string description, string symbol, string origin)
    {
        ValidateText(name, 36, $"{origin}, название");
        ValidateText(description, 120, $"{origin}, описание");
        if (symbol is not { Length: 1 } || symbol[0] is < '!' or > '~')
            throw new InvalidDataException($"{origin}. Нужен один печатный знак ASCII без пробела.");
    }

    private static void ValidateText(string text, int max, string origin)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > max ||
            text.Any(c => !char.IsLetterOrDigit(c) && !char.IsPunctuation(c) && !char.IsSymbol(c) && c != ' '))
            throw new InvalidDataException($"{origin}. Введите от 1 до {max} знаков без управляющих символов.");
    }
}
