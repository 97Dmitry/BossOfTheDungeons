using System.Net;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Rooms;
using BossOfTheDungeons.Application.Rooms.Contracts;
using BossOfTheDungeons.Infrastructure.Multiplayer.Client;
using BossOfTheDungeons.Infrastructure.Multiplayer.Hosting;
using BossOfTheDungeons.Relay.Transport;

namespace BossOfTheDungeons.Infrastructure.Multiplayer;

// The listener can prove reachability before a candidate has a journal.
// Until activation, it answers probes only and exposes no player data.
public sealed class PartyHost : IPartyEndpoint, IHandoffEndpoint, IAsyncDisposable
{
    private bool _disposed;
    private PartyServer? _server;
    private RelayTunnel? _tunnel;
    private volatile PartyRoom? _room;
    public Uri Address => _tunnel?.Address ?? _server!.Address;
    public string Fingerprint => _server!.Fingerprint;
    public Task? Disconnected => _tunnel?.Completion;
    public event Action<string, RoomView>? Updated;

    public static Task<PartyHost> Open(IPEndPoint local, CancellationToken token) =>
        Listen(local, null, null, token);

    public static Task<PartyHost> OpenInternet(RelayAddress relay, string hostKey, CancellationToken token) =>
        Listen(new IPEndPoint(IPAddress.Loopback, 0), relay, hostKey, token);

    private static async Task<PartyHost> Listen(IPEndPoint local, RelayAddress? relay, string? hostKey, CancellationToken token)
    {
        var host = new PartyHost();
        try
        {
            host._server = await PartyServer.StartAsync(host, local.Address, local.Port);
            if (relay != null)
                host._tunnel = await RelayTunnel.OpenAsync(host._server.Address, relay, hostKey!, token);

            // Follow the same route as a guest before allowing any joins.
            // A successful HTTP upgrade alone does not establish reachability.
            await using var test = await PartyClient.ConnectAsync(host.Address, host.Fingerprint, _ => { }, () => { }, token);
            await test.ProbeAsync(host._server.Identity, token);
            if (host.Disconnected?.IsCompleted == true) throw new IOException("Комната уже закрыта.");
            return host;
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }
    }

    public void Start(PartyRoom room)
    {
        room.Updated += Notify;
        _room = room;
    }

    private void Notify(string connection, RoomView view) => Updated?.Invoke(connection, view);
    private static readonly Reply Closed = new(false, "Сервер ещё не принимает игроков.");
    public Reply Join(string connection, JoinRequest request) => _room?.Join(connection, request) ?? Closed;
    public Reply Send(string connection, GameRequest request) => _room?.Send(connection, request) ?? Closed;
    public void Leave(string connection) => _room?.Leave(connection);
    public JournalBlock? Download(string connection, TransferStamp stamp, int offset) => _room?.Download(connection, stamp, offset);
    public TransferStamp? Ready(string connection, TransferStamp stamp) => _room?.Ready(connection, stamp);
    public bool Acknowledge(string connection, TransferStamp stamp) => _room?.Acknowledge(connection, stamp) ?? false;

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            if (_tunnel != null) await _tunnel.DisposeAsync();
        }
        finally
        {
            if (_server != null) await _server.DisposeAsync();
            if (_room != null) _room.Updated -= Notify;
        }
    }
}
