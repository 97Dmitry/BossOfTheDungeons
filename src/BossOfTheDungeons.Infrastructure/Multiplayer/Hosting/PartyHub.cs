using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Rooms.Contracts;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;

namespace BossOfTheDungeons.Infrastructure.Multiplayer.Hosting;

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
        if (!Context.Items.Remove(Key, out var item) || item is not Mailbox client) return;
        endpoint.Updated -= client.Post;
        try { endpoint.Leave(Context.ConnectionId); }
        finally { await client.DisposeAsync(); }
    }

    public Reply Join(JoinRequest request) =>
        request != null && Client.Allow() ? EnforceReplySizeLimit(endpoint.Join(Context.ConnectionId, request)) : Rejected;

    public Reply Send(GameRequest request) =>
        request != null && Client.Allow() ? EnforceReplySizeLimit(endpoint.Send(Context.ConnectionId, request)) : Rejected;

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

    private Reply EnforceReplySizeLimit(Reply reply)
    {
        if (PartyServer.Fits(reply)) return reply;
        // The host may have saved the command. Disconnect so the guest can
        // retrieve its status without mistaking a lost reply for a refusal.
        PartyMetrics.TooLarge.Add(1);
        Context.Abort();
        throw new HubException("Ответ хоста слишком велик.");
    }

    private static readonly Reply Rejected = new(false, "Слишком много запросов. Повторите позже.");
}
