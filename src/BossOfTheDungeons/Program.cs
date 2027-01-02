using System.Globalization;
using System.Text;
using BossOfTheDungeons.Cli.Multiplayer;
using BossOfTheDungeons.Infrastructure.Workshop;
using BossOfTheDungeons.Presentation.Campaigns;
using BossOfTheDungeons.Relay;

namespace BossOfTheDungeons.Cli;

internal static class Program
{
    private const string Usage = $"""
        Boss of the Dungeons · Собор безымянных
        dotnet run --project src/BossOfTheDungeons -- [параметры]

        Поход
          --seed N            выбрать сид для нового похода (целое 32-битное число)
          --save ФАЙЛ         хранить поход в файле SQLite (по умолчанию run.sqlite)
          --no-save           играть без загрузки и записи похода
          --review ФАЙЛ       разобрать бои без изменения сохранения
          --check-save ФАЙЛ   проверить базу SQLite, журнал решений и Хронику

        Последний бой
          --export-battle ФАЙЛ_ПОХОДА НОВЫЙ_ФАЙЛ.botd [НОМЕР]
                              записать бой по номеру с 1 или последний, если номер не указан
          --watch-battle ФАЙЛ.botd [--plain] [--ascii] [--still]
                              разобрать один бой без сохранения похода
          {BattleRecordingCommand.Contents}

        Отряд
          --host IP:ПОРТ --save ФАЙЛ   открыть комнату в локальной сети
          --host internet --save ФАЙЛ  открыть комнату через ретранслятор
          --host IP:ПОРТ|internet --practice ФАЙЛ.botd [--turn N]   переиграть бой отряда с хода N
          --players N         указать размер нового отряда от 2 до 4 героев
          --adr АДРЕС         войти по HTTPS-адресу из приглашения
          --recover ФАЙЛ      с --adr повторно запросить право стать хостом

        Мастерская залов
          --edit ФАЙЛ         открыть редактор или создать набор .json
          --new-mod ФАЙЛ      записать пример в новый файл
          --mod-catalog       показать регионы, условия, противников и эффекты талантов
          --mod ФАЙЛ [--seed N] [--record ЖУРНАЛ]
                              пройти маршрут и при желании записать решения
          --check-mod ФАЙЛ [--replay ЖУРНАЛ]
                              проверить набор или воспроизвести попытку
          --host IP:ПОРТ|internet --mod ФАЙЛ [--players N]
                              собрать отряд без сохранения кампании
          --adr АДРЕС --mod ФАЙЛ
                              присоединиться со своей копией набора

        Дозор
          --expedition АДРЕС --key-file ПУТЬ [--save ФАЙЛ] [--plain]
                              начать или продолжить ежедневный Дозор
          --standings АДРЕС [ГГГГ-ММ-ДД]
                              посмотреть рейтинг за выбранный день по UTC

        Ретранслятор
          --check-relay АДРЕС --key-file ПУТЬ
                              создать пробную комнату и проверить связь
          --relay IP:ПОРТ --public https://АДРЕС:ПОРТ --config КАТАЛОГ [--service]
                              запустить ретранслятор. Для службы укажите --service

        Терминал и справка
          --plain             вводить по одной команде в строке
          --ascii             заменить псевдографику простыми знаками и отключить анимацию
          --still             отключить анимацию
          --licenses          показать лицензии компонентов
          --help              показать эту справку
        """;

    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Console.InputEncoding = new UTF8Encoding(false);
        if (args is ["--export-battle" or "--watch-battle", ..]) return BattleRecordingCommand.Run(args);
        if (args is ["--new-mod" or "--mod-catalog" or "--check-mod" or "--edit", ..] ||
            args is ["--mod", ..] && !args.Contains("--host") && !args.Contains("--adr"))
            return WorkshopCommand.Run(args);
        if (args is ["--expedition" or "--standings", ..]) return WatchCommand.RunAsync(args).GetAwaiter().GetResult();
        if (args is ["--relay", ..]) return RelayCommand.RunAsync(args).GetAwaiter().GetResult();
        if (args is ["--check-relay", ..]) return NetworkGame.CheckRelay(args).GetAwaiter().GetResult();
        if (args is ["--licenses"])
        {
            foreach (string resource in new[] { "Runtime.License", "Runtime.Notices", "Client.Licenses" })
            {
                using var input = typeof(Program).Assembly.GetManifestResourceStream(resource);
                if (input == null) continue;
                using var reader = new StreamReader(input);
                Console.WriteLine(reader.ReadToEnd());
            }
            return 0;
        }
        string? handoffFile = null;
        int? seed = null;
        bool checkSave = args is ["--check-save", _];
        string? path = null, host = null, invitation = null, modFile = null, practice = null;
        int? turn = null;
        int? players = null;
        bool plain = false, save = true, ascii = false, still = false, review = false;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--help" or "-h":
                    Console.WriteLine(Usage);
                    return 0;
                case "--host" when host == null && i + 1 < args.Length:
                    host = args[++i];
                    break;
                case "--practice" when practice == null && i + 1 < args.Length &&
                    !string.IsNullOrWhiteSpace(args[i + 1]) && !args[i + 1].StartsWith("--", StringComparison.Ordinal):
                    practice = args[++i];
                    break;
                case "--turn" when turn == null && i + 1 < args.Length && int.TryParse(args[i + 1], out int number) && number > 0:
                    turn = number;
                    i++;
                    break;
                case "--mod" when modFile == null && i + 1 < args.Length && !string.IsNullOrWhiteSpace(args[i + 1])
                    && !args[i + 1].StartsWith("--", StringComparison.Ordinal):
                    modFile = args[++i];
                    break;
                case "--recover" when handoffFile == null && i + 1 < args.Length &&
                    !string.IsNullOrWhiteSpace(args[i + 1]) && !args[i + 1].StartsWith("--", StringComparison.Ordinal):
                    handoffFile = args[++i];
                    break;
                case "--adr" when invitation == null && i + 1 < args.Length:
                    invitation = args[++i];
                    break;
                case "--players" when players == null && i + 1 < args.Length &&
                    int.TryParse(args[i + 1], out int count) && count is >= 2 and <= 4:
                    players = count;
                    i++;
                    break;
                case "--plain": plain = true; break;
                case "--ascii": ascii = true; break;
                case "--still": still = true; break;
                case "--no-save" when path == null: save = false; break;
                case "--seed" when !review && i + 1 < args.Length &&
                    int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out int value):
                    seed = value;
                    i++;
                    break;
                case "--check-save" when checkSave && !string.IsNullOrWhiteSpace(args[1]) &&
                    !args[1].StartsWith("--", StringComparison.Ordinal):
                    path = args[++i];
                    break;
                case "--save" or "--review" when save && path == null && i + 1 < args.Length &&
                    (args[i] == "--save" || seed == null) && !string.IsNullOrWhiteSpace(args[i + 1]) &&
                    !args[i + 1].StartsWith("--", StringComparison.Ordinal):
                    review = args[i] == "--review";
                    path = args[++i];
                    break;
                default:
                    Console.Error.WriteLine($"Проверьте параметр «{ConsoleGame.SafeText(args[i])}» и его значение.");
                    Console.Error.WriteLine(Usage);
                    return 2;
            }
        }

        if (modFile != null && (host == null && invitation == null || path != null || handoffFile != null || !save))
        {
            Console.Error.WriteLine("Для комнаты мастерской укажите --mod и --host либо --adr. Уберите параметры сохранения.");
            return 2;
        }
        if (turn != null && practice == null || practice != null &&
            (host == null || path != null || players != null || seed != null || modFile != null))
        {
            Console.Error.WriteLine("Для пробы укажите --host и --practice ФАЙЛ.botd. Номер хода задайте через --turn N.");
            return 2;
        }
        if (handoffFile != null && invitation == null || host != null && (invitation != null || !save || path == null && modFile == null && practice == null || review) ||
            invitation != null && (seed != null || path != null || !save) || players != null && host == null)
        {
            Console.Error.WriteLine("Хосту нужен отдельный файл --save. Гостю достаточно --adr. Уберите --no-save и --review для игры по сети.");
            return 2;
        }
        try
        {
            if (host != null || invitation != null)
                return NetworkGame.RunAsync(host, invitation, path, seed, players, ascii, plain, handoffFile, still,
                    modFile == null ? null : ModFile.Read(modFile),
                    practice == null ? null : BattleRecordingFile.Read(practice), turn ?? 1).GetAwaiter().GetResult();
            var store = save ? new SaveStore(path ?? SaveStore.DefaultPath) : null;
            if (checkSave)
            {
                var report = store!.CheckIntegrity();
                Console.WriteLine($"Проверка пройдена. Героев {report.PartySize}, решений {report.Decisions}, попыток {report.Attempts}, рекордов {report.Records}.");
                if (report.NetworkRevision is { } revision) Console.WriteLine($"Сетевая ревизия {revision}.");
                return 0;
            }
            if (review)
            {
                var run = store!.ReadForReview() ?? throw new InvalidDataException("Сохранённый поход не найден.");
                ConsoleGame.Review(run, plain, ascii, still);
                return 0;
            }
            var result = ConsoleGame.Play(store, seed, plain, ascii, still);
            if (result.ExitCode == 0 && result.Workshop)
                return WorkshopCommand.FromMenu(seed, ascii, plain, still);
            if (result.ExitCode == 0 && result.CreateNetworkGame is { } create)
                return NetworkGame.FromMenu(create, seed, ascii, plain, still).GetAwaiter().GetResult();
            return result.ExitCode;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine(ConsoleGame.SafeText(error.Message));
            return 1;
        }
    }
}
