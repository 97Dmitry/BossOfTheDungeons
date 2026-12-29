using System.Net;
using System.Security.Cryptography;
using System.Text;
using BossOfTheDungeons.Application.Watch;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Postgres;
using BossOfTheDungeons.Replays;
using BossOfTheDungeons.Server.Watch;
using BossOfTheDungeons.Transport.Watch;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.OpenApi;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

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
                Укажите PostgreSQL через ConnectionStrings__Watch.
                """);
            return 0;
        }
        try
        {
            string connection = Environment.GetEnvironmentVariable("ConnectionStrings__Watch")
                ?? throw new InvalidOperationException();
            if (args is ["--issue" or "--revoke", ..])
                return await Accounts(args, connection);
            await using var app = Build(args, connection);
            await InitializeAsync(app);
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
        // Bearer keys are verified in PostgreSQL. There are no cookies or
        // protected browser sessions requiring a persistent key directory.
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddSingleton(clock ?? TimeProvider.System);
        services.AddSingleton<IWatchStore>(_ => new WatchDatabase(connection));
        services.AddSingleton<Func<byte[], Decision[]>>(DecisionCodec.Decode);
        services.AddSingleton<WatchService>();
        services.AddHostedService(sp => new VerificationWorker(sp.GetRequiredService<WatchService>(),
            sp.GetRequiredService<ILogger<VerificationWorker>>(), sp.GetRequiredService<TimeProvider>(), workers));
        services.AddWatchApi();
        services.AddOpenApi(options =>
        {
            const string scheme = "WatchKey";
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Boss of the Dungeons · Дозор";
                document.AddComponent(scheme, new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    Description = "Личный ключ, выданный оператором Дозора"
                });
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().Any())
                    operation.Security = [new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(scheme, context.Document)] = []
                    }];
                return Task.CompletedTask;
            });
        });
        services.AddHealthChecks().AddCheck<DatabaseHealth>("postgres", tags: ["ready"]);
        bool export = !string.IsNullOrEmpty(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
        services.AddOpenTelemetry().ConfigureResource(r => r.AddService("botd-expeditions"))
            .WithTracing(t =>
            {
                t.AddAspNetCoreInstrumentation();
                if (export) t.AddOtlpExporter();
            }).WithMetrics(m =>
            {
                m.AddAspNetCoreInstrumentation().AddMeter(VerificationWorker.MeterName, "Npgsql");
                if (export) m.AddOtlpExporter();
            });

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

    public static Task InitializeAsync(WebApplication app) =>
        ((WatchDatabase)app.Services.GetRequiredService<IWatchStore>()).InitializeAsync(app.Lifetime.ApplicationStopping);

    private sealed class DatabaseHealth(IWatchStore database) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken token) =>
            await database.ReadyAsync(token) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
    }

    private static async Task<int> Accounts(string[] args, string connection)
    {
        await using var db = new WatchDatabase(connection);
        await db.InitializeAsync(default);
        if (args is ["--revoke", var existing]) return await db.RevokeAsync(existing, default) ? 0 : 1;
        if (args is not ["--issue", var alias, "--key-file", var path]) return 2;
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        byte[] key = Encoding.ASCII.GetBytes(RandomNumberGenerator.GetHexString(64));
        bool issued = false;
        using (var output = new FileStream(path, options))
        {
            output.Write(key);
            output.Flush(flushToDisk: true);
        }
        try
        {
            issued = await db.RegisterAsync(alias, SHA256.HashData(key), default);
            if (!issued) Console.Error.WriteLine("Это имя уже занято.");
            return issued ? 0 : 1;
        }
        finally
        {
            if (!issued) File.Delete(path);
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
