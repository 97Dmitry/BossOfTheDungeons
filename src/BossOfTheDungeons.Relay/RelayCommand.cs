using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using BossOfTheDungeons.Transport;
using BossOfTheDungeons.Transport.Relay;

namespace BossOfTheDungeons.Relay;

public static class RelayCommand
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (args is not ["--relay", var endpoint, "--public", var url, "--config", var directory, ..] ||
            !(args.Length == 6 || args is [.., "--service"] && args.Length == 7) ||
            !IPEndPoint.TryParse(endpoint, out var bind) || !endpoint.Equals(bind.ToString(), StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(url, UriKind.Absolute, out var advertised) || !RelayAddress.IsOrigin(advertised) ||
            string.IsNullOrWhiteSpace(directory) || directory.StartsWith("--", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Запуск: --relay IP:ПОРТ --public https://АДРЕС:ПОРТ --config КАТАЛОГ [--service]");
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
            Console.WriteLine($"Адрес ретранслятора {server.Address.Address}");
            var expires = server.ExpiresUtc;
            Console.WriteLine($"Сертификат действует до {expires:u}");
            Console.WriteLine("Для создания комнат безопасно передайте хосту только файл host.key. Закрытый сертификат relay.pfx остаётся на сервере.");
            using var shutdown = server.Stopping.Register(stop.Cancel);
            if (args.Length == 7) return await ServeUntilExpiry(expires, Console.Error, stop.Token);
            Console.WriteLine("Для остановки введите q. Для запуска без терминала используйте --service.");
            while (await Task.Run(Console.ReadLine, stop.Token).WaitAsync(stop.Token) is { } line)
                if (line.Trim() is "q" or "Q" or "й" or "Й") break;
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

    internal static async Task<int> ServeUntilExpiry(DateTime expiresUtc, TextWriter log, CancellationToken token)
    {
        // Check the wall clock daily. A single year-long delay would exceed
        // the timer range and miss clock adjustments.
        while (true)
        {
            var remaining = expiresUtc - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                log.WriteLine("Срок действия сертификата истёк. Служба остановлена. Создайте новую пару в пустом каталоге.");
                return 2;
            }
            if (remaining <= TimeSpan.FromDays(30))
                log.WriteLine($"Замените сертификат ретранслятора до {expiresUtc:u} и сообщите хостам новый адрес и ключ.");
            var ticks = Math.Clamp(remaining.Ticks, TimeSpan.TicksPerSecond, TimeSpan.TicksPerDay);
            await Task.Delay(TimeSpan.FromTicks(ticks), token);
        }
    }
}
