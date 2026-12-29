using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using BossOfTheDungeons.Network;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BossOfTheDungeons.Tests.Network;

public sealed class RelayBrokerTests
{
    // Test the production broker with a real, pinned loopback TLS listener.
    private sealed class Server(WebApplication app, X509Certificate2 certificate, string key) : IAsyncDisposable
    {
        private readonly HttpMessageInvoker _transport =
            new(RelayWire.Pinned(certificate.GetCertHashString(HashAlgorithmName.SHA256)));
        private readonly CancellationTokenSource _stop =
            CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        public CancellationToken Token => _stop.Token;
        public string Bearer => "Bearer " + key;

        public static async Task<Server> Open(TimeSpan? timeout = null)
        {
            string key = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
            var broker = new RelayBroker(key) { PairTimeout = timeout ?? TimeSpan.FromSeconds(10) };
            using var ecdsa = ECDsa.Create();
            var request = new CertificateRequest("CN=Loopback", ecdsa, HashAlgorithmName.SHA256);
            var san = new SubjectAlternativeNameBuilder();
            san.AddIpAddress(IPAddress.Loopback);
            request.CertificateExtensions.Add(san.Build());
            var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
            var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
            builder.Logging.ClearProviders();
            builder.WebHost.UseKestrel(server =>
            {
                server.Listen(IPAddress.Loopback, 0, listener =>
                {
                    listener.Protocols = HttpProtocols.Http1;
                    listener.UseHttps(cert);
                });
                server.Listen(IPAddress.Loopback, 0);
            });
            var app = builder.Build();
            app.UseWebSockets();
            app.Run(broker.HandleAsync);
            await app.StartAsync(TestContext.Current.CancellationToken);
            var result = new Server(app, cert, key);
            result._stop.CancelAfter(TimeSpan.FromSeconds(30));
            return result;
        }

        public async Task<ClientWebSocket> Connect(string path, string? auth = null, bool origin = false,
            bool tls = true, HttpStatusCode? reject = null)
        {
            var url = app.Urls.Single(u => u.StartsWith(tls ? "https:" : "http:", StringComparison.Ordinal));
            var target = new Uri("ws" + url[4..] + path);
            var socket = new ClientWebSocket();
            socket.Options.CollectHttpResponseDetails = true;
            if (auth != null) socket.Options.SetRequestHeader("Authorization", auth);
            if (origin) socket.Options.SetRequestHeader("Origin", "https://example.org");
            if (reject == null)
                await socket.ConnectAsync(target, _transport, Token);
            else
            {
                await Assert.ThrowsAsync<WebSocketException>(() => socket.ConnectAsync(target, _transport, Token));
                Assert.Equal(reject, socket.HttpStatusCode);
                socket.Dispose();
            }
            return socket;
        }

        public Task<ClientWebSocket> Control() => Connect(RelayWire.Host, Bearer);
        public Task<string> Id(WebSocket control) => RelayWire.ReadIdAsync(control, Token);

        public async Task Closed(WebSocket socket)
        {
            try
            {
                var message = await socket.ReceiveAsync(new byte[64].AsMemory(), Token);
                Assert.Equal(WebSocketMessageType.Close, message.MessageType);
            }
            catch (WebSocketException) { }
        }

        public async ValueTask DisposeAsync()
        {
            _stop.Dispose();
            _transport.Dispose();
            await app.StopAsync(TimeSpan.FromSeconds(3));
            await app.DisposeAsync();
            certificate.Dispose();
        }
    }

