using System.Net;
using BossOfTheDungeons.Transport.Relay;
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
    private readonly WebApplication _app;
    private readonly RelayIdentity _identity;
    public RelayAddress Address { get; }
    public DateTime ExpiresUtc => _identity.Certificate.NotAfter.ToUniversalTime();
    public CancellationToken Stopping => _app.Lifetime.ApplicationStopping;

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
