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
    private readonly Lock _gate = new();
    private Task? _shutdown;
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
                for (int i = links.Count - 1; i >= 0; i--)
                {
                    if (!links[i].IsCompleted) continue;
                    await links[i];
                    links.RemoveAt(i);
                }
                if (links.Count >= RelayWire.PairLimit) continue;
                links.Add(Forward(id));
            }
        }
        catch (Exception error) when (ConnectionErrors.IsConnectionFailure(error)) { }
        finally
        {
            // Only this loop tears down the bridges. An external shutdown
            // merely interrupts the control receive, then waits for this drain.
            try { await _stop.CancelAsync(); }
            finally
            {
                _control.Abort();
                await Task.WhenAll(links);
            }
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
                timeout.CancelAfter(Timeout.InfiniteTimeSpan);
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

    public ValueTask DisposeAsync()
    {
        lock (_gate) return new ValueTask(_shutdown ??= StopAsync());
    }

    private async Task StopAsync()
    {
        // The listener owns the sole receive. Send only the close frame here
        // and give the broker a bounded interval to revoke the invitation.
        if (_control.State == WebSocketState.Open)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            try
            {
                await _control.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token);
                await Completion.WaitAsync(timeout.Token);
            }
            catch (Exception error) when (ConnectionErrors.IsConnectionFailure(error)) { }
        }
        if (!Completion.IsCompleted) _control.Abort();
        try { await Completion; }
        finally
        {
            _control.Dispose();
            _transport.Dispose();
            _stop.Dispose();
        }
    }
}
