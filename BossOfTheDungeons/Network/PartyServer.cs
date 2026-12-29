using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading.Channels;
using System.Threading.RateLimiting;
using BossOfTheDungeons.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BossOfTheDungeons.Network;

// Only a host opens a port. Use an empty configuration so environment variables
// and appsettings cannot add listeners or redirect the game's private traffic.
internal sealed class PartyServer : IAsyncDisposable
{
    internal const string Path = "/party";
    private const int MaxPayload = 128 * 1024;
    internal const int BufferSize = MaxPayload + 32 * 1024;
    private static readonly JsonSerializerOptions Payload = new JsonHubProtocolOptions().PayloadSerializerOptions;

    // Pipe buffer limits are backpressure thresholds, not message size caps.
    internal static bool Fits<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Payload).Length <= MaxPayload;
    private readonly WebApplication _app;
    private readonly X509Certificate2? _certificate;

    public Uri Address { get; }
    public string Fingerprint => _certificate?.GetCertHashString(HashAlgorithmName.SHA256) ?? "";
    public Guid Identity => _app.Services.GetRequiredService<ProbeIdentity>().Id;

    private PartyServer(WebApplication app, X509Certificate2? certificate)
    {
        _app = app;
        _certificate = certificate;
        Address = new Uri(app.Urls.Single());
    }

    public static bool IsLocalAddress(IPAddress address) =>
        IPAddress.IsLoopback(address) || address.IsIPv6UniqueLocal ||
        address.GetAddressBytes() is [10, _, _, _] or [192, 168, _, _] or
            [172, >= 16 and <= 31, _, _] or [100, >= 64 and <= 127, _, _];

    private static X509Certificate2 Certificate(IPAddress address)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=BossOfTheDungeons", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(address);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        var now = DateTimeOffset.UtcNow;
        return request.CreateSelfSigned(now.AddMinutes(-5), now.AddDays(1));
    }

    public static Task<PartyServer> StartAsync(IPartyEndpoint endpoint, IPAddress address, int port) =>
        Listen(endpoint, address, port, true);

    public static Task<PartyServer> StartTunnelOriginAsync(IPartyEndpoint endpoint) =>
        Listen(endpoint, IPAddress.Loopback, 0, false);

    private static async Task<PartyServer> Listen(IPartyEndpoint endpoint, IPAddress address, int port, bool tls)
    {
        if (!IsLocalAddress(address)) throw new ArgumentException("Нужен локальный IP-адрес.", nameof(address));
        if (port is < 0 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        var certificate = tls ? Certificate(address) : null;
        WebApplication? app = null;
        try
        {
            var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
            builder.Logging.ClearProviders();
            builder.WebHost.UseKestrel(server =>
            {
                server.AddServerHeader = false;
                server.Limits.MaxConcurrentConnections = 12;
                server.Limits.MaxConcurrentUpgradedConnections = 8;
                server.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(5);
                server.Listen(address, port, listener =>
                {
                    listener.Protocols = HttpProtocols.Http1;
                    if (certificate != null) listener.UseHttps(certificate);
                });
            });
            builder.Services.AddRouting();
            builder.Services.AddSingleton(endpoint);
            builder.Services.AddSingleton(new ProbeIdentity(Guid.NewGuid()));
            builder.Services.AddSignalR(options =>
            {
                options.MaximumReceiveMessageSize = 4096;
                options.MaximumParallelInvocationsPerClient = 1;
                options.HandshakeTimeout = TimeSpan.FromSeconds(5);
                options.KeepAliveInterval = TimeSpan.FromSeconds(5);
                options.ClientTimeoutInterval = TimeSpan.FromSeconds(15);
                options.DisableImplicitFromServicesParameters = true;
            }).AddJsonProtocol(options =>
            {
                var json = options.PayloadSerializerOptions;
                json.RespectRequiredConstructorParameters = true;
                json.RespectNullableAnnotations = true;
                json.AllowDuplicateProperties = false;
                json.PropertyNameCaseInsensitive = false;
                json.MaxDepth = 8;
            });
            app = builder.Build();
            app.Use(async (http, next) =>
            {
                if (!HttpMethods.IsGet(http.Request.Method) || http.Request.QueryString.HasValue ||
                    http.Request.Headers.ContainsKey("Origin"))
                    http.Response.StatusCode = StatusCodes.Status400BadRequest;
                else await next(http);
            });
            app.MapHub<PartyHub>(Path, options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.ApplicationMaxBufferSize = BufferSize;
                options.TransportMaxBufferSize = 8192;
                options.WebSockets.CloseTimeout = TimeSpan.FromSeconds(1);
            });
            await app.StartAsync();
            return new PartyServer(app, certificate);
        }
        catch
        {
            if (app != null) await app.DisposeAsync();
            certificate?.Dispose();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        try { await _app.StopAsync(TimeSpan.FromSeconds(3)); }
        finally
        {
            await _app.DisposeAsync();
            _certificate?.Dispose();
        }
    }
}

