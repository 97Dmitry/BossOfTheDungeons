using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using BossOfTheDungeons.Relay.Transport;

namespace BossOfTheDungeons.Relay;

public static class RelayCommand
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (args is ["--status", "--config", var config, ..] &&
            (args.Length == 3 || args is [_, _, _, "--json"]) && !string.IsNullOrWhiteSpace(config) && !config.StartsWith("--", StringComparison.Ordinal))
            return await StatusAsync(config, args.Length == 4, Console.Out, Console.Error);
        if (args is not ["--relay", var endpoint, "--public", var url, "--config", var directory, ..] ||
            !(args.Length == 6 || args is [.., "--service"] && args.Length == 7) ||
            !IPEndPoint.TryParse(endpoint, out var bind) || !endpoint.Equals(bind.ToString(), StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(url, UriKind.Absolute, out var advertised) || !RelayAddress.IsOrigin(advertised) ||
            string.IsNullOrWhiteSpace(directory) || directory.StartsWith("--", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Запуск: --relay IP:ПОРТ --public https://АДРЕС:ПОРТ --config КАТАЛОГ [--service]");
            Console.Error.WriteLine("Проверка: --status --config КАТАЛОГ [--json]");
            return 2;
        }
        using var stop = new CancellationTokenSource();
        void Cancel(object? sender, ConsoleCancelEventArgs args)
        {
            args.Cancel = true;
            stop.Cancel();
        }

        using var term = OperatingSystem.IsWindows() ? null : PosixSignalRegistration.Create(PosixSignal.SIGTERM,
            signal => { signal.Cancel = true; stop.Cancel(); });
        Console.CancelKeyPress += Cancel;
        try
        {
            await using var server = await RelayServer.StartAsync(bind, advertised, directory, stop.Token);
            await using var monitor = new RelayMonitor(directory, server);
            Console.WriteLine($"Адрес ретранслятора {server.Address.Address}");
            var expires = server.ExpiresUtc;
            Console.WriteLine($"Сертификат действует до {expires:u}");
            Console.WriteLine("Передайте хосту адрес и файл host.key по защищённому каналу. Оставьте relay.pfx на сервере.");
            using var shutdown = server.Stopping.Register(stop.Cancel);
            if (args.Length == 7) return await ServeUntilExpiry(expires, Console.Error, stop.Token);
            Console.WriteLine("Введите s для сводки или q для остановки. Для запуска без терминала используйте --service.");
            while (await Task.Run(Console.ReadLine, stop.Token).WaitAsync(stop.Token) is { } line)
            {
                if (line.Trim() is "q" or "Q" or "й" or "Й") break;
                if (line.Trim() is "s" or "S" or "ы" or "Ы") PrintStatus(server.Status, Console.Out);
            }
            return 0;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { return 0; }
        catch (Exception error) when (ConnectionErrors.IsConnectionFailure(error) || error is
            InvalidDataException or UnauthorizedAccessException or ArgumentException or CryptographicException)
        {
            Console.Error.WriteLine("Ретранслятор не запущен. Проверьте адрес, порт, права каталога, ключ, имя и срок действия сертификата.");
            return 2;
        }
        finally { Console.CancelKeyPress -= Cancel; }
    }

    internal static Task<int> StatusAsync(string directory, bool json, TextWriter output, TextWriter errors) =>
        ReportAsync(directory, json ? (status, target) => target.WriteLine(JsonSerializer.Serialize(status)) : PrintStatus,
            output, errors);

    public static async Task<int> ReportAsync(string directory, Action<RelayStatus, TextWriter> format,
        TextWriter output, TextWriter errors)
    {
        try
        {
            var status = await RelayMonitor.ReadAsync(directory, CancellationToken.None);
            format(status, output);
            return status.Ready ? 0 : 1;
        }
        catch (Exception error) when (ConnectionErrors.IsConnectionFailure(error) ||
            error is UnauthorizedAccessException or InvalidDataException or ArgumentException or JsonException)
        {
            errors.WriteLine("Служба не ответила. Убедитесь, что ретранслятор запущен и у вас есть доступ к каталогу из --config.");
            return 1;
        }
    }

    private static void PrintStatus(RelayStatus status, TextWriter output)
    {
        var t = status.Traffic;
        output.WriteLine(status.Ready ? "Ретранслятор принимает подключения." : "Ретранслятор останавливается.");
        output.WriteLine($"Запуск {status.StartedUtc:u} · Сертификат до {status.ExpiresUtc:u}");
        output.WriteLine($"Комнат {t.Rooms} · Пар в ожидании {t.Pending} · Активных пар {t.Active}");
        output.WriteLine($"С начала работы · Пар создано {t.Paired} · Передано байт {t.Bytes}");
        output.WriteLine($"Отказы · Протокол {t.Invalid} · Авторизация {t.Unauthorized} · Адрес {t.Missing} · Лимиты {t.Limited}");
        output.WriteLine($"Не дождались хоста {t.Expired} · Задержки записи {t.Stalled} · Обрывы {t.Disconnected}");
    }

    internal static async Task<int> ServeUntilExpiry(DateTime expiresUtc, TextWriter log, CancellationToken token)
    {
        // Check the wall clock daily. A single year-long delay would exceed
        // the timer range and miss clock adjustments.
        while (true)
        {
            var remaining = expiresUtc - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                log.WriteLine("Срок действия сертификата истёк. Служба остановлена. Для выпуска нового сертификата и ключа запустите службу с пустым каталогом в --config.");
                return 2;
            }
            if (remaining <= TimeSpan.FromDays(30))
                log.WriteLine($"Замените сертификат ретранслятора до {expiresUtc:u} и сообщите хостам новый адрес и ключ.");
            var ticks = Math.Clamp(remaining.Ticks, TimeSpan.TicksPerSecond, TimeSpan.TicksPerDay);
            await Task.Delay(TimeSpan.FromTicks(ticks), token);
        }
    }
}
