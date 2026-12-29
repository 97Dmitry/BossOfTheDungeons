using System.Threading.Channels;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.SignalR;

namespace BossOfTheDungeons.Server.SignalR;

internal sealed class Mailbox : IAsyncDisposable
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