internal sealed record ProbeIdentity(Guid Id);

// Hub instances are short-lived. The subscription and budget follow the
// connection, independently of whether it has been admitted to a seat.
internal sealed class PartyHub(IPartyEndpoint endpoint, IHubContext<PartyHub> hub, IHostApplicationLifetime lifetime, ProbeIdentity identity) : Hub
{
    private static readonly object Key = new();
    private Mailbox Client => (Mailbox)Context.Items[Key]!;

    public override Task OnConnectedAsync()
    {
        var client = new Mailbox(Context, hub.Clients.Client(Context.ConnectionId), lifetime.ApplicationStopping);
        Context.Items[Key] = client;
        endpoint.Updated += client.Post;
        return Task.CompletedTask;
    }

    public override async Task OnDisconnectedAsync(Exception? error)
    {
        if (Context.Items[Key] is not Mailbox client) return;
        endpoint.Updated -= client.Post;
        try { endpoint.Leave(Context.ConnectionId); }
        finally { await client.DisposeAsync(); }
    }

    public Reply Join(JoinRequest request) =>
        request != null && Client.Allow() ? Checked(endpoint.Join(Context.ConnectionId, request)) : Rejected;

    public Reply Send(GameRequest request) =>
        request != null && Client.Allow() ? Checked(endpoint.Send(Context.ConnectionId, request)) : Rejected;

    public async Task<Guid> Probe(Guid nonce)
    {
        if (!Client.Allow()) return Guid.Empty;
        await Clients.Caller.SendAsync("Pong", nonce, Context.ConnectionAborted);
        return identity.Id;
    }

    public JournalBlock? Download(TransferStamp stamp, int offset) =>
        Client.Allow() && endpoint is IHandoffEndpoint sender ? sender.Download(Context.ConnectionId, stamp, offset) : null;

    public TransferStamp? Ready(TransferStamp stamp) =>
        Client.Allow() && endpoint is IHandoffEndpoint sender ? sender.Ready(Context.ConnectionId, stamp) : null;

    public bool Acknowledge(TransferStamp stamp) =>
        Client.Allow() && endpoint is IHandoffEndpoint sender && sender.Acknowledge(Context.ConnectionId, stamp);

    private Reply Checked(Reply reply)
    {
        if (PartyServer.Fits(reply)) return reply;
        // Never tell a player a durable command was refused merely because
        // delivery failed. Rejoining will expose its real status.
        Context.Abort();
        throw new HubException("Ответ хоста слишком велик.");
    }

    private static readonly Reply Rejected = new(false, "Слишком много запросов. Повторите позже.");

    private sealed class Mailbox : IAsyncDisposable
    {
        private readonly HubCallerContext _context;
        private readonly CancellationTokenRegistration _stopping;
        private readonly Task _sender;
        private readonly TokenBucketRateLimiter _budget = new(new TokenBucketRateLimiterOptions
        {
            AutoReplenishment = true,
            TokenLimit = 32,
            TokensPerPeriod = 8,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            QueueLimit = 0
        });

        // Each update is a complete view. Coalesce obsolete views and never
        // wait on a network write while the game is accepting a decision.
        private readonly Channel<RoomView> _updates = Channel.CreateBounded<RoomView>(new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });

        public Mailbox(HubCallerContext context, IClientProxy client, CancellationToken stopping)
        {
            _context = context;
            _stopping = stopping.Register(context.Abort);
            _sender = Deliver(client);
        }

        public bool Allow()
        {
            using var lease = _budget.AttemptAcquire();
            return lease.IsAcquired;
        }

        public void Post(string connection, RoomView view)
        {
            if (connection == _context.ConnectionId) _updates.Writer.TryWrite(view);
        }

        private async Task Deliver(IClientProxy client)
        {
            try
            {
                await foreach (var view in _updates.Reader.ReadAllAsync(_context.ConnectionAborted))
                {
                    if (!PartyServer.Fits(view))
                    {
                        _context.Abort();
                        return;
                    }
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_context.ConnectionAborted);
                    timeout.CancelAfter(TimeSpan.FromSeconds(10));
                    await client.SendAsync("Update", view, timeout.Token);
                }
            }
            catch (Exception) when (_context.ConnectionAborted.IsCancellationRequested) { }
            catch (Exception) { _context.Abort(); }
        }

        public async ValueTask DisposeAsync()
        {
            _updates.Writer.TryComplete();
            await _sender;
            await _stopping.DisposeAsync();
            await _budget.DisposeAsync();
        }
    }
}
