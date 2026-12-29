using System.Globalization;
using System.Text;
using BossOfTheDungeons.Cli.Multiplayer;
using BossOfTheDungeons.Presentation.Campaigns;
using BossOfTheDungeons.Relay;

namespace BossOfTheDungeons.Cli;

internal static class Program
{
    private const string Usage = """
        Boss of the Dungeons · тактическое подземелье
        dotnet run --project src/BossOfTheDungeons -- [параметры]
          --seed N       сид подземелья для новых походов (целое 32-битное число)
          --save ПУТЬ    каталог базы PGlite для автосохранения
          --review ПУТЬ  разобрать журнал PGlite без изменения похода
          --check-save ПУТЬ  проверить поход и хронику без запуска игры
          --no-save      играть без чтения и записи журнала
          --plain        построчный ввод без управления терминалом
          --ascii        простые символы вместо псевдографики, без анимации
          --still        отключить анимацию
          --host IP:ПОРТ создать или продолжить отряд, нужен отдельный --save
          --host internet создать комнату на ретрансляторе, нужен отдельный --save
          --relay IP:ПОРТ --public https://АДРЕС:ПОРТ --config КАТАЛОГ [--service]
                         запустить ретранслятор, с --service без чтения терминала
          --expedition АДРЕС --key-file ПУТЬ [--save КАТАЛОГ] [--plain]
                         ежедневный Дозор, четыре этажа и общий хранитель
          --standings АДРЕС [ГГГГ-ММ-ДД]  рейтинг Дозора за день по UTC
          --check-relay АДРЕС --key-file ПУТЬ
                         проверить создание комнаты и связь без запуска похода
          --recover ПУТЬ повторить передачу с --adr по базе получателя
          --licenses     лицензии однофайловой поставки
          --players N    число героев в новом отряде, от 2 до 4
          --adr АДРЕС    присоединиться к отряду по HTTPS-адресу
          --help         эта справка
        """;

    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Console.InputEncoding = new UTF8Encoding(false);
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
            PGlite.PGliteLicenses.Write(Console.Out);
            return 0;
        }
        string? recovery = null;
        int? seed = null;
        bool inspect = args is ["--check-save", _];
        string? path = null, host = null, guest = null;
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
                case "--recover" when recovery == null && i + 1 < args.Length &&
                    !string.IsNullOrWhiteSpace(args[i + 1]) && !args[i + 1].StartsWith("--", StringComparison.Ordinal):
                    recovery = args[++i];
                    break;
                case "--adr" when guest == null && i + 1 < args.Length:
                    guest = args[++i];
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
                case "--check-save" when inspect && !string.IsNullOrWhiteSpace(args[1]) &&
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
                    Console.Error.WriteLine($"Недопустимый аргумент: {ConsoleGame.SafeText(args[i])}");
                    Console.Error.WriteLine(Usage);
                    return 2;
            }
        }

        if (recovery != null && guest == null || host != null && (guest != null || !save || path == null || review) ||
            guest != null && (seed != null || path != null || !save) || players != null && host == null)
        {
            Console.Error.WriteLine("Хосту нужен отдельный --save. Гостю достаточно --adr. Сетевые параметры несовместимы с --no-save и --review.");
            return 2;
        }
        try
        {
            if (host != null || guest != null)
                return NetworkGame.RunAsync(host, guest, path, seed, players, ascii, plain, recovery).GetAwaiter().GetResult();
            var store = save ? new SaveStore(path ?? SaveStore.DefaultPath) : null;
            if (inspect)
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
            if (result.ExitCode == 0 && result.CreateNetworkGame is { } create)
                return NetworkGame.FromMenu(create, seed, ascii, plain).GetAwaiter().GetResult();
            return result.ExitCode;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("Ошибка ввода-вывода: " + ConsoleGame.SafeText(error.Message));
            return 1;
        }
    }
}
