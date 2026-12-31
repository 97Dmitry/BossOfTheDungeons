using System.Globalization;
using BossOfTheDungeons.Presentation.Campaigns;

namespace BossOfTheDungeons.Cli;

internal static class BattleRecordingCommand
{
    public const string Contents = "В запись входят сид и решения с начала похода по выбранный бой включительно, " +
        "в том числе ответы у ворот. Имена игроков и Хроника в файл не попадают.";

    public static int Run(string[] args)
    {
        if (args.Length < 2 || !IsPath(args[1])) return Usage();
        try
        {
            if (args[0] == "--export-battle")
            {
                if (args.Length is not (3 or 4) || !IsPath(args[2])) return Usage();
                int? number = null;
                if (args.Length == 4)
                {
                    if (!int.TryParse(args[3], NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value < 1)
                        return Usage();
                    number = value;
                }

                Console.WriteLine(Contents);
                var recording = BattleRecordingFile.Export(args[1], args[2], number);
                Console.WriteLine($"Бой №{recording.Number} записан в «{ConsoleGame.SafeText(args[2])}».");
                if (!recording.Complete) Console.WriteLine("Бой ещё не завершён. В записи есть только сыгранные ходы.");
                return 0;
            }

            bool plain = false, ascii = false, still = false;
            foreach (var option in args.AsSpan(2))
            {
                switch (option)
                {
                    case "--plain" when !plain: plain = true; break;
                    case "--ascii" when !ascii: ascii = true; break;
                    case "--still" when !still: still = true; break;
                    default: return Usage();
                }
            }
            ConsoleGame.Watch(BattleRecordingFile.Read(args[1]), plain, ascii, still);
            return 0;
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine("Запись боя. " + ConsoleGame.SafeText(error.Message));
            return 1;
        }
    }

    private static bool IsPath(string path) => !string.IsNullOrWhiteSpace(path) && !path.StartsWith("--", StringComparison.Ordinal);

    private static int Usage()
    {
        Console.Error.WriteLine("Проверьте параметры записи боя. Список команд доступен по --help.");
        return 2;
    }
}
