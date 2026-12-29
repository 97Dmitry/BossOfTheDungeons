using System.Globalization;
using BossOfTheDungeons.Relay;

namespace BossOfTheDungeons.RelayHost;

// Prometheus textfile collector format. The process reading local IPC owns
// no public listening port. All names are fixed and values are numeric.
public static class PrometheusReport
{
    public static void Write(RelayStatus status, TextWriter output)
    {
        void Metric(string name, long value, string type = "gauge")
        {
            output.Write($"# TYPE botd_relay_{name} {type}\n");
            output.Write($"botd_relay_{name} {value.ToString(CultureInfo.InvariantCulture)}\n");
        }

        var traffic = status.Traffic;
        Metric("ready", status.Ready ? 1 : 0);
        Metric("start_time_seconds", new DateTimeOffset(status.StartedUtc).ToUnixTimeSeconds());
        Metric("certificate_expiration_seconds", new DateTimeOffset(status.ExpiresUtc).ToUnixTimeSeconds());
        Metric("rooms", traffic.Rooms);
        Metric("pending_pairs", traffic.Pending);
        Metric("active_pairs", traffic.Active);
        Metric("pairs_total", traffic.Paired, "counter");
        Metric("forwarded_bytes_total", traffic.Bytes, "counter");
        Metric("invalid_requests_total", traffic.Invalid, "counter");
        Metric("unauthorized_requests_total", traffic.Unauthorized, "counter");
        Metric("missing_rooms_total", traffic.Missing, "counter");
        Metric("limited_requests_total", traffic.Limited, "counter");
        Metric("expired_pairs_total", traffic.Expired, "counter");
        Metric("stalled_writes_total", traffic.Stalled, "counter");
        Metric("disconnections_total", traffic.Disconnected, "counter");
    }
}
