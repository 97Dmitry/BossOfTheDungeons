using System.Collections.Immutable;
using BossOfTheDungeons.Domain.Workshop;
using static BossOfTheDungeons.Application.Workshop.WorkshopCatalog;

namespace BossOfTheDungeons.Application.Workshop;

public static class WorkshopCompiler
{
    public static HallPack Compile(WorkshopSource source, string checksum) => Compile(source, checksum, true);

    // Connecting a new node or moving the entrance may temporarily break reachability.
    // Such drafts are valid in the inspector but cannot be played or saved.
    internal static void CheckFields(WorkshopSource source) => Compile(source, "", false);

    private static HallPack Compile(WorkshopSource source, string checksum, bool requirePaths)
    {
        if (source.Schema != Schema)
            throw new InvalidDataException($"Неизвестная схема {source.Schema}. Нужна схема {Schema}.");
        Identifier(source.Id, "Набор");
        Text(source.Name, 36, "Название набора");
        Identifier(source.Start, "Вход");

        var halls = Index(source.Halls, h => h.Id, "Залы", MaxHalls);
        var encounters = Index(source.Encounters, e => e.Id, "Встречи", MaxHalls)
            .ToDictionary(p => p.Key, p => Encounter(p.Value));
        var rewards = Index(source.Rewards, r => r.Id, "Награды", MaxTransitions)
            .ToDictionary(p => p.Key, p => Reward(p.Value));
        if (!halls.ContainsKey(source.Start))
            throw new InvalidDataException($"Стартовый зал «{source.Start}» не найден.");

        int edges = 0;
        var compiled = ImmutableArray.CreateBuilder<Hall>(halls.Count);
        foreach (var hall in source.Halls)
        {
            string at = $"Зал «{hall.Id}»";
            Label(hall.Name, hall.Description, hall.Symbol, at);
            int depth = Resolve(Regions, hall.Region, at, "регион");
            var roster = Resolve(encounters, hall.Encounter, at, "встреча");
            if (hall.Hazards is not { Length: <= 3 })
                throw new InvalidDataException($"{at} допускает до трёх условий.");
            var conditions = hall.Hazards.Select(id => Resolve(Hazards, id, at, "условие")).ToImmutableArray();
            if (conditions.Distinct().Count() != conditions.Length)
                throw new InvalidDataException($"{at} содержит повторяющееся условие.");

            Index(hall.Exits, e => e.Id, $"{at}, выходы", MaxExits);
            edges += hall.Exits.Length;
            if (edges > MaxTransitions)
                throw new InvalidDataException($"Превышен предел переходов ({MaxTransitions}).");

            var exits = ImmutableArray.CreateBuilder<Passage>(hall.Exits.Length);
            foreach (var exit in hall.Exits)
            {
                string origin = $"{at}, выход «{exit.Id}»";
                Label(exit.Name, exit.Description, exit.Symbol, origin);
                if (exit.Target != null) Resolve(halls, exit.Target, origin, "цель");
                var reward = Resolve(rewards, exit.Reward, origin, "награда");
                exits.Add(new(exit.Id, exit.Name, exit.Description, exit.Symbol, exit.Target, reward));
            }
            compiled.Add(new(hall.Id, hall.Name, hall.Description, hall.Symbol,
                depth, conditions, roster, exits.MoveToImmutable()));
        }
        if (requirePaths) CheckPaths(halls, source.Start);
        return new HallPack(source.Id, source.Name, checksum, source.Start, compiled.MoveToImmutable());
    }