    [Fact]
    public async Task ControlIdsCanSpanFramesButMustContainExactlySixteenBytes()
    {
        var token = TestContext.Current.CancellationToken;
        byte[] id = RandomNumberGenerator.GetBytes(16);
        // Incoming unmasked binary frames from a server, FIN set on the last.
        static WebSocket Incoming(byte[] bytes) =>
            WebSocket.CreateFromStream(new MemoryStream(bytes), false, null, Timeout.InfiniteTimeSpan);
        using var split = Incoming([0x02, 3, .. id[..3], 0x80, 13, .. id[3..]]);
        Assert.Equal(Convert.ToHexStringLower(id), await RelayWire.ReadIdAsync(split, token));
        using var shortId = Incoming([0x82, 15, .. id[..15]]);
        await Assert.ThrowsAsync<IOException>(() => RelayWire.ReadIdAsync(shortId, token));
        using var longId = Incoming([0x82, 17, .. id, 0]);
        await Assert.ThrowsAsync<IOException>(() => RelayWire.ReadIdAsync(longId, token));
        using var text = Incoming([0x81, 16, .. "1234567890abcdef"u8]);
        await Assert.ThrowsAsync<IOException>(() => RelayWire.ReadIdAsync(text, token));
    }

    [Fact]
    public async Task OnlyTheExactRoutesAndCredentialAreAcceptedOverWss()
    {
        await using var server = await Server.Open();
        const string host = RelayWire.Host;
        await server.Connect(host, reject: HttpStatusCode.Unauthorized);
        await server.Connect(host, server.Bearer[..^1], reject: HttpStatusCode.Unauthorized);
        await server.Connect(host, server.Bearer.Replace("Bearer", "bearer"), reject: HttpStatusCode.Unauthorized);
        await server.Connect(host, server.Bearer, origin: true, reject: HttpStatusCode.BadRequest);
        await server.Connect(host, server.Bearer, tls: false, reject: HttpStatusCode.BadRequest);
        await server.Connect(host + "?path=elsewhere", server.Bearer, reject: HttpStatusCode.BadRequest);
        await server.Connect(host + "/", server.Bearer, reject: HttpStatusCode.NotFound);
        await server.Connect(RelayWire.Join + new string('A', 32), reject: HttpStatusCode.NotFound);
        await server.Connect(RelayWire.Join + new string('a', 31), reject: HttpStatusCode.NotFound);
        using var control = await server.Control();
        var room = await server.Id(control);
        await server.Connect(RelayWire.Join + room + "/extra", reject: HttpStatusCode.NotFound);
        await server.Connect(RelayWire.Join + room, server.Bearer, reject: HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ALinkIsOneUseAndCannotBeDivertedIntoAnotherRoom()
    {
        await using var server = await Server.Open();
        using var control = await server.Control();
        string room = await server.Id(control);
        using var other = await server.Control();
        string otherRoom = await server.Id(other);
        Assert.NotEqual(room, otherRoom);
        using var guest = await server.Connect(RelayWire.Join + room);
        var id = await server.Id(control);
        string link = RelayWire.Link + room + "/" + id;
        await server.Connect(link, reject: HttpStatusCode.Unauthorized);
        await server.Connect(RelayWire.Link + otherRoom + "/" + id, server.Bearer, reject: HttpStatusCode.NotFound);

        using var left = WebSocketStream.Create(guest, WebSocketMessageType.Binary, ownsWebSocket: false);
        byte[] first = RandomNumberGenerator.GetBytes(256);
        await left.WriteAsync(first, server.Token);
        using var host = await server.Connect(link, server.Bearer);
        await server.Connect(link, server.Bearer, reject: HttpStatusCode.NotFound);
        using var right = WebSocketStream.Create(host, WebSocketMessageType.Binary, ownsWebSocket: false);
        byte[] received = new byte[first.Length];
        await right.ReadExactlyAsync(received, server.Token);
        Assert.Equal(first, received);
        byte[] response = RandomNumberGenerator.GetBytes(100_000);
        await right.WriteAsync(response, server.Token);
        byte[] returned = new byte[response.Length];
        await left.ReadExactlyAsync(returned, server.Token);
        Assert.Equal(response, returned);

        using var waiting = await server.Connect(RelayWire.Join + room);
        Assert.NotEqual(id, await server.Id(control));
        control.Abort();
        await server.Closed(guest);
        await server.Closed(host);
        await server.Closed(waiting);
        await server.Connect(RelayWire.Join + room, reject: HttpStatusCode.NotFound);
        using var unaffected = await server.Connect(RelayWire.Join + otherRoom);
        Assert.Equal(32, (await server.Id(other)).Length);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TextIsNeverForwardedAndClosesOnlyTheOffendingPair(bool guestSends)
    {
        await using var server = await Server.Open();
        using var control = await server.Control();
        string room = await server.Id(control);
        using var guest = await server.Connect(RelayWire.Join + room);
        using var host = await server.Connect(RelayWire.Link + room + "/" + await server.Id(control), server.Bearer);
        var sender = guestSends ? guest : host;
        await sender.SendAsync("not a binary stream"u8.ToArray().AsMemory(), WebSocketMessageType.Text, true, server.Token);
        await server.Closed(guestSends ? host : guest);
        await server.Closed(sender);
        using var another = await server.Connect(RelayWire.Join + room);
        Assert.Equal(32, (await server.Id(control)).Length);
    }

    [Fact]
    public async Task ExpiredPairCannotBeClaimedByALateHost()
    {
        await using var server = await Server.Open(TimeSpan.FromMilliseconds(300));
        using var control = await server.Control();
        string room = await server.Id(control);
        using var guest = await server.Connect(RelayWire.Join + room);
        string id = await server.Id(control);
        await server.Closed(guest);
        await server.Connect(RelayWire.Link + room + "/" + id, server.Bearer, reject: HttpStatusCode.NotFound);
        using var another = await server.Connect(RelayWire.Join + room);
        Assert.NotEqual(id, await server.Id(control));
    }

    [Fact]
    public async Task TheRoomBudgetCountsBothActiveAndWaitingPairs()
    {
        await using var server = await Server.Open();
        using var control = await server.Control();
        string room = await server.Id(control);
        using var guest = await server.Connect(RelayWire.Join + room);
        using var host = await server.Connect(RelayWire.Link + room + "/" + await server.Id(control), server.Bearer);
        var pending = new List<ClientWebSocket>();
        try
        {
            for (int i = 0; i < 7; i++)
            {
                pending.Add(await server.Connect(RelayWire.Join + room));
                await server.Id(control);
            }
            await server.Connect(RelayWire.Join + room, reject: HttpStatusCode.TooManyRequests);
            await control.SendAsync(new byte[1].AsMemory(), WebSocketMessageType.Binary, true, server.Token);
            await server.Closed(guest);
            await server.Closed(host);
            foreach (var socket in pending) await server.Closed(socket);
        }
        finally { foreach (var socket in pending) socket.Dispose(); }
    }

    [Fact]
    public async Task ServerCapacityIsBoundedEvenForAnAuthenticatedHost()
    {
        await using var server = await Server.Open();
        var controls = new List<ClientWebSocket>();
        try
        {
            for (int i = 0; i < 32; i++)
            {
                controls.Add(await server.Control());
                await server.Id(controls[^1]);
            }
            await server.Connect(RelayWire.Host, server.Bearer, reject: HttpStatusCode.TooManyRequests);
        }
        finally { foreach (var socket in controls) socket.Dispose(); }
    }

    [Fact]
    public async Task ASourceCannotExhaustTheWholeRequestBudget()
    {
        var broker = new RelayBroker(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        async Task<int> Attempt(IPAddress address)
        {
            var http = new DefaultHttpContext();
            http.Connection.RemoteIpAddress = address;
            await broker.HandleAsync(http);
            return http.Response.StatusCode;
        }
        for (int i = 0; i < 64; i++)
            Assert.Equal(400, await Attempt(IPAddress.Loopback));
        Assert.Equal(429, await Attempt(IPAddress.Loopback));
        Assert.Equal(400, await Attempt(IPAddress.IPv6Loopback));
    }
}
