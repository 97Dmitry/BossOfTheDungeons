using System.Net;
using BossOfTheDungeons.Relay.Transport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BossOfTheDungeons.Relay;

// The operator explicitly starts this mode. It never opens a campaign,
// interprets SignalR messages or accepts an address to connect to.
public sealed class RelayServer : IAsyncDisposable
{
    private readonly Lock _gate = new();
    private Task? _shutdown;
    private readonly RelayBroker _broker;
    private readonly DateTime _startedUtc = DateTime.UtcNow;
    private readonly WebApplication _app;
    private readonly RelayIdentity _identity;
    public RelayAddress Address { get; }
    public DateTime ExpiresUtc { get; }
    public CancellationToken Stopping { get; }
    public RelayStatus Status => new(!Stopping.IsCancellationRequested && DateTime.UtcNow < ExpiresUtc,
        _startedUtc, ExpiresUtc, _broker.Snapshot());

    private RelayServer(WebApplication app, RelayIdentity identity, Uri origin, RelayBroker broker)
    {
        _app = app;
        _broker = broker;
        Stopping = app.Lifetime.ApplicationStopping;
        ExpiresUtc = identity.Certificate.NotAfter.ToUniversalTime();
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
        var broker = new RelayBroker(identity.Token);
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
            broker.ExportMetrics();
            app.Lifetime.ApplicationStopping.Register(broker.StopAccepting);
            app.Run(broker.HandleAsync);
            await app.StartAsync(token);
            if (bind.Port == 0) advertised = new UriBuilder(advertised) { Port = new Uri(app.Urls.Single()).Port }.Uri;
            return new RelayServer(app, identity, advertised, broker);
        }
        catch
        {
            if (app != null) await app.DisposeAsync();
            broker.Dispose();
            identity.Dispose();
            throw;
        }
    }

    public ValueTask DisposeAsync()
    {
        lock (_gate) return new ValueTask(_shutdown ??= StopAsync());
    }

    private async Task StopAsync()
    {
        _broker.StopAccepting();
        try { await _app.StopAsync(TimeSpan.FromSeconds(5)); }
        finally
        {
            try { await _app.DisposeAsync(); }
            finally
            {
                _broker.Dispose();
                _identity.Dispose();
            }
        }
    }
}

public sealed record RelayStatus(bool Ready, DateTime StartedUtc, DateTime ExpiresUtc, RelayStatistics Traffic);
