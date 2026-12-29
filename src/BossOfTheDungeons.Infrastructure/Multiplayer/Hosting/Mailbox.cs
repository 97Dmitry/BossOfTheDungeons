using System.Threading.Channels;
using System.Threading.RateLimiting;
using BossOfTheDungeons.Application.Rooms.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace BossOfTheDungeons.Infrastructure.Multiplayer.Hosting;

internal sealed class Mailbox : IAsyncDisposable
{
    private readonly string _connection;
    private readonly CancellationTokenSource _closed;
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
    }, static _ => PartyMetrics.Replaced.Add(1));

    public Mailbox(HubCallerContext context, IClientProxy client, CancellationToken stopping)
    {
        _connection = context.ConnectionId;
        _closed = CancellationTokenSource.CreateLinkedTokenSource(context.ConnectionAborted, stopping);
        _stopping = stopping.Register(static state => Abort((HubCallerContext)state!), context);
        _sender = Deliver(context, client);
        PartyMetrics.Connected.Add(1);
    }

    private static void Abort(HubCallerContext context)
    {
        // Shutdown and the last disconnect can arrive on different threads.
        // An already disposed connection requires no further cancellation.
        try { context.Abort(); }
        catch (ObjectDisposedException) { }
    }

    public bool Allow()
    {
        using var lease = _budget.AttemptAcquire();
        if (lease.IsAcquired) return true;
        PartyMetrics.Limited.Add(1);
        return false;
    }

    public void Post(string connection, RoomView view)
    {
        if (connection == _connection) _updates.Writer.TryWrite(view);
    }

    private async Task Deliver(HubCallerContext context, IClientProxy client)
    {
        try
        {
            await foreach (var view in _updates.Reader.ReadAllAsync(_closed.Token))
            {
                if (!PartyServer.Fits(view))
                {
                    PartyMetrics.TooLarge.Add(1);
                    Abort(context);
                    return;
                }
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                await client.SendAsync("Update", view, timeout.Token);
            }
        }
        catch (Exception) when (_closed.IsCancellationRequested) { }
        catch (Exception)
        {
            PartyMetrics.Failed.Add(1);
            Abort(context);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _updates.Writer.TryComplete();
        try
        {
            await _stopping.DisposeAsync();
            await _closed.CancelAsync();
            await _sender;
        }
        finally
        {
            _closed.Dispose();
            await _budget.DisposeAsync();
            PartyMetrics.Connected.Add(-1);
        }
    }
}
