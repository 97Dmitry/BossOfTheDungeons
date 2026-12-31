using System.Globalization;
using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Enemies;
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
                Catalog();
                return 0;
            }
            if (args.Length < 2 || !PathArgument(args[1])) return Usage();
            switch (args)
            {
                case ["--new-mod", var path]:
                    ModFile.CreateExample(path);
                    Console.WriteLine("Набор создан. Измените файл и откройте его с --mod.");
                    return 0;
                case ["--check-mod", var path]:
                    Describe(ModFile.Read(path));
                    return 0;
                case ["--check-mod", var path, "--replay", var journal] when PathArgument(journal):
                    var run = WorkshopRecording.Replay(journal, ModFile.Read(path));
                    Console.WriteLine($"Повтор выполнен. Сид {run.Seed} · зал «{run.Current.Name}» · решений {run.Journal.Steps.Length}.");
                    Console.WriteLine(!run.Finished ? "Попытка продолжается." :
                        run.Battle.Won ? "Маршрут пройден." : "Герой пал.");
                    if (run.LastReward != null) Console.WriteLine("Последняя награда · " + WorkshopText.Prize(run.LastReward));
                    return 0;
                case ["--mod", var path, ..]:
                    return Open(path, args[2..]);
                default: return Usage();
            }
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine("Мастерская. " + ConsoleGame.SafeText(error.Message));
            return 1;
        }
    }

    private static int Open(string path, string[] args)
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
                case "--record" when output == null && i + 1 < args.Length && PathArgument(args[i + 1]):
                    output = args[++i];
                    break;
                case "--plain": plain = true; break;
                case "--ascii": ascii = true; break;
                case "--still": still = true; break;
                default: return Usage();
            }
        }
        if (File.Exists(output) || Directory.Exists(output))
            throw new IOException("Для записи попытки укажите новое имя файла.");
        var session = new WorkshopSession(() => ModFile.Read(path), seed ?? 37);
        WorkshopScreen.Open(session, plain, ascii, still);
        if (output != null)
        {
            if (session.Recording is { } journal)
            {
                WorkshopRecording.Write(output, journal);
                Console.WriteLine("Журнал завершённой попытки записан.");
            }
            else Console.WriteLine("Нет завершённой попытки для записи.");
        }
        return 0;
    }

    private static void Catalog()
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
    }

    private static void Describe(HallPack pack)
    {
        Console.WriteLine($"Набор «{pack.Name}» ({pack.Id}) проверен. Схема {pack.Schema} · залов {pack.Halls.Length} · вход {pack.Start.Id}.");
        Console.WriteLine($"SHA-256 {pack.Checksum}");
        foreach (var hall in pack.Halls)
        {
            Console.WriteLine($"[{hall.Symbol}] {hall.Id} · {hall.Name} · {Dungeon.Region(hall.Depth)}");
            Console.WriteLine($"  {WorkshopText.Opponents(hall)} · {WorkshopText.Dangers(hall)}");
            foreach (var exit in hall.Exits)
                Console.WriteLine($"  [{exit.Symbol}] {exit.Id} · {exit.Name} → {exit.Target ?? "конец"} · {WorkshopText.Prize(exit.Reward)}");
        }
    }

    private static bool PathArgument(string path) => !string.IsNullOrWhiteSpace(path) && !path.StartsWith("--", StringComparison.Ordinal);

    private static int Usage()
    {
        Console.Error.WriteLine("Проверьте параметры мастерской. Список команд доступен по --help.");
        return 2;
    }
}
