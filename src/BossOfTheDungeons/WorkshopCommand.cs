using System.Globalization;
using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Cli.Multiplayer;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Infrastructure.Workshop;
using BossOfTheDungeons.Presentation.Campaigns;
using BossOfTheDungeons.Presentation.Workshop;

namespace BossOfTheDungeons.Cli;

internal static class WorkshopCommand
{
    public static int Run(string[] args)
    {
        try
        {
            if (args is ["--mod-catalog"])
            {
                PrintCatalog();
                return 0;
            }
            if (args.Length < 2 || !IsFileArgument(args[1])) return Usage();
            switch (args)
            {
                case ["--new-mod", var path]:
                    ModFile.CreateExample(path);
                    Console.WriteLine("Набор создан. Откройте его с --edit для правки или с --mod для игры.");
                    return 0;
                case ["--check-mod", var path]:
                    PrintRoute(ModFile.Read(path));
                    return 0;
                case ["--check-mod", var path, "--replay", var journal] when IsFileArgument(journal):
                    var run = WorkshopRecording.Replay(journal, ModFile.Read(path));
                    Console.WriteLine($"Повтор выполнен. Сид {run.Seed} · зал «{run.Current.Name}» · решений {run.Journal.Steps.Length}.");
                    Console.WriteLine(!run.Finished ? "Попытка продолжается." :
                        run.Battle.Won ? "Маршрут пройден." : "Герой пал.");
                    if (run.LastReward is { } prize && run.LastRewardInfo is { } info)
                        Console.WriteLine($"Последняя награда · {WorkshopText.Title(info)} · {WorkshopText.Prize(prize)}");
                    return 0;
                case ["--mod" or "--edit", var path, ..]:
                    return Open(path, args[2..], args[0] == "--edit");
                default: return Usage();
            }
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine("Мастерская. " + ConsoleGame.SafeText(error.Message));
            return 1;
        }
    }

    public static int FromMenu(int? seed, bool ascii, bool plain, bool still)
    {
        Console.WriteLine("Мастерская залов\n1. Создать или изменить\n2. Испытать маршрут\n3. Собрать отряд\n4. Войти по приглашению\n0. Выйти");
        var choice = Console.ReadLine()?.Trim();
        if (choice is not ("1" or "2" or "3" or "4")) return 0;
        Console.WriteLine(choice == "1" ? "Укажите путь к набору или имя нового файла с расширением .json." : "Укажите путь к файлу набора.");
        var path = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(path)) return 0;
        if (choice is "3" or "4")
            return NetworkGame.Workshop(choice == "3", ModFile.Read(path), seed, ascii, plain, still).GetAwaiter().GetResult();
        var session = choice == "1" ? ModFile.Edit(path, seed ?? 37) : ModFile.Open(path, seed ?? 37);
        WorkshopScreen.Open(session, plain, ascii, still, choice == "1");
        return 0;
    }

    private static int Open(string path, string[] args, bool edit)
    {
        int? seed = null;
        string? output = null;
        bool plain = false, ascii = false, still = false;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--seed" when seed == null && i + 1 < args.Length &&
                    int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out int number):
                    seed = number;
                    i++;
                    break;
                case "--record" when output == null && i + 1 < args.Length && IsFileArgument(args[i + 1]):
                    output = args[++i];
                    break;
                case "--plain": plain = true; break;
                case "--ascii": ascii = true; break;
                case "--still": still = true; break;
                default: return Usage();
            }
        }
        if (File.Exists(output) || Directory.Exists(output))
            throw new IOException("Этот путь уже занят. Для записи попытки укажите новое имя файла.");
        var session = edit ? ModFile.Edit(path, seed ?? 37) : ModFile.Open(path, seed ?? 37);
        WorkshopScreen.Open(session, plain, ascii, still, edit);
        if (output != null)
        {
            if (session.Recording is { } journal)
            {
                WorkshopRecording.Write(output, journal);
                Console.WriteLine("Журнал завершённой попытки записан.");
            }
            else Console.WriteLine("Чтобы записать решения, завершите попытку на сохранённой версии набора.");
        }
        return 0;
    }

    private static void PrintCatalog()
    {
        Console.WriteLine($"Регионы · схема {WorkshopCatalog.Schema}");
        foreach (var (id, depth) in WorkshopCatalog.Regions.OrderBy(p => p.Value))
            Console.WriteLine($"  {id,-12} {Dungeon.Region(depth)}");
        Console.WriteLine("Условия");
        foreach (var (id, condition) in WorkshopCatalog.Hazards.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var rule = Dungeon.Describe(condition);
            Console.WriteLine($"  {id,-12} {rule.Name} · {rule.Effect}");
        }
        Console.WriteLine("Противники");
        foreach (var (id, kind) in WorkshopCatalog.Enemies.OrderBy(p => p.Key, StringComparer.Ordinal))
            Console.WriteLine($"  {id,-12} {Bestiary.Get(kind).Name}");
        Console.WriteLine("Эффекты талантов");
        foreach (var branch in Talents.Branches)
        {
            Console.WriteLine($"  {branch.Name}");
            foreach (var talent in branch.Nodes)
            {
                var node = Talents.Describe(talent);
                Console.WriteLine($"    {WorkshopCatalog.EffectId(talent)} · {node.Name} · {node.Effect}");
            }
        }
    }

    private static void PrintRoute(HallPack pack)
    {
        Console.WriteLine($"Набор «{pack.Name}» ({pack.Id}) проверен. Схема {pack.Schema} · залов {pack.Halls.Length} · вход {pack.Start.Id}.");
        Console.WriteLine($"SHA-256 {pack.Checksum}");
        if (!pack.Talents.IsEmpty) Console.WriteLine($"Очки талантов · {pack.Budget}");
        foreach (var talent in pack.Talents)
        {
            Console.WriteLine($"  {talent.Id} · {WorkshopText.Offer(talent)}");
            Console.WriteLine($"    {WorkshopText.Effect(talent)}");
            Console.WriteLine($"    {WorkshopText.Requirements(talent)}");
        }
        foreach (var hall in pack.Halls)
        {
            Console.WriteLine($"[{hall.Symbol}] {hall.Id} · {hall.Name} · {Dungeon.Region(hall.Depth)}");
            Console.WriteLine($"  {WorkshopText.Title(hall.EncounterInfo)} · {WorkshopText.Opponents(hall)} · {WorkshopText.Dangers(hall)}");
            Console.WriteLine($"    {hall.EncounterInfo.Description}");
            foreach (var exit in hall.Exits)
            {
                Console.WriteLine($"  [{exit.Symbol}] {exit.Id} · {exit.Name} → {exit.Target ?? "конец"}");
                Console.WriteLine($"    {WorkshopText.Title(exit.RewardInfo)} · {WorkshopText.Prize(exit.Reward)}");
                Console.WriteLine($"    {exit.RewardInfo.Description}");
                if (exit.Talent is { } talent) Console.WriteLine($"    Талант · {talent.Id} · {WorkshopText.Offer(talent)}");
            }
        }
    }

    private static bool IsFileArgument(string path) => !string.IsNullOrWhiteSpace(path) && !path.StartsWith("--", StringComparison.Ordinal);

    private static int Usage()
    {
        Console.Error.WriteLine("Проверьте параметры мастерской. Список команд доступен по --help.");
        return 2;
    }
}