    private static Dictionary<string, T> Index<T>(T[] items, Func<T, string> key, string section, int limit)
    {
        if (items == null || items.Length < 1 || items.Length > limit)
            throw new InvalidDataException($"{section}. Ожидается от 1 до {limit} объектов.");
        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == null) throw new InvalidDataException($"{section}. Пустой объект №{i + 1}.");
            string id = key(items[i]);
            Identifier(id, $"{section}, объект №{i + 1}");
            if (!result.TryAdd(id, items[i]))
                throw new InvalidDataException($"{section}. Повтор идентификатора «{id}».");
        }
        return result;
    }

    private static ImmutableArray<Opponent> Encounter(EncounterSource encounter)
    {
        string at = $"Встреча «{encounter.Id}»";
        if (encounter.Enemies is not { Length: >= 1 and <= 3 })
            throw new InvalidDataException($"{at} требует от одного до трёх противников.");
        var opponents = ImmutableArray.CreateBuilder<Opponent>(encounter.Enemies.Length);
        foreach (var enemy in encounter.Enemies)
        {
            if (enemy is not { Life: >= 1 and <= 5000, Strength: >= 1 and <= 200 })
                throw new InvalidDataException($"{at}. Укажите жизнь от 1 до 5000 и силу от 1 до 200.");
            opponents.Add(new(Resolve(Enemies, enemy.Kind, at, "противник"), enemy.Life, enemy.Strength));
        }
        return opponents.MoveToImmutable();
    }

    private static Rewards Reward(RewardSource value)
    {
        if (value is not { Gold: >= 0 and <= 500, Experience: >= 0 and <= 500, Shards: >= 0 and <= 50, HealPercent: >= 0 and <= 100 }
            || value.Gold + value.Experience + value.Shards + value.HealPercent == 0)
            throw new InvalidDataException($"Награда «{value.Id}» пуста или выходит за допустимые пределы.");
        return new(value.Gold, value.Experience, value.Shards, value.HealPercent, []);
    }

    private static void CheckPaths(Dictionary<string, HallSource> halls, string start)
    {
        // Every hall has an exit and every edge pays a prize. A reachable cycle
        // therefore permits farming, while an acyclic route must terminate.
        HashSet<string> visiting = [], done = [];
        void Visit(string id)
        {
            if (done.Contains(id)) return;
            visiting.Add(id);
            foreach (var exit in halls[id].Exits)
            {
                if (exit.Target is not { } target) continue;
                if (visiting.Contains(target))
                    throw new InvalidDataException($"Зал «{id}», выход «{exit.Id}». Цикл через «{target}» позволяет получать награду повторно.");
                Visit(target);
            }
            visiting.Remove(id);
            done.Add(id);
        }
        Visit(start);
        foreach (string id in halls.Keys)
            if (!done.Contains(id))
                throw new InvalidDataException($"Зал «{id}» недостижим от входа «{start}».");
    }

    private static T Resolve<T>(IReadOnlyDictionary<string, T> catalog, string id, string origin, string field)
    {
        Identifier(id, $"{origin}, поле «{field}»");
        if (!catalog.TryGetValue(id, out var item))
            throw new InvalidDataException($"{origin}. Нет объекта «{id}» в поле «{field}».");
        return item;
    }

    private static void Identifier(string id, string origin)
    {
        if (id is not { Length: >= 1 and <= 32 } || !char.IsAsciiLetterLower(id[0]) ||
            id.Any(c => !char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c) && c != '-'))
            throw new InvalidDataException($"{origin}. Нужен идентификатор до 32 знаков из a–z, цифр и дефиса, начиная с буквы.");
    }

    private static void Label(string name, string description, string symbol, string origin)
    {
        Text(name, 36, $"{origin}, название");
        Text(description, 120, $"{origin}, описание");
        if (symbol is not { Length: 1 } || symbol[0] is < '!' or > '~')
            throw new InvalidDataException($"{origin}. Нужен один печатный знак ASCII без пробела.");
    }

    private static void Text(string text, int max, string origin)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > max ||
            text.Any(c => !char.IsLetterOrDigit(c) && !char.IsPunctuation(c) && !char.IsSymbol(c) && c != ' '))
            throw new InvalidDataException($"{origin}. Нужен текст от 1 до {max} знаков без управляющих символов.");
    }
}
