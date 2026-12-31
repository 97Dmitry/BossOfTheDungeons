using System.Net;
using System.Net.WebSockets;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Relay.Transport;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace BossOfTheDungeons.Infrastructure.Multiplayer.Client;

public sealed class PartyClient : IAsyncDisposable, IHandoffSource
{
    private readonly HubConnection _connection;
    private bool _disposed;
    private volatile ModStamp? _mod;
    private readonly HttpMessageInvoker _transport;
    private readonly HttpMessageInvoker? _relayTransport;

    private PartyClient(HubConnection connection, HttpMessageInvoker transport, HttpMessageInvoker? relayTransport)
    {
        _connection = connection;
        _transport = transport;
        _relayTransport = relayTransport;
    }

    public static bool ConnectionError(Exception error) =>
        error is HubException || ConnectionErrors.IsConnectionFailure(error);

    public static bool IsValidAddress(Uri address) =>
        RelayAddress.TryParse(address, true, out _) ||
        RelayAddress.IsOrigin(address) && address.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6 &&
        IPAddress.TryParse(address.IdnHost, out var ip) && LanAddress.IsLocalAddress(ip);

    public static async Task<PartyClient> ConnectAsync(Uri address, string fingerprint,
        Action<RoomView> update, Action onClosed, CancellationToken token = default)
    {
        if (!IsValidAddress(address)) throw new ArgumentException("Проверьте HTTPS-адрес.", nameof(address));
        var handler = RelayWire.Pinned(fingerprint);
        HttpMessageInvoker? outer = null;
        Uri host = address;
        if (RelayAddress.TryParse(address, true, out var relay))
        {
            // The outer WebSocket carries the TLS records of the game's
            // original loopback server. Its pin is verified independently.
            outer = new HttpMessageInvoker(RelayWire.Pinned(relay.Fingerprint));
            host = new Uri("https://127.0.0.1/");
            handler.ConnectCallback = async (_, cancel) =>
            {
                var socket = await RelayWire.ConnectAsync(outer, relay, RelayWire.Join + relay.Room, null, cancel);
                return WebSocketStream.Create(socket, WebSocketMessageType.Binary, ownsWebSocket: true);
            };
        }
        var transport = new HttpMessageInvoker(handler);
        var hub = new Uri(host, PartyWire.Path);
        var socketAddress = new UriBuilder(hub) { Scheme = "wss" }.Uri;
        var connection = new HubConnectionBuilder()
            .WithUrl(hub, options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.SkipNegotiation = true;
                options.TransportMaxBufferSize = PartyWire.BufferSize;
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
        var client = new PartyClient(connection, transport, outer);
        connection.On<RoomView>("Update", view => update(client.CheckModCompatibility(view)));
        connection.Closed += _ =>
        {
            onClosed();
            return Task.CompletedTask;
        };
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

    public async Task<byte[]> DownloadAsync(TransferStamp stamp, CancellationToken token)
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
        return output.ToArray();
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

    public Task<Reply> JoinAsync(JoinRequest request)
    {
        _mod = request.Mod;
        return Invoke("Join", request);
    }

    // A push may arrive before Join returns. Check the pack in both paths
    // before showing choices the local rules cannot resolve.
    private RoomView CheckModCompatibility(RoomView view)
    {
        if (view.Seat < 0 || ModStamp.Difference(view.Mod, _mod) is not { } error) return view;
        return new(view.Attempt, view.Generation, view.Revision, long.MaxValue, -1, [error], []);
    }

    public Task<Reply> SendAsync(GameRequest request) => Invoke("Send", request);

    private async Task<Reply> Invoke(string method, object request)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var reply = await _connection.InvokeAsync<Reply>(method, request, timeout.Token);
        if (reply.State is { } view)
        {
            var safe = CheckModCompatibility(view);
            if (!ReferenceEquals(view, safe)) return new(false, safe.Lines[0], safe, reply.Id);
        }
        return reply;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        try { await _connection.DisposeAsync(); }
        finally
        {
            _transport.Dispose();
            _relayTransport?.Dispose();
        }
    }
}
