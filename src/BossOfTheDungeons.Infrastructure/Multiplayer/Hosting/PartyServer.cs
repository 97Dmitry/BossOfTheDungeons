using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using BossOfTheDungeons.Application.Rooms.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BossOfTheDungeons.Infrastructure.Multiplayer.Hosting;

// Only a host opens a port. Use an empty configuration so environment variables
// and appsettings cannot add listeners or redirect the game's private traffic.
internal sealed class PartyServer : IAsyncDisposable
{
    private static readonly JsonSerializerOptions Payload = new JsonHubProtocolOptions().PayloadSerializerOptions;

    // Pipe buffer limits are backpressure thresholds, not message size caps.
    internal static bool Fits<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Payload).Length <= PartyWire.MaxPayload;
    private readonly Lock _gate = new();
    private Task? _shutdown;
    private readonly WebApplication _app;
    private readonly X509Certificate2 _certificate;

    public Uri Address { get; }
    public string Fingerprint => _certificate.GetCertHashString(HashAlgorithmName.SHA256);
    public Guid Identity => _app.Services.GetRequiredService<ProbeIdentity>().Id;

    private PartyServer(WebApplication app, X509Certificate2 certificate)
    {
        _app = app;
        _certificate = certificate;
        Address = new Uri(app.Urls.Single());
    }

    internal static void ConfigureJson(JsonHubProtocolOptions options)
    {
        var json = options.PayloadSerializerOptions;
        json.RespectRequiredConstructorParameters = true;
        json.RespectNullableAnnotations = true;
        json.AllowDuplicateProperties = false;
        json.PropertyNameCaseInsensitive = false;
        // SignalR completion → reply → room → battle → heroes → effects.
        // Request types still reject unknown properties and retain the 4 KiB input cap.
        json.MaxDepth = 12;
        json.TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { ConfigureRequest } };
    }

    // Defaults are convenient for in-process callers. A remote peer must
    // explicitly declare all versions and use only known request fields.
    private static void ConfigureRequest(JsonTypeInfo info)
    {
        if (info.Type != typeof(JoinRequest) && info.Type != typeof(GameRequest) && info.Type != typeof(ModStamp)) return;
        info.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        if (info.Type == typeof(ModStamp))
            foreach (var field in info.Properties) field.IsRequired = true;
        if (info.Type != typeof(JoinRequest)) return;
        foreach (var property in info.Properties)
            if (property.Name is "protocol" or "rules" or "edition") property.IsRequired = true;
    }

    public static async Task<PartyServer> StartAsync(IPartyEndpoint endpoint, IPAddress address, int port)
    {
        if (!LanAddress.IsLocalAddress(address)) throw new ArgumentException("Нужен локальный IP-адрес.", nameof(address));
        if (port is < 0 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        var certificate = PartyCertificate.Create(address);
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
                    listener.UseHttps(certificate);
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
            }).AddJsonProtocol(ConfigureJson);
            app = builder.Build();
            app.Use(async (http, next) =>
            {
                if (!HttpMethods.IsGet(http.Request.Method) || http.Request.QueryString.HasValue ||
                    http.Request.Headers.ContainsKey("Origin"))
                    http.Response.StatusCode = StatusCodes.Status400BadRequest;
                else await next(http);
            });
            app.MapHub<PartyHub>(PartyWire.Path, options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.ApplicationMaxBufferSize = PartyWire.BufferSize;
                options.TransportMaxBufferSize = 8192;
                options.WebSockets.CloseTimeout = TimeSpan.FromSeconds(1);
            });
            await app.StartAsync();
            return new PartyServer(app, certificate);
        }
        catch
        {
            if (app != null) await app.DisposeAsync();
            certificate.Dispose();
            throw;
        }
    }

    public ValueTask DisposeAsync()
    {
        lock (_gate) return new ValueTask(_shutdown ??= StopAsync());
    }

    private async Task StopAsync()
    {
        try { await _app.StopAsync(TimeSpan.FromSeconds(3)); }
        finally
        {
            try { await _app.DisposeAsync(); }
            finally { _certificate.Dispose(); }
        }
    }
}
