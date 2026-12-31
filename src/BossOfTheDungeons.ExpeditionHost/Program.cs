using System.Net;
using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Contracts.Watch;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.ExpeditionHost.Api;
using BossOfTheDungeons.ExpeditionHost.Infrastructure.Postgres;
using BossOfTheDungeons.ExpeditionHost.Operations;
using Microsoft.AspNetCore.HttpOverrides;

namespace BossOfTheDungeons.ExpeditionHost;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args is ["--help"])
        {
            Console.WriteLine("""
                ExpeditionHost [--urls http://127.0.0.1:5080]
                ExpeditionHost --issue ИМЯ --key-file ПУТЬ
                ExpeditionHost --revoke ИМЯ
                Задайте строку подключения к PostgreSQL в переменной ConnectionStrings__Watch.
                """);
            return 0;
        }
        try
        {
            string connection = Environment.GetEnvironmentVariable("ConnectionStrings__Watch")
                ?? throw new InvalidOperationException();
            if (args is ["--issue" or "--revoke", ..])
                return await WatchPersistence.WithAccountsAsync(connection, accounts => AccountCommands.RunAsync(args, accounts));
            await using var app = Build(args, connection);
            await app.RunAsync();
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"Ошибка запуска Дозора ({error.GetType().Name}). Проверьте конфигурацию, ключ и PostgreSQL.");
            return 1;
        }
    }

    public static WebApplication Build(string[] args, string connection, TimeProvider? clock = null, int workers = 2)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(workers, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(workers, 8);
        var builder = WebApplication.CreateBuilder(args);
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = WatchProtocol.MaxRequest;
            options.Limits.MaxConcurrentConnections = 256;
            options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
        });
        var services = builder.Services;
        services.AddSingleton(clock ?? TimeProvider.System);
        services.AddSingleton<Func<byte[], Decision[]>>(DecisionCodec.Decode);
        services.AddSingleton<WatchService>();
        services.AddWatchPersistence(connection);
        services.AddSingleton(new VerificationOptions(workers));
        services.AddHostedService<VerificationWorker>();
        services.AddWatchApi();
        services.AddWatchOpenApi();
        services.AddWatchTelemetry(builder.Configuration);

        var app = builder.Build();
        if (builder.Configuration["Watch:TrustedProxy"] is { Length: > 0 } address)
        {
            var forwarding = new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor,
                ForwardLimit = 1
            };
            forwarding.KnownIPNetworks.Clear();
            forwarding.KnownProxies.Clear();
            forwarding.KnownProxies.Add(IPAddress.Parse(address));
            app.UseForwardedHeaders(forwarding);
        }
        app.MapWatchApi();
        app.MapOpenApi();
        app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
        app.MapHealthChecks("/health/ready");
        return app;
    }
}
