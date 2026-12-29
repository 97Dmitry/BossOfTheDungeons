using System.Globalization;
using System.Text;
using BossOfTheDungeons.Persistence;

namespace BossOfTheDungeons;

internal static class Program
{
    private const string Usage = """
        Boss of the Dungeons · тактическое подземелье
        dotnet run --project BossOfTheDungeons -- [параметры]
          --seed N       сид подземелья для новых походов (целое 32-битное число)
          --save ПУТЬ    другой файл для автосохранения
          --review ПУТЬ  разобрать одиночный или групповой журнал без записи
          --no-save      играть без чтения и записи журнала
          --plain        построчный ввод без управления терминалом
          --ascii        простые символы вместо псевдографики, без анимации
          --still        отключить анимацию
          --help         эта справка
        """;

    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Console.InputEncoding = new UTF8Encoding(false);
        int? seed = null;
        string? path = null;
        bool plain = false, save = true, ascii = false, still = false, review = false;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--help" or "-h":
                    Console.WriteLine(Usage);
                    return 0;
                case "--plain": plain = true; break;
                case "--ascii": ascii = true; break;
                case "--still": still = true; break;
                case "--no-save" when path == null: save = false; break;
                case "--seed" when !review && i + 1 < args.Length &&
                    int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out int value):
                    seed = value;
                    i++;
                    break;
                case "--save" or "--review" when save && path == null && i + 1 < args.Length &&
                    (args[i] == "--save" || seed == null) && !string.IsNullOrWhiteSpace(args[i + 1]) &&
                    !args[i + 1].StartsWith("--", StringComparison.Ordinal):
                    review = args[i] == "--review";
                    path = args[++i];
                    break;
                default:
                    Console.Error.WriteLine($"Недопустимый аргумент: {Terminal.SafeText(args[i])}");
                    Console.Error.WriteLine(Usage);
                    return 2;
            }
        }

        try
        {
            var store = save ? new SaveStore(path ?? SaveStore.DefaultPath) : null;
            if (review)
            {
                var run = store!.ReadForReview() ?? throw new InvalidDataException("Файл журнала не найден.");
                using var reader = new Terminal(plain, ascii, still);
                var observer = new Menu(reader);
                if (run.Party is { } party) PartyReview.Open(party, observer);
                else Chronicle.ReadOnly(run.Solo!, observer);
                return 0;
            }
            Menu menu;
            int result;
            using (var terminal = new Terminal(plain, ascii, still))
            {
                menu = new Menu(terminal);
                result = new Game(menu, store, seed).Run();
            }
            if (result != 0) Console.Error.WriteLine(menu.Warning);
            return result;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("Ошибка ввода-вывода: " + Terminal.SafeText(error.Message));
            return 1;
        }
    }
}
