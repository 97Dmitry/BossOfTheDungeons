using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BossOfTheDungeons.Network;

// The operator explicitly starts this mode. It never opens a campaign,
// interprets SignalR messages or accepts an address to connect to.
internal sealed class RelayServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly RelayIdentity _identity;
    public RelayAddress Address { get; }

    private RelayServer(WebApplication app, RelayIdentity identity, Uri origin)
    {
        _app = app;
        _identity = identity;
        Address = RelayAddress.ForOperator(origin, identity.Fingerprint);
    }

    public static async Task<RelayServer> StartAsync(IPEndPoint bind, Uri advertised, string directory,
        CancellationToken token)
    {
        if (!RelayAddress.IsOrigin(advertised) || string.IsNullOrWhiteSpace(directory))
            throw new ArgumentException("Нужен адрес HTTPS без пути и закрытый каталог.");
        var identity = RelayIdentity.Open(directory, advertised);
        WebApplication? app = null;
        try
        {
            var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
            builder.Logging.ClearProviders();
            builder.WebHost.UseKestrel(options =>
            {
                options.AddServerHeader = false;
                options.Limits.MaxConcurrentConnections = 640;
                options.Limits.MaxConcurrentUpgradedConnections = 576;
                options.Limits.MaxRequestBodySize = 0;
                options.Limits.MaxRequestHeadersTotalSize = 8192;
                options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(5);
                options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(10);
                options.Listen(bind, listen =>
                {
                    listen.Protocols = HttpProtocols.Http1;
                    listen.UseHttps(identity.Certificate);
                });
            });
            app = builder.Build();
            app.UseWebSockets();
            var broker = new RelayBroker(identity.Token);
            app.Run(broker.HandleAsync);
            await app.StartAsync(token);
            if (bind.Port == 0) advertised = new UriBuilder(advertised) { Port = new Uri(app.Urls.Single()).Port }.Uri;
            return new RelayServer(app, identity, advertised);
        }
        catch
        {
            if (app != null) await app.DisposeAsync();
            identity.Dispose();
            throw;
        }
    }

    internal static async Task<int> RunAsync(string[] args)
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
            await using var server = await StartAsync(bind, advertised, directory, stop.Token);
            Console.WriteLine($"Адрес ретранслятора {server.Address.Address}");
            var expires = server._identity.Certificate.NotAfter.ToUniversalTime();
            Console.WriteLine($"Сертификат действует до {expires:u}");
            Console.WriteLine("Для создания комнат безопасно передайте хосту только файл host.key. Закрытый сертификат relay.pfx остаётся на сервере.");
            using var shutdown = server._app.Lifetime.ApplicationStopping.Register(stop.Cancel);
            if (args.Length == 7) return await ServeUntilExpiry(expires, Console.Error, stop.Token);
            Console.WriteLine("Для остановки введите q. Для запуска без терминала используйте --service.");
            while (await Task.Run(Console.ReadLine, stop.Token).WaitAsync(stop.Token) is { } line)
                if (line.Trim() is "q" or "Q" or "й" or "Й") break;
            return 0;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { return 0; }
        catch (Exception error) when (NetworkGame.ConnectionError(error) || error is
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

    public async ValueTask DisposeAsync()
    {
        try { await _app.StopAsync(TimeSpan.FromSeconds(5)); }
        finally
        {
            await _app.DisposeAsync();
            _identity.Dispose();
        }
    }
}
