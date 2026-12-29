using System.Net;
using System.Net.Security;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using BossOfTheDungeons.Persistence;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace BossOfTheDungeons.Network;

internal sealed class PartyClient : IAsyncDisposable
{
    private readonly HubConnection _connection;
    private bool _disposed;
    private readonly HttpMessageInvoker _transport;

    private PartyClient(HubConnection connection, HttpMessageInvoker transport)
    {
        _connection = connection;
        _transport = transport;
    }

    public static bool IsValidAddress(Uri address)
    {
        if (QuickTunnel.IsPublicAddress(address)) return true;
        if (!address.IsAbsoluteUri || address.Scheme != Uri.UriSchemeHttps || address.Port < 1 ||
            address.UserInfo.Length != 0 || address.HostNameType is not (UriHostNameType.IPv4 or UriHostNameType.IPv6) ||
            !IPAddress.TryParse(address.IdnHost, out var ip) || !PartyServer.IsLocalAddress(ip)) return false;
        // Reject even paths, credentials and controls that Uri would normalize away.
        string root = address.GetLeftPart(UriPartial.Authority);
        bool Exact(string value) => address.OriginalString.Equals(value, StringComparison.OrdinalIgnoreCase) ||
            address.OriginalString.Equals(value + "/", StringComparison.OrdinalIgnoreCase);
        return Exact(root) || address.IsDefaultPort && Exact(root + ":443");
    }

    public static async Task<PartyClient> ConnectAsync(Uri address, string fingerprint,
        Action<RoomView> update, Action onClosed, CancellationToken token = default)
    {
        if (!IsValidAddress(address)) throw new ArgumentException("Проверьте HTTPS-адрес.", nameof(address));
        bool internet = QuickTunnel.IsPublicAddress(address);
        if (internet ? fingerprint.Length != 0 : fingerprint.Length != 64 || !fingerprint.All(Uri.IsHexDigit))
            throw new ArgumentException("Нужен отпечаток SHA-256.", nameof(fingerprint));
        var pin = Convert.FromHexString(fingerprint);
        var transport = new HttpMessageInvoker(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            SslOptions = internet ? new() : new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, remote, _, errors) =>
                    remote is X509Certificate2 cert &&
                    (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) == 0 &&
                    DateTime.UtcNow >= cert.NotBefore.ToUniversalTime() &&
                    DateTime.UtcNow <= cert.NotAfter.ToUniversalTime() &&
                    CryptographicOperations.FixedTimeEquals(pin, cert.GetCertHash(HashAlgorithmName.SHA256))
            }
        });
        var hub = new Uri(address, PartyServer.Path);
        var socketAddress = new UriBuilder(hub) { Scheme = "wss" }.Uri;
        var connection = new HubConnectionBuilder()
            .WithUrl(hub, options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.SkipNegotiation = true;
                options.TransportMaxBufferSize = PartyServer.BufferSize;
                options.CloseTimeout = TimeSpan.FromSeconds(1);
                options.WebSocketFactory = async (_, token) =>
                {
                    var socket = new ClientWebSocket();
                    try
                    {
                        await socket.ConnectAsync(socketAddress, transport, token);
                        return socket;
                    }
                    catch
                    {
                        socket.Dispose();
                        throw;
                    }
                };
            })
            .WithKeepAliveInterval(TimeSpan.FromSeconds(5))
            .WithServerTimeout(TimeSpan.FromSeconds(15))
            .Build();
        connection.On("Update", update);
        connection.Closed += _ =>
        {
            onClosed();
            return Task.CompletedTask;
        };
        var client = new PartyClient(connection, transport);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            await connection.StartAsync(timeout.Token);
            return client;
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }

    public async Task ProbeAsync(Guid expected, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        var pong = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = _connection.On<Guid>("Pong", value => { pong.TrySetResult(value); });
        var nonce = Guid.NewGuid();
        var id = await _connection.InvokeAsync<Guid>("Probe", nonce, timeout.Token);
        if (id != expected || await pong.Task.WaitAsync(timeout.Token) != nonce)
            throw new IOException("Адрес ведёт к другому серверу.");
    }

    public async Task<NetworkJournal> DownloadAsync(TransferStamp stamp, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        using var output = new MemoryStream();
        int length = 0;
        do
        {
            // Large saves share the ordinary per-connection rate limit.
            if (output.Length >= 20 * JournalBlock.Size) await Task.Delay(150, timeout.Token);
            var part = await _connection.InvokeAsync<JournalBlock?>("Download", stamp, (int)output.Length, timeout.Token);
            if (part is not { Length: > 0 and <= JournalBlock.Limit, Bytes.Length: > 0 and <= JournalBlock.Size } ||
                length != 0 && length != part.Length || part.Bytes.Length != Math.Min(JournalBlock.Size, part.Length - output.Length))
                throw new InvalidDataException("Копия не получена полностью.");
            length = part.Length;
            output.Write(part.Bytes);
        }
        while (output.Length < length);
        output.Position = 0;
        var copy = NetworkJournal.Read(output);
        if (copy.Status != HostStatus.Waiting || copy.Transfer != stamp)
            throw new InvalidDataException("Копия относится к другой передаче.");
        return copy;
    }

    public async Task<TransferStamp?> ReadyAsync(TransferStamp stamp)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        return await _connection.InvokeAsync<TransferStamp?>("Ready", stamp, timeout.Token);
    }

    public async Task<bool> AcknowledgeAsync(TransferStamp stamp)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        return await _connection.InvokeAsync<bool>("Acknowledge", stamp, timeout.Token);
    }

    public Task<Reply> JoinAsync(JoinRequest request) => Invoke("Join", request);
    public Task<Reply> SendAsync(GameRequest request) => Invoke("Send", request);

    private async Task<Reply> Invoke(string method, object request)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        return await _connection.InvokeAsync<Reply>(method, request, timeout.Token);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        try { await _connection.DisposeAsync(); }
        finally { _transport.Dispose(); }
    }
}
