using System.Net;
using BossOfTheDungeons.Persistence;

namespace BossOfTheDungeons.Network;

// The listener can prove reachability before a candidate has a journal.
// Until activation, it answers probes only and exposes no player data.
internal sealed class PartyHost : IPartyEndpoint, IHandoffEndpoint, IAsyncDisposable
{
    private bool _disposed;
    private PartyServer? _server;
    private QuickTunnel? _tunnel;
    private volatile PartyRoom? _room;
    public Uri Address => _tunnel?.Address ?? _server!.Address;
    public string Fingerprint => _server!.Fingerprint;
    public Task? Disconnected => _tunnel?.Completion;
    public event Action<string, RoomView>? Updated;

    public static async Task<PartyHost> Open(IPEndPoint? local, CancellationToken token)
    {
        var host = new PartyHost();
        try
        {
            if (local == null)
            {
                host._server = await PartyServer.StartTunnelOriginAsync(host);
                host._tunnel = await QuickTunnel.StartAsync(host._server.Address, token);
            }
            else host._server = await PartyServer.StartAsync(host, local.Address, local.Port);

            // Registration, DNS and WebSocket routing can become ready at
            // different times. Never invite players on the strength of a URL.
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(35));
            while (true)
            {
                timeout.Token.ThrowIfCancellationRequested();
                try
                {
                    await using var test = await PartyClient.ConnectAsync(host.Address, host.Fingerprint, _ => { },
                        () => { }, timeout.Token);
                    await test.ProbeAsync(host._server.Identity, timeout.Token);
                    return host;
                }
                catch (Exception error) when (host.Disconnected is { IsCompleted: false } && NetworkGame.ConnectionError(error))
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), timeout.Token);
                }
            }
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
