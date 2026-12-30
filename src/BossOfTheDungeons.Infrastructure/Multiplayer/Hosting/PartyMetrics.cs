using System.Diagnostics.Metrics;

namespace BossOfTheDungeons.Infrastructure.Multiplayer.Hosting;

// Process-wide totals. Connection IDs and game data never become metric tags.
internal static class PartyMetrics
{
    private static readonly Meter Meter = new("BossOfTheDungeons.Server");
    internal static readonly UpDownCounter<long> Connected = Meter.CreateUpDownCounter<long>("botd.party.connections");
    internal static readonly Counter<long> Limited = Meter.CreateCounter<long>("botd.party.requests.limited");
    internal static readonly Counter<long> Replaced = Meter.CreateCounter<long>("botd.party.views.coalesced");
    internal static readonly Counter<long> TooLarge = Meter.CreateCounter<long>("botd.party.payloads.oversize");
    internal static readonly Counter<long> Failed = Meter.CreateCounter<long>("botd.party.deliveries.failed");
}
