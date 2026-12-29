using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using BossOfTheDungeons.Transport;
using BossOfTheDungeons.Transport.Relay;

namespace BossOfTheDungeons.Client.Relay;

// The control connection leases a single room. Every invitation to pair
// creates an outbound WSS connection and a connection to this game's own
// TLS listener. No caller or relay message can choose a local destination.
public sealed class RelayTunnel : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop;
    private readonly HttpMessageInvoker _transport;
    private readonly ClientWebSocket _control;

    private RelayTunnel(RelayAddress relay, string room, string hostKey, int localPort, HttpMessageInvoker transport,
        ClientWebSocket control, CancellationToken token)
    {
        Address = relay.Invitation(room);
        _transport = transport;
        _control = control;
        _stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        Completion = Listen(relay, room, hostKey, localPort);
    }

    public Uri Address { get; }
    public Task Completion { get; }

    public static async Task<RelayTunnel> OpenAsync(Uri origin, RelayAddress relay, string hostKey,
        CancellationToken token)
    {
        if (!RelayAddress.IsOrigin(origin) || origin.Host != "127.0.0.1" || relay.Room != null)
            throw new InvalidOperationException("Неверная точка входа для комнаты.");
        var transport = new HttpMessageInvoker(RelayWire.Pinned(relay.Fingerprint));
        ClientWebSocket? control = null;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            control = await RelayWire.ConnectAsync(transport, relay, RelayWire.Host, hostKey, timeout.Token);
            var room = await RelayWire.ReadIdAsync(control, timeout.Token);
            return new RelayTunnel(relay, room, hostKey, origin.Port, transport, control, token);
        }
        catch
        {
            control?.Dispose();
            transport.Dispose();
            throw;
        }
    }

    private async Task Listen(RelayAddress relay, string room, string hostKey, int localPort)
    {
        var links = new List<Task>();
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var id = await RelayWire.ReadIdAsync(_control, _stop.Token);
                links.RemoveAll(link => link.IsCompleted);
                if (links.Count >= 8) continue;
                links.Add(Forward(id));
            }
        }
        catch (Exception error) when (ConnectionErrors.IsConnectionFailure(error)) { }
        finally
        {
            await _stop.CancelAsync();
            _control.Abort();
            await Task.WhenAll(links);
        }

        async Task Forward(string link)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                using var connection = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
                await connection.ConnectAsync(IPAddress.Loopback, localPort, timeout.Token);
                using var remote = await RelayWire.ConnectAsync(_transport, relay, RelayWire.Link + room + "/" + link,
                    hostKey, timeout.Token);
                using var stream = WebSocketStream.Create(remote, WebSocketMessageType.Binary, ownsWebSocket: false);
                await RelayWire.BridgeAsync(stream, connection.GetStream(), _stop.Token);
            }
            catch (Exception error) when (ConnectionErrors.IsConnectionFailure(error) || error is InvalidDataException)
            {
                // A failed pairing affects only the corresponding guest.
                // Disposing the local TCP stream notifies PartyRoom.Leave.
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        try { await Completion; }
        finally
        {
            _control.Dispose();
            _transport.Dispose();
            _stop.Dispose();
        }
    }
}
