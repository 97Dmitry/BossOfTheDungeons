using System.Diagnostics.Metrics;

namespace BossOfTheDungeons.Relay;

// This is the entire operator surface. Never attach credentials, paths,
// player data, connection identifiers or remote addresses to measurements.
public sealed record RelayStatistics(
    int Rooms, int Pending, int Active, long Paired, long Bytes,
    long Invalid, long Unauthorized, long Missing, long Limited,
    long Expired, long Stalled, long Disconnected);

internal sealed class RelayCounters : IDisposable
{
    private readonly Meter _meter = new("BossOfTheDungeons.Relay");
    private long _paired, _bytes, _invalid, _unauthorized, _missing, _limited;
    private long _expired, _stalled, _disconnected;

    internal void Export(Func<RelayStatistics> snapshot)
    {
        _meter.CreateObservableGauge("botd.relay.rooms", () => snapshot().Rooms);
        _meter.CreateObservableGauge("botd.relay.pairs.pending", () => snapshot().Pending);
        _meter.CreateObservableGauge("botd.relay.pairs.active", () => snapshot().Active);
        _meter.CreateObservableCounter("botd.relay.pairs", () => Interlocked.Read(ref _paired));
        _meter.CreateObservableCounter("botd.relay.bytes", () => Interlocked.Read(ref _bytes), "By");
        _meter.CreateObservableCounter("botd.relay.rejections", Rejections);
        _meter.CreateObservableCounter("botd.relay.pairs.expired", () => Interlocked.Read(ref _expired));
        _meter.CreateObservableCounter("botd.relay.writes.stalled", () => Interlocked.Read(ref _stalled));
        _meter.CreateObservableCounter("botd.relay.disconnections", () => Interlocked.Read(ref _disconnected));
    }

    private IEnumerable<Measurement<long>> Rejections()
    {
        yield return new(Interlocked.Read(ref _invalid), new KeyValuePair<string, object?>("reason", "protocol"));
        yield return new(Interlocked.Read(ref _unauthorized), new KeyValuePair<string, object?>("reason", "authorization"));
        yield return new(Interlocked.Read(ref _missing), new KeyValuePair<string, object?>("reason", "unavailable"));
        yield return new(Interlocked.Read(ref _limited), new KeyValuePair<string, object?>("reason", "capacity"));
    }

    internal RelayStatistics Snapshot(int rooms, int pending, int active) => new(rooms, pending, active,
        Interlocked.Read(ref _paired), Interlocked.Read(ref _bytes), Interlocked.Read(ref _invalid),
        Interlocked.Read(ref _unauthorized), Interlocked.Read(ref _missing), Interlocked.Read(ref _limited),
        Interlocked.Read(ref _expired), Interlocked.Read(ref _stalled), Interlocked.Read(ref _disconnected));

    internal void Reject(int status)
    {
        switch (status)
        {
            case 400: Interlocked.Increment(ref _invalid); break;
            case 401: Interlocked.Increment(ref _unauthorized); break;
            case 404: Interlocked.Increment(ref _missing); break;
            case 429: Interlocked.Increment(ref _limited); break;
        }
    }

    internal void Paired() => Interlocked.Increment(ref _paired);
    internal void Delivered(int size) => Interlocked.Add(ref _bytes, size);
    internal void Expired() => Interlocked.Increment(ref _expired);
    internal void Stalled() => Interlocked.Increment(ref _stalled);
    internal void Disconnected() => Interlocked.Increment(ref _disconnected);

    public void Dispose() => _meter.Dispose();
}
