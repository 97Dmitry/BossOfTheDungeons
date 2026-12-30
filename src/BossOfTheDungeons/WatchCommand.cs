using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Contracts.Watch;
using BossOfTheDungeons.Domain.Heroes;
using BossOfTheDungeons.Infrastructure.Watch;
using BossOfTheDungeons.Presentation.Watch;

namespace BossOfTheDungeons.Cli;

internal static class WatchCommand
{
    public static async Task<int> RunAsync(string[] args)
    {
        using var stop = new CancellationTokenSource();
        void Cancel(object? sender, ConsoleCancelEventArgs e) { e.Cancel = true; stop.Cancel(); }
        Console.CancelKeyPress += Cancel;
        try
        {
            if (args.Length < 2 || !Uri.TryCreate(args[1], UriKind.Absolute, out var address))
                throw new ArgumentException("Укажите адрес сервера Дозора.");
            if (args[0] == "--standings")
            {
                using var guest = new WatchClient(address);
                DateOnly? date = args.Length switch
                {
                    2 => null,
                    3 when DateOnly.TryParseExact(args[2], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var day) => day,
                    _ => throw new ArgumentException("Укажите дату в формате ГГГГ-ММ-ДД.")
                };
                Print(await guest.LeadersAsync(date, stop.Token));
                return 0;
            }

            string? path = null, file = null;
            bool plain = false;
            for (int i = 2; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--key-file" when file == null && i + 1 < args.Length: file = args[++i]; break;
                    case "--save" when path == null && i + 1 < args.Length: path = args[++i]; break;
                    case "--plain": plain = true; break;
                    default: throw new ArgumentException("Проверьте параметры Дозора.");
                }
            }
            if (file == null || new FileInfo(file).Length > 128) throw new ArgumentException("Укажите путь к личному ключу Дозора через --key-file.");
            using var client = new WatchClient(address, File.ReadAllText(file).Trim());
            var profile = await client.ProfileAsync(stop.Token);
            var plan = await client.TodayAsync(stop.Token);
            var assignment = new WatchAssignment(profile.Player, plan.Day, plan.Seed, plan.HeroClass,
                plan.Order, plan.Limit, plan.BossLife);
            path ??= DefaultSlot(address, assignment.Player, assignment.Watch.Day);
            var run = WatchScreen.Play(new SaveStore(path), assignment.Watch, assignment.Player, plain);
            if (run == null) return 0;
            var attempt = assignment.PrepareSubmission(run, stop.Token);
            var receipt = await client.SubmitAsync(new EntryRequest(attempt.Day, attempt.AttemptId,
                DecisionCodec.Encode(attempt.Decisions)), stop.Token);
            if (receipt.State == "Failed") throw new InvalidDataException("Сбой проверки на сервере. Обратитесь к оператору Дозора.");
            if (receipt.State == "Rejected") throw new InvalidDataException("Сервер отклонил журнал Дозора.");
            if (receipt.Result == null)
            {
                Console.WriteLine("Заявка в очереди. Чтобы узнать результат, откройте итог и отправьте эту попытку ещё раз до полуночи UTC.");
                return 0;
            }
            Console.WriteLine($"Проверено · очки {receipt.Result.Points} · урон {receipt.Result.Damage}");
            Print(await client.LeadersAsync(attempt.Day, stop.Token));
            return 0;
        }
        catch (HttpRequestException error)
        {
            Console.Error.WriteLine(error.StatusCode switch
            {
                HttpStatusCode.Conflict => "Дозор уже завершён или под этим номером отправлены другие решения. Проверьте дату и выбранное сохранение.",
                HttpStatusCode.TooManyRequests => "Достигнут лимит заявок. Попробуйте позже.",
                _ => "Нет подтверждения от сервера Дозора. Проверьте адрес и соединение. Если вы отправляли результат, повторите отправку той же попытки."
            });
            return 1;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or
            UnauthorizedAccessException or OperationCanceledException or JsonException)
        {
            Console.Error.WriteLine(error is InvalidDataException or ArgumentException ?
                error.Message : "Не удалось выполнить команду Дозора. Проверьте ключ, путь к файлу сохранения и соединение.");
            return 1;
        }
        finally { Console.CancelKeyPress -= Cancel; }
    }

    internal static string DefaultSlot(Uri origin, string player, DateOnly day)
    {
        string id = $"{origin.GetLeftPart(UriPartial.Authority)}\n{player}";
        string profile = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)))[..32];
        return Path.Combine(Path.GetDirectoryName(SaveStore.DefaultPath)!, "Watch", profile,
            FormattableString.Invariant($"{day:yyyy-MM-dd}.sqlite"));
    }

    private static void Print(Leaderboard board)
    {
        if (board.Leaders == null || board.Leaders.Length > WatchProtocol.MaxRows ||
            board.Leaders.Any(row => row == null || !Character.ValidName(row.Player)))
            throw new InvalidDataException("Сервер вернул некорректный рейтинг. Попробуйте запросить его позже.");
        int left = Math.Max(0, board.BossLife - board.Damage);
        Console.WriteLine($"Дозор · {board.Day:dd.MM.yyyy} UTC · участников {board.Participants}");
        Console.WriteLine(left == 0 ? "Хранитель повержен!" : $"Здоровье хранителя {left}/{board.BossLife}");
        int rank = 0;
        foreach (var row in board.Leaders)
            Console.WriteLine($"{++rank}. {row.Player} · очки {row.Points} · вклад {row.Damage} · этажей {row.Floors} · печатей {row.Seals} · тактов {row.Ticks}");
    }
}
