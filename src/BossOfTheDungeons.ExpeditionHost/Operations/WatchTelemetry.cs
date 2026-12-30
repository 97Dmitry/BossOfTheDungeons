using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace BossOfTheDungeons.ExpeditionHost.Operations;

internal static class WatchTelemetry
{
    internal static void AddWatchTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        bool export = !string.IsNullOrEmpty(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
        services.AddOpenTelemetry().ConfigureResource(r => r.AddService("botd-expeditions"))
            .WithTracing(t =>
            {
                t.AddAspNetCoreInstrumentation();
                if (export) t.AddOtlpExporter();
            }).WithMetrics(m =>
            {
                m.AddAspNetCoreInstrumentation().AddMeter(VerificationWorker.MeterName, "Npgsql");
                if (export) m.AddOtlpExporter();
            });
    }
}
